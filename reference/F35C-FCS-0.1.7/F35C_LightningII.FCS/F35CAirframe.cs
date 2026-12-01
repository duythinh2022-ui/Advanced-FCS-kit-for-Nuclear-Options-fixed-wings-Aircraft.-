using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using NuclearOption.Jobs;
using UnityEngine;

namespace F35C_LightningII.FCS
{
	// The flaperons' AoA drive, the F-35C's counterpart of the Raptor mod's AryxAlphaResponder: FlapSystem turns `rotator`
	// about its local X (the hinge line). It has no update of its own; the FCS is the only thing that moves it.
	internal sealed class F35CFlapDrive : MonoBehaviour
	{
		public Transform rotator;

		public bool isFunctional = true;

		public float deflection;
	}

	// Keeps every transplanted element's centre of lift where the airframe model puts it. The game applies a part's
	// aerodynamic force at its rigidbody's centre of mass plus a torque from centerOfLift, so centerOfLift is the offset
	// from that centre of mass: the part's own with complex physics, the whole aircraft's with simple physics (AI).
	internal sealed class F35CAirframeState : MonoBehaviour
	{
		public Aircraft ac;

		public readonly List<AeroPart> parts = new List<AeroPart>();

		public readonly List<Transform> restFrames = new List<Transform>();

		public readonly List<Vector3> colLocal = new List<Vector3>();   // centre of lift in the aircraft root's axes

		// for the visual bridge: each control surface's fixed hinge frame, its servo-driven hinge, AoA-drive rotator and
		// high-lift servo (null where there is none), and the slat stations (index = side x 3 + segment, left first)
		public readonly List<string> surfNames = new List<string>();

		public readonly List<Transform> surfFrame = new List<Transform>(), surfHinge = new List<Transform>(), surfRotator = new List<Transform>(), surfServo = new List<Transform>();

		public readonly Transform[] slats = new Transform[6];

		private bool lastSimple;

		private float nextRefresh;

		// called from the job-safe point (F35CAirframe.SchedulePrefix): the aero job reads centerOfLift, so it is only written
		// while no job is running
		public void Tick()
		{
			if (ac.simplePhysics != lastSimple || Time.fixedTime >= nextRefresh)
			{
				Refresh();
			}
		}

		public void Refresh()
		{
			lastSimple = ac.simplePhysics;
			nextRefresh = Time.fixedTime + 1f;
			Transform root = ((Component)(object)ac).transform;
			for (int i = 0; i < parts.Count; i++)
			{
				AeroPart ap = parts[i];
				Transform rf = restFrames[i];
				if ((UnityEngine.Object)(object)ap == null || rf == null || ap.rb == null || ap.IsDetached())
				{
					continue;
				}
				Vector3 col = Quaternion.Inverse(rf.rotation) * (root.TransformPoint(colLocal[i]) - ap.rb.worldCenterOfMass);
				if ((col - Acc.AP_centerOfLift(ap)).sqrMagnitude > 1e-6f)
				{
					Acc.AP_centerOfLift(ap) = col;
					ref PtrAllocation<AeroPartFields> pa = ref F35CAirframe.AP_job(ap);
					if (pa.IsCreated)
					{
						pa.Ref().centerOfLift = col;
					}
				}
			}
		}
	}

	// F-35C FCS 0.1.0: the Raptor airframe transplant. The F-35C Lightning II mod's own AeroParts (FS-20 Vortex part names)
	// are given the aerodynamic elements of the F-22E FCS 5.5.2 airframe: each element's area x AreaScale, its airfoil, its
	// lift-frame attitude, and its centre of lift at CgRef + (the Raptor element's offset from the Raptor's CG, x-scaled).
	// Mass, CG, inertia and the engine stay the F-35C mod's. With the parts answering to the Raptor's part names
	// (Names.Canon), the FCS's airframe model and control laws run unchanged. Applied once per aircraft, and only to an
	// aircraft the FCS is about to fly (Registry.GetOrCreate): an AI jet left on the stock fly-by-wire keeps the mod's own
	// airframe.
	internal static partial class F35CAirframe
	{
		public const string ModGuid = "local.f35c.lightning2";

		public const string RootName = "F35C_LightningII";

		internal static readonly AccessTools.FieldRef<AeroPart, PtrAllocation<AeroPartFields>> AP_job = AccessTools.FieldRefAccess<AeroPart, PtrAllocation<AeroPartFields>>("JobFields");

		private static readonly AccessTools.FieldRef<UnitPart, float> UP_baseMass = AccessTools.FieldRefAccess<UnitPart, float>("baseMass");

		private static readonly MethodInfo mApInit = AccessTools.Method(typeof(AeroPart), "AeroPart_OnInitialize");

		private static readonly AccessTools.FieldRef<FuelTank, float> FT_capacity = AccessTools.FieldRefAccess<FuelTank, float>("fuelCapacity");

		private static readonly AccessTools.FieldRef<FuelTank, UnitPart> FT_part = AccessTools.FieldRefAccess<FuelTank, UnitPart>("part");

		private static readonly AccessTools.FieldRef<Turbojet, AnimationCurve> TJ_altitude = AccessTools.FieldRefAccess<Turbojet, AnimationCurve>("altitudeThrust");

		private static readonly AccessTools.FieldRef<Airbrake, float> AB_drag = AccessTools.FieldRefAccess<Airbrake, float>("dragAmount");

		private static readonly AccessTools.FieldRef<Airbrake, float> AB_speed = AccessTools.FieldRefAccess<Airbrake, float>("openSpeed");

		private static readonly AccessTools.FieldRef<ControlSurface, bool> CS_flap = AccessTools.FieldRefAccess<ControlSurface, bool>("flap");

		private static readonly FieldInfo fHlMoving = AccessTools.Field(typeof(HighLiftDevice), "movingParts");

		private static readonly FieldInfo fHlDeployedArea = AccessTools.Field(typeof(HighLiftDevice), "deployedArea");

		private static readonly HashSet<int> applied = new HashSet<int>();

		private static readonly HashSet<int> transplanted = new HashSet<int>();   // AeroPart instance ids

		private static readonly Dictionary<int, int> foilBase = new Dictionary<int, int>();   // AircraftParameters id -> index of the first Raptor foil

		private static Airfoil[] foils;

		// the Raptor engines' altitudeThrust curve (Aryx F-22E 1.0.5 Turbofan): time m, value, in / out tangent
		private static readonly float[] AltitudeThrust = { 0f, 0.99892f, 0f, 0f, 5000f, 1f, -9e-07f, -9e-07f, 21500f, 0.2f, -0.0001394f, -0.0001394f };

		// the Raptor's eight Airbrake elements: 0.6 each (force = dragAmount x air density x v^2 x opening), opening 5 /s
		private const float RaptorAirbrakeDrag = 4.8f, RaptorAirbrakeSpeed = 5f;

		// the Raptor's stock surface ranges (deg): the hinge frames are the Raptor's, so the sign conventions are too
		private const float RaptorServo = 70f, RaptorHldArea = 4f, RaptorHldDeploy = 100f, RaptorHldRetract = 130f;

		private static readonly List<Aircraft> pending = new List<Aircraft>();

		private static readonly HashSet<int> refused = new HashSet<int>();

		private static readonly List<F35CAirframeState> live = new List<F35CAirframeState>();

		// The transplant swaps lift transforms, re-registers parts with the aero job and writes control-surface job fields. The
		// game's control and aero jobs run from the start of a physics step (JobManager.ScheduleJobs) to its end, i.e. while the
		// control filter - where the FCS takes a jet - is running. So taking a jet only queues it here; the work is done in a
		// prefix of ControlJobSettings.Schedule, the first thing ScheduleJobs schedules, when the previous step's jobs are
		// complete and nothing has been scheduled yet. The FCS engages on the next control-filter call (one physics step later).
		public static void Request(Aircraft a)
		{
			if ((UnityEngine.Object)(object)a != null && !pending.Contains(a))
			{
				pending.Add(a);
			}
		}

		public static bool Refused(Aircraft a)
		{
			return (UnityEngine.Object)(object)a != null && refused.Contains(((UnityEngine.Object)(object)a).GetInstanceID());
		}

		public static void SchedulePrefix()
		{
			if (pending.Count > 0)
			{
				for (int i = 0; i < pending.Count; i++)
				{
					Aircraft a = pending[i];
					if ((UnityEngine.Object)(object)a == null)
					{
						continue;
					}
					bool ok = false;
					try
					{
						ok = Apply(a);
					}
					catch (Exception ex)
					{
						// stopped part-way: the jet may now be neither the mod's airframe nor the FCS's. The FCS stays off it; respawn.
						applied.Remove(((UnityEngine.Object)(object)a).GetInstanceID());
						Plugin.Log.LogError("F-35C airframe on " + ((UnityEngine.Object)(object)a).name + " FAILED part-way, the FCS stays off this jet (respawn it; if this repeats, remove the FCS and send this log): " + ex);
					}
					if (!ok)
					{
						refused.Add(((UnityEngine.Object)(object)a).GetInstanceID());
					}
				}
				pending.Clear();
			}
			for (int i = live.Count - 1; i >= 0; i--)
			{
				F35CAirframeState st = live[i];
				if (st == null || (UnityEngine.Object)(object)st.ac == null)
				{
					live.RemoveAt(i);
					continue;
				}
				st.Tick();
			}
		}

		public static bool Applied(Aircraft a)
		{
			return (UnityEngine.Object)(object)a != null && applied.Contains(((UnityEngine.Object)(object)a).GetInstanceID());
		}

		public static bool IsTransplanted(AeroPart ap)
		{
			return (UnityEngine.Object)(object)ap != null && transplanted.Contains(ap.GetInstanceID());
		}

		public static bool IsF35C(Aircraft a)
		{
			if ((UnityEngine.Object)(object)a == null)
			{
				return false;
			}
			// by the prefab's name only: the older US Jets Pack F-35C shares the aircraft name but is a different airframe
			if (((Component)(object)a).gameObject.name.StartsWith(RootName, StringComparison.Ordinal))
			{
				return true;
			}
			try
			{
				return a.definition != null && a.definition.jsonKey == RootName;
			}
			catch
			{
				return false;
			}
		}

		private static string Raw(string n)
		{
			return (n != null && n.EndsWith("(Clone)", StringComparison.Ordinal)) ? n.Substring(0, n.Length - 7) : n;
		}

		private static AnimationCurve Curve(float[] k)
		{
			Keyframe[] keys = new Keyframe[k.Length / 4];
			for (int i = 0; i < keys.Length; i++)
			{
				keys[i] = new Keyframe(k[4 * i], k[4 * i + 1], k[4 * i + 2], k[4 * i + 3]);
			}
			return new AnimationCurve(keys);
		}

		// the three Raptor airfoils, appended once to the F-35C's AircraftParameters (the mod's own foils keep their indices,
		// so a jet left on the mod's airframe is untouched); returns the index of the first
		private static int EnsureFoils(AircraftParameters prm)
		{
			if (prm == null)
			{
				return -1;
			}
			int id = prm.GetInstanceID();
			if (foilBase.TryGetValue(id, out int b) && prm.airfoils != null && b + 2 < prm.airfoils.Length && prm.airfoils[b] != null && prm.airfoils[b].name == FoilNames[0])
			{
				return b;
			}
			if (foils == null)
			{
				foils = new Airfoil[3];
				float[][] l = { Foil0Lift, Foil1Lift, Foil2Lift };
				float[][] d = { Foil0Drag, Foil1Drag, Foil2Drag };
				for (int i = 0; i < 3; i++)
				{
					foils[i] = new Airfoil { name = FoilNames[i], liftCoef = Curve(l[i]), dragCoef = Curve(d[i]) };
				}
			}
			Airfoil[] old = prm.airfoils ?? new Airfoil[0];
			for (int i = 0; i + 2 < old.Length; i++)
			{
				if (old[i] != null && old[i].name == FoilNames[0])
				{
					foilBase[id] = i;
					return i;
				}
			}
			Airfoil[] na = new Airfoil[old.Length + 3];
			Array.Copy(old, na, old.Length);
			for (int i = 0; i < 3; i++)
			{
				na[old.Length + i] = foils[i];
			}
			prm.airfoils = na;
			foilBase[id] = old.Length;
			return old.Length;
		}

		private static Transform NewChild(string name, Transform parent, Vector3 worldPos, Quaternion worldRot)
		{
			GameObject go = new GameObject(name);
			Transform t = go.transform;
			t.SetParent(parent, worldPositionStays: false);
			t.SetPositionAndRotation(worldPos, worldRot);
			return t;
		}

		private static object NewMovingPart(Type mpType, Transform t, Vector3 anglesDeployed)
		{
			object mp = Activator.CreateInstance(mpType, nonPublic: true);
			Traverse tr = Traverse.Create(mp);
			tr.Field("transform").SetValue(t);
			tr.Field("move").SetValue(false);
			tr.Field("rotate").SetValue(true);
			tr.Field("positionRetracted").SetValue(Vector3.zero);
			tr.Field("positionDeployed").SetValue(Vector3.zero);
			tr.Field("anglesRetracted").SetValue(Vector3.zero);
			tr.Field("anglesDeployed").SetValue(anglesDeployed);
			return mp;
		}

		public static bool Apply(Aircraft a)
		{
			if ((UnityEngine.Object)(object)a == null)
			{
				return false;
			}
			int aid = ((UnityEngine.Object)(object)a).GetInstanceID();
			if (applied.Contains(aid))
			{
				return true;
			}
			GameObject go = ((Component)(object)a).gameObject;
			Transform root = go.transform;
			Quaternion rootRot = root.rotation;
			AircraftParameters prm = a.GetAircraftParameters();
			int fb = EnsureFoils(prm);
			if (fb < 0)
			{
				Plugin.Log.LogError("F-35C airframe: no AircraftParameters on " + go.name + " - the airframe is left as the mod's and the FCS stays off this jet.");
				return false;
			}
			// ---- the parts, by the mod's own names
			Dictionary<string, AeroPart> parts = new Dictionary<string, AeroPart>();
			foreach (UnitPart p in a.partLookup)
			{
				if (p is AeroPart ap)
				{
					string n = (ap.gameObject == go) ? "F35C" : Raw(ap.gameObject.name);
					if (!parts.ContainsKey(n))
					{
						parts[n] = ap;
					}
				}
			}
			int missing = 0;
			string firstMissing = null;
			for (int i = 0; i < Parts.Length; i++)
			{
				if (!parts.ContainsKey(Parts[i].part))
				{
					missing++;
					firstMissing = firstMissing ?? Parts[i].part;
				}
			}
			if (missing > 4)
			{
				Plugin.Log.LogError($"F-35C airframe: {missing} of {Parts.Length} parts not found on {go.name} (first: {firstMissing}) - is this F-35C Lightning II 2.0.0? The airframe is left as the mod's and the FCS stays off this jet.");
				return false;
			}
			applied.Add(aid);
			// The older "F-35 Lightning II airframe and surfaces" plugin (for the US Jets Pack F-35C / F-35E) puts its rig, and
			// with it its own airframe model's forces, on every aircraft with "F35" in its name - this one included. Two
			// airframe models on one jet would add up, so its components are taken off this jet (once, here; nothing per frame).
			try
			{
				foreach (MonoBehaviour mb in go.GetComponents<MonoBehaviour>())
				{
					if (mb != null && mb.GetType().Assembly.GetName().Name.StartsWith("F35_Lightning", StringComparison.Ordinal))
					{
						Plugin.Log.LogWarning("F-35C airframe: removed " + mb.GetType().FullName + " (the older F-35 airframe / surfaces plugin) from " + go.name + " - it is not for this mod; uninstall it to stop it attaching.");
						UnityEngine.Object.Destroy(mb);
					}
				}
			}
			catch (Exception exO)
			{
				Plugin.Log.LogWarning("F-35C airframe: check for the older F-35 plugin: " + exO.Message);
			}
			for (int i = 0; i < Parts.Length; i++)
			{
				Names.Set(Parts[i].part == "F35C" ? Raw(go.name) : Parts[i].part, Parts[i].canon);
			}
			bool simple = a.simplePhysics;
			// ---- empty weight: every part's dry mass x DryMassScale (Tom 30 Nov: 2,000 lb lower), so the dry CG stays
			float cut = 0f;
			for (int pi = 0; pi < Parts.Length; pi++)
			{
				if (!parts.TryGetValue(Parts[pi].part, out AeroPart p))
				{
					continue;
				}
				float d = UP_baseMass(p) * (1f - DryMassScale);
				if (d <= 0f)
				{
					continue;
				}
				p.mass -= d;
				UP_baseMass(p) -= d;
				cut += d;
				if (!simple && p.rb != null)
				{
					p.rb.mass = p.mass;
				}
			}
			if (simple && a.rb != null)
			{
				a.rb.mass = Mathf.Max(1000f, a.rb.mass - cut);
			}
			// ---- fuel on the dry CG at every load: the capacities ahead of / behind it rebalanced (same total), the fuel
			// on board spread at one fill ratio
			float fuel = 0f, capNew = 0f;
			List<FuelTank> tanks = Acc.Collect<FuelTank>(a);
			List<float> caps = new List<float>();
			foreach (FuelTank t in tanks)
			{
				UnitPart tp = FT_part(t);
				string tn = (tp == null) ? null : ((tp.gameObject == go) ? "F35C" : Raw(tp.gameObject.name));
				int ti = Array.IndexOf(TankParts, tn);
				float c = (ti >= 0) ? TankCapacityRef[ti] : FT_capacity(t);
				caps.Add(c);
				capNew += c;
				fuel += t.fuelMass;
			}
			float fill = (capNew > 1f) ? Mathf.Clamp01(fuel / capNew) : 0f;
			for (int i = 0; i < tanks.Count; i++)
			{
				FuelTank t = tanks[i];
				UnitPart tp = FT_part(t);
				FT_capacity(t) = caps[i];
				float d = caps[i] * fill - t.fuelMass;
				t.fuelMass += d;
				if (tp != null)
				{
					tp.mass += d;
					if (!simple && tp.rb != null)
					{
						tp.rb.mass = tp.mass;
					}
				}
			}
			// ---- engine: thrust falls off with altitude as the Raptor's does (thrust and afterburner scaling: Registry)
			foreach (Turbojet tj in Acc.Collect<Turbojet>(a))
			{
				TJ_altitude(tj) = Curve(AltitudeThrust);
				Acc.TF_vec(tj) = Vector3.zero;
			}
			// ---- airbrake: the Raptor's eight panels' drag, at the area scale, on the F-35C's one Airbrake
			bool firstBrake = true;
			foreach (Airbrake ab in Acc.Collect<Airbrake>(a))
			{
				AB_drag(ab) = firstBrake ? RaptorAirbrakeDrag * AreaScale : 0f;
				AB_speed(ab) = RaptorAirbrakeSpeed;
				firstBrake = false;
			}
			// ---- control surfaces: the Raptor's hinge frames; the two flaperon pairs on an AoA-drive rotator
			F35CAirframeState st = go.GetComponent<F35CAirframeState>() ?? go.AddComponent<F35CAirframeState>();
			st.ac = a;
			st.parts.Clear();
			st.restFrames.Clear();
			st.colLocal.Clear();
			st.surfNames.Clear();
			st.surfFrame.Clear();
			st.surfHinge.Clear();
			st.surfRotator.Clear();
			st.surfServo.Clear();
			Dictionary<string, Transform> surfaceFrame = new Dictionary<string, Transform>();
			Dictionary<string, Transform> flapServo = new Dictionary<string, Transform>();
			List<ControlSurface> surfaces = Acc.Collect<ControlSurface>(a);
			int ns = 0;
			for (int i = 0; i < Surfaces.Length; i++)
			{
				SurfDef sd = Surfaces[i];
				if (!parts.TryGetValue(sd.part, out AeroPart sp))
				{
					continue;
				}
				ControlSurface cs = surfaces.Find(s => s != null && (UnityEngine.Object)(object)Acc.CS_attached(s) == (UnityEngine.Object)(object)sp);
				GameObject vis = (cs != null) ? Acc.CS_visible(cs) : null;
				if (cs == null || vis == null || vis == sp.gameObject)
				{
					Plugin.Log.LogWarning("F-35C airframe: no usable control surface on " + sd.part + " - left as the mod's.");
					continue;
				}
				bool left = sd.part.EndsWith("_L", StringComparison.Ordinal);
				Transform frame = NewChild("F35C_HingeFrame", sp.transform, root.TransformPoint(CgRef + sd.hinge), rootRot * sd.rot);
				Transform holder = frame;
				Transform visRotator = null, visServo = null;
				if (sd.drive)
				{
					bool flap = sd.part.StartsWith("flap", StringComparison.Ordinal);
					Transform rotator = NewChild(flap ? "FlapAOADrive" : "AileronAOADrive", frame, frame.position, frame.rotation);
					holder = rotator;
					visRotator = rotator;
					if (flap)
					{
						holder = NewChild("HighLiftServo", rotator, frame.position, frame.rotation);
						flapServo[left ? "L" : "R"] = holder;
						visServo = holder;
					}
					F35CFlapDrive drv = cs.gameObject.GetComponent<F35CFlapDrive>() ?? cs.gameObject.AddComponent<F35CFlapDrive>();
					drv.rotator = rotator;
				}
				vis.transform.SetParent(holder, worldPositionStays: false);
				vis.transform.localPosition = Vector3.zero;
				vis.transform.localRotation = Quaternion.identity;
				Acc.AP_liftNormal(sp) = vis.transform;
				surfaceFrame[sd.part] = frame;
				st.surfNames.Add(sd.part);
				st.surfFrame.Add(frame);
				st.surfHinge.Add(vis.transform);
				st.surfRotator.Add(visRotator);
				st.surfServo.Add(visServo);
				// the Raptor's stock ranges, signs included (the FCS writes its own while it flies the jet)
				float pr = 0f, rr = 0f, yr = 0f;
				if (sd.part.StartsWith("elevator", StringComparison.Ordinal))
				{
					pr = -20f;
					rr = left ? -10f : 10f;
				}
				else if (sd.part.StartsWith("flap", StringComparison.Ordinal))
				{
					rr = left ? -12f : 12f;
					yr = left ? 2f : -2f;
				}
				else if (sd.part.StartsWith("aileron", StringComparison.Ordinal))
				{
					rr = left ? -18f : 18f;
					yr = left ? 2f : -2f;
				}
				else
				{
					yr = left ? 28f : -28f;
				}
				Acc.CS_pitchRange(cs) = pr;
				Acc.CS_rollRange(cs) = rr;
				Acc.CS_yawRange(cs) = yr;
				Acc.CS_brakeRange(cs) = 0f;
				Acc.CS_maxSplit(cs) = 0f;
				Acc.CS_servo(cs) = RaptorServo;
				CS_flap(cs) = false;
				if (Acc.JobCreated(cs))
				{
					ref ControlSurfaceFields jf = ref Acc.Job(cs);
					jf.restingRotation = Quaternion.identity;
					jf.pitchRange = pr;
					jf.rollRange = rr;
					jf.yawRange = yr;
					jf.brakeRange = 0f;
					jf.maxSplit = 0f;
					jf.flap = false;
					jf.servoSpeed = RaptorServo;
				}
				ns++;
			}
			// ---- the aerodynamic elements
			int np = 0;
			for (int i = 0; i < Parts.Length; i++)
			{
				PartDef pd = Parts[i];
				if (!parts.TryGetValue(pd.part, out AeroPart ap))
				{
					continue;
				}
				Transform rest;
				if (surfaceFrame.TryGetValue(pd.part, out Transform sf))
				{
					rest = sf;
				}
				else
				{
					rest = NewChild("F35C_LiftFrame", ap.transform, ap.transform.position, rootRot * pd.lift);
					Acc.AP_liftNormal(ap) = rest;
				}
				Acc.AP_wingArea(ap) = pd.wingArea;
				Acc.AP_dragArea(ap) = pd.dragArea;
				if (pd.airfoil >= 0)
				{
					Acc.AP_airfoil(ap) = fb + pd.airfoil;
				}
				if (ap.rb != null)
				{
					Acc.AP_centerOfLift(ap) = Quaternion.Inverse(rest.rotation) * (root.TransformPoint(CgRef + pd.col) - ap.rb.worldCenterOfMass);
				}
				st.parts.Add(ap);
				st.restFrames.Add(rest);
				st.colLocal.Add(CgRef + pd.col);
				transplanted.Add(ap.GetInstanceID());
				// the aero job holds the lift transform and the centre of lift it was registered with: register again
				try
				{
					if (AP_job(ap).IsCreated && mApInit != null)
					{
						ap.UnregisterFromJob();
						mApInit.Invoke(ap, null);
					}
				}
				catch (Exception ex)
				{
					Plugin.Log.LogError("F-35C airframe: aero job registration of " + pd.part + ": " + ex.Message);
				}
				np++;
			}
			st.Refresh();
			// the parts' charts (their Raptor foils, remapped per family) queued now, so the aero job that is scheduled next in
			// this physics step already flies them
			try
			{
				Plugin.SyncAirframe();
				StallStaggerJobs.Register(a);
			}
			catch (Exception exS)
			{
				Plugin.Log.LogError("F-35C airframe: aero charts: " + exS.Message);
			}
			if (!live.Contains(st))
			{
				live.Add(st);
			}
			// ---- high-lift devices: the Raptor's (on the rear wing panel, flap droop servo + three slat stations per side)
			int nh = 0;
			Type mpType = (fHlMoving != null) ? fHlMoving.FieldType.GetElementType() : null;
			foreach (HighLiftDevice h in Acc.Collect<HighLiftDevice>(a))
			{
				AeroPart hp = Acc.HL_part(h);
				if (hp == null || mpType == null)
				{
					continue;
				}
				string side = Raw(hp.gameObject.name).EndsWith("_L", StringComparison.Ordinal) ? "L" : "R";
				if (!parts.TryGetValue("wing1b_" + side, out AeroPart host))
				{
					continue;
				}
				List<object> moving = new List<object>();
				if (flapServo.TryGetValue(side, out Transform servo))
				{
					moving.Add(NewMovingPart(mpType, servo, new Vector3(-15f, 0f, 0f)));
				}
				for (int i = 0; i < Slats.Length; i++)
				{
					SlatDef sl = Slats[i];
					if (!sl.name.Contains("_Slat_" + side) || !parts.TryGetValue(sl.host, out AeroPart sh))
					{
						continue;
					}
					Transform pivot = NewChild("Pivot", sh.transform, root.TransformPoint(CgRef + sl.pos), rootRot * sl.rot);
					Transform slat = NewChild(sl.name, pivot, pivot.position, pivot.rotation);
					moving.Add(NewMovingPart(mpType, slat, new Vector3(15f, 0f, 0f)));
					int seg = sl.name[sl.name.Length - 1] - '1';
					if (seg >= 0 && seg < 3)
					{
						st.slats[(side == "L" ? 0 : 3) + seg] = slat;
					}
				}
				Array arr = Array.CreateInstance(mpType, moving.Count);
				for (int i = 0; i < moving.Count; i++)
				{
					arr.SetValue(moving[i], i);
				}
				fHlMoving.SetValue(h, arr);
				Acc.HL_part(h) = host;
				Acc.HL_speedDep(h) = RaptorHldDeploy;
				Acc.HL_speedRet(h) = RaptorHldRetract;
				Acc.HL_alphaMin(h) = 0f;
				Acc.HL_alphaFactor(h) = 0f;
				if (fHlDeployedArea != null)
				{
					fHlDeployedArea.SetValue(h, RaptorHldArea * AreaScale);
				}
				Acc.HL_areaRet(h) = Acc.AP_wingArea(host);
				Acc.HL_areaDep(h) = Acc.AP_wingArea(host) + RaptorHldArea * AreaScale;
				Acc.HL_position(h) = 0f;
				nh++;
			}
			Plugin.Log.LogInfo($"F-35C airframe on {go.name}: {np} of {Parts.Length} aerodynamic elements placed about the reference CG {CgRef} (area scale {AreaScale:F3}), {ns} control surfaces on the model's hinge frames, {nh} high-lift devices, {tanks.Count} tanks rebalanced ({fuel:F0} kg on board, fill {fill:P0}), empty weight -{cut:F0} kg, {(simple ? "simple" : "complex")} physics.");
			return true;
		}
	}
}
