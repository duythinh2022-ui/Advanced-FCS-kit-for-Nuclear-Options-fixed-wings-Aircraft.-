using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace F35C_LightningII.FCS
{
	// F-35C FCS 0.1.0: shows the FCS's surface positions on the F-35C Lightning II mod's model. The mod animates its model
	// from its own control-surface hinges, with its own travel constants (38 / 30 / 22 / 26 deg) and a speed schedule for
	// the leading-edge flaps. On a jet with the transplanted airframe the surfaces sit on the FCS's hinge frames instead and
	// travel further (stabs +35 / -30, flaperons and rudders +-35), the flaperons add their AoA drive, and the leading-edge
	// flaps are the FCS's slats. After the mod's own LateUpdate this poses the same model pivots from the actual hinge
	// angles: each of the mod's clips is taken as "rest pose -> end pose" per pivot and followed in proportion to the
	// angle, past the clip's end where the surface travels further. Which clip of a pair a deflection belongs to, and
	// which way is which, is worked out from the geometry (where the trailing edge goes), not from names or signs.
	internal static class F35CVisualBridge
	{
		private sealed class ClipPose
		{
			public int[] idx;
			public Quaternion[] q0;
			public Vector3[] axis;
			public float[] ang;
			public Vector3[] p0, p1;
			public bool[] hasPos;
			public float mainAngle;   // deg, the largest rotation in the clip
			public Vector3 teDisp;    // where the trailing edge goes at the clip's end, aircraft axes (unit of a 1 m chord)
			public string[] pivotNames;
		}

		private sealed class Rig
		{
			public Aircraft ac;
			public Transform[] pivots;
			public F35CAirframeState st;
			public float nextLook;
			public Airbrake brake;
			// per surface (order of st.surfNames): the pair of clips and the sign that turns the hinge angle into "clip A"
			public ClipPose[] a, b;
			public float[] sign;
			public bool[] rudder, leftSide;
			public int[] kind;   // 0 stabilator / rudder, 1 inner flaperon (flap), 2 outer flaperon (aileron)
			public ClipPose leL, leR;
			public bool ready;
		}

		private static Type visualType;
		private static FieldInfo fAircraft, fPivots, fAirframe, fClips;
		private static MethodInfo mSample;
		private static readonly Dictionary<int, Rig> rigs = new Dictionary<int, Rig>();
		private static readonly Dictionary<string, ClipPose> poses = new Dictionary<string, ClipPose>();
		private static bool failedOnce;
		// the Raptor's airbrake pose (Aryx's Airbrake components: maxAngle 15 on the flaperon and rudder visuals)
		private const float AirbrakePoseDeg = 15f;
		private static readonly object[] sampleArgs = new object[2];

		public static void Install(Harmony h)
		{
			try
			{
				if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(F35CAirframe.ModGuid, out BepInEx.PluginInfo info) || info == null || info.Instance == null)
				{
					Plugin.Log.LogWarning("F-35C Lightning II mod (" + F35CAirframe.ModGuid + ") not loaded - nothing for this FCS to fly.");
					return;
				}
				visualType = info.Instance.GetType().Assembly.GetType("F35C.F35CVisual");
				if (visualType == null)
				{
					Plugin.Log.LogWarning("F-35C visual bridge: F35C.F35CVisual not found in " + info.Metadata.Name + " " + info.Metadata.Version + " - the model keeps the mod's own surface animation.");
					return;
				}
				fAircraft = AccessTools.Field(visualType, "aircraft");
				fPivots = AccessTools.Field(visualType, "bodyPivots");
				fAirframe = AccessTools.Field(visualType, "airframe");
				MethodInfo late = AccessTools.Method(visualType, "LateUpdate");
				if (fAircraft == null || fPivots == null || fAirframe == null || late == null)
				{
					Plugin.Log.LogWarning("F-35C visual bridge: the mod's visual component changed (fields not found) - the model keeps the mod's own surface animation.");
					visualType = null;
					return;
				}
				h.Patch(late, null, new HarmonyMethod(typeof(F35CVisualBridge), "LatePostfix"));
				Plugin.Log.LogInfo("Installed hook: F35CVisual.LateUpdate (" + info.Metadata.Name + " " + info.Metadata.Version + ")");
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("F-35C visual bridge: " + ex);
			}
		}

		public static void LatePostfix(MonoBehaviour __instance)
		{
			if (__instance == null || visualType == null)
			{
				return;
			}
			try
			{
				int id = __instance.GetInstanceID();
				if (!rigs.TryGetValue(id, out Rig r))
				{
					if (rigs.Count > 64)
					{
						Prune();
					}
					r = new Rig { ac = fAircraft.GetValue(__instance) as Aircraft, pivots = fPivots.GetValue(__instance) as Transform[] };
					rigs[id] = r;
				}
				if ((UnityEngine.Object)(object)r.ac == null || r.pivots == null)
				{
					return;
				}
				if (!r.ready)
				{
					float now = Time.unscaledTime;
					if (now < r.nextLook)
					{
						return;
					}
					r.nextLook = now + 1f;
					r.st = ((Component)(object)r.ac).GetComponent<F35CAirframeState>();
					if (r.st == null || r.st.surfNames.Count == 0)
					{
						return;   // not a transplanted jet (yet): the mod's own animation stands
					}
					Build(__instance, r);
					if (!r.ready)
					{
						return;
					}
				}
				Pose(r);
			}
			catch (Exception ex)
			{
				if (!failedOnce)
				{
					failedOnce = true;
					Plugin.Log.LogError("F-35C visual bridge (the model keeps the mod's own animation): " + ex);
				}
				visualType = null;
			}
		}

		private static void Prune()
		{
			List<int> dead = null;
			foreach (KeyValuePair<int, Rig> kv in rigs)
			{
				if ((UnityEngine.Object)(object)kv.Value.ac == null)
				{
					(dead ?? (dead = new List<int>())).Add(kv.Key);
				}
			}
			if (dead != null)
			{
				foreach (int k in dead)
				{
					rigs.Remove(k);
				}
			}
		}

		private static float AngleX(Transform t)
		{
			if (t == null)
			{
				return 0f;
			}
			float e = t.localEulerAngles.x;
			return (e > 180f) ? (e - 360f) : e;
		}

		// one clip as rest pose -> end pose per pivot (the same for every F-35C: kept by clip name)
		private static ClipPose PoseOf(string clip, MonoBehaviour visual, Rig r)
		{
			if (poses.TryGetValue(clip, out ClipPose cp))
			{
				return cp;
			}
			object actor = fAirframe.GetValue(visual);
			if (actor == null)
			{
				return null;
			}
			if (fClips == null)
			{
				fClips = AccessTools.Field(actor.GetType(), "Clips");
			}
			IDictionary clips = (fClips != null) ? (fClips.GetValue(actor) as IDictionary) : null;
			if (clips == null || !clips.Contains(clip))
			{
				poses[clip] = null;
				return null;
			}
			object motion = clips[clip];
			if (mSample == null)
			{
				mSample = AccessTools.Method(motion.GetType(), "Sample");
			}
			Transform[] pv = r.pivots;
			int n = pv.Length;
			Quaternion[] q0 = new Quaternion[n], q1 = new Quaternion[n];
			Vector3[] p0 = new Vector3[n], p1 = new Vector3[n];
			sampleArgs[0] = pv;
			sampleArgs[1] = 0f;
			mSample.Invoke(motion, sampleArgs);
			for (int i = 0; i < n; i++)
			{
				if (pv[i] != null)
				{
					q0[i] = pv[i].localRotation;
					p0[i] = pv[i].localPosition;
				}
			}
			sampleArgs[1] = 1f;
			mSample.Invoke(motion, sampleArgs);
			List<int> idx = new List<int>();
			for (int i = 0; i < n; i++)
			{
				if (pv[i] != null)
				{
					q1[i] = pv[i].localRotation;
					p1[i] = pv[i].localPosition;
					if (Quaternion.Angle(q0[i], q1[i]) > 0.05f || (p1[i] - p0[i]).sqrMagnitude > 1e-8f)
					{
						idx.Add(i);
					}
				}
			}
			sampleArgs[1] = 0f;
			mSample.Invoke(motion, sampleArgs);
			cp = new ClipPose { idx = idx.ToArray() };
			int m = cp.idx.Length;
			cp.q0 = new Quaternion[m];
			cp.axis = new Vector3[m];
			cp.ang = new float[m];
			cp.p0 = new Vector3[m];
			cp.p1 = new Vector3[m];
			cp.hasPos = new bool[m];
			cp.pivotNames = new string[m];
			Transform root = ((Component)(object)r.ac).transform;
			for (int k = 0; k < m; k++)
			{
				int i = cp.idx[k];
				cp.q0[k] = q0[i];
				Quaternion d = Quaternion.Inverse(q0[i]) * q1[i];
				if (d.w < 0f)
				{
					d = new Quaternion(-d.x, -d.y, -d.z, -d.w);
				}
				d.ToAngleAxis(out float ang, out Vector3 ax);
				if (!(ang > 0.0001f) || float.IsNaN(ax.x))
				{
					ang = 0f;
					ax = Vector3.right;
				}
				cp.ang[k] = ang;
				cp.axis[k] = ax;
				cp.p0[k] = p0[i];
				cp.p1[k] = p1[i];
				cp.hasPos[k] = (p1[i] - p0[i]).sqrMagnitude > 1e-8f;
				cp.pivotNames[k] = pv[i].name;
				if (ang > cp.mainAngle)
				{
					cp.mainAngle = ang;
					// the trailing edge (a point 1 m aft of the pivot) from the rest pose to the end pose, in aircraft axes
					Quaternion par = (pv[i].parent != null) ? pv[i].parent.rotation : Quaternion.identity;
					Quaternion w = par * q1[i] * Quaternion.Inverse(q0[i]) * Quaternion.Inverse(par);
					Vector3 aft = -root.forward;
					cp.teDisp = Quaternion.Inverse(root.rotation) * (w * aft - aft);
				}
			}
			poses[clip] = cp;
			return cp;
		}

		private static void Build(MonoBehaviour visual, Rig r)
		{
			F35CAirframeState st = r.st;
			int n = st.surfNames.Count;
			r.a = new ClipPose[n];
			r.b = new ClipPose[n];
			r.sign = new float[n];
			r.rudder = new bool[n];
			r.leftSide = new bool[n];
			r.kind = new int[n];
			Transform root = ((Component)(object)r.ac).transform;
			Quaternion inv = Quaternion.Inverse(root.rotation);
			int found = 0;
			for (int i = 0; i < n; i++)
			{
				string s = st.surfNames[i];
				bool left = s.EndsWith("_L", StringComparison.Ordinal);
				string side = left ? "L" : "R";
				string a, b;
				if (s.StartsWith("elevator", StringComparison.Ordinal))
				{
					a = "Elevator_" + side + "_Up";
					b = "Elevator_" + side + "_Down";
				}
				else if (s.StartsWith("rudder", StringComparison.Ordinal))
				{
					a = "Rudder_" + side + "_Pos";
					b = "Rudder_" + side + "_Neg";
					r.rudder[i] = true;
				}
				else if (s.StartsWith("flap", StringComparison.Ordinal))
				{
					a = "Flap_" + side + "_Up";
					b = "Flap_" + side + "_Down";
					r.kind[i] = 1;
				}
				else
				{
					a = "Aileron_" + side + "_Up";
					b = "Aileron_" + side + "_Down";
					r.kind[i] = 2;
				}
				r.leftSide[i] = left;
				r.a[i] = PoseOf(a, visual, r);
				r.b[i] = PoseOf(b, visual, r);
				if (r.a[i] == null || r.a[i].mainAngle < 0.5f || st.surfFrame[i] == null)
				{
					r.a[i] = null;
					continue;
				}
				// +1 deg about the physical hinge: where does the trailing edge go, against clip A's end pose
				Vector3 hinge = inv * st.surfFrame[i].right;
				Vector3 aft = new Vector3(0f, 0f, -1f);
				Vector3 d = Quaternion.AngleAxis(1f, hinge) * aft - aft;
				float dot = r.rudder[i] ? (d.x * r.a[i].teDisp.x) : (d.y * r.a[i].teDisp.y);
				r.sign[i] = (dot >= 0f) ? 1f : -1f;
				found++;
			}
			r.leL = PoseOf("LEFlap_L", visual, r);
			r.leR = PoseOf("LEFlap_R", visual, r);
			foreach (Airbrake ab in Acc.Collect<Airbrake>(r.ac))
			{
				r.brake = ab;
				break;
			}
			r.ready = found > 0;
			Plugin.Log.LogInfo($"F-35C visual bridge on {((UnityEngine.Object)(object)r.ac).name}: {found} of {n} control surfaces and {((r.leL != null && r.leR != null) ? "both" : "no")} leading-edge flap clips taken over from the mod's animation.");
		}

		// follow a clip to `f` of its travel (f may pass 1); onlyNameContains limits it to one pivot family (leading-edge segments)
		private static void Follow(ClipPose cp, Transform[] pv, float f, string onlyNameContains = null)
		{
			if (cp == null)
			{
				return;
			}
			for (int k = 0; k < cp.idx.Length; k++)
			{
				Transform t = pv[cp.idx[k]];
				if (t == null || (onlyNameContains != null && cp.pivotNames[k].IndexOf(onlyNameContains, StringComparison.Ordinal) < 0))
				{
					continue;
				}
				t.localRotation = cp.q0[k] * Quaternion.AngleAxis(cp.ang[k] * f, cp.axis[k]);
				if (cp.hasPos[k])
				{
					t.localPosition = Vector3.LerpUnclamped(cp.p0[k], cp.p1[k], f);
				}
			}
		}

		private static void Pose(Rig r)
		{
			F35CAirframeState st = r.st;
			if (st == null)
			{
				r.ready = false;
				return;
			}
			float brake = (r.brake != null && r.brake.isActiveAndEnabled) ? Mathf.Clamp01(Hooks.AB_open(r.brake)) : 0f;
			float gnd = 0f;
			if (brake > 0f)
			{
				FcsController fc = Registry.Find(r.ac);
				gnd = (fc != null) ? Mathf.Clamp01(fc.groundBrake) : 0f;
			}
			for (int i = 0; i < st.surfNames.Count && i < r.a.Length; i++)
			{
				ClipPose a = r.a[i];
				if (a == null)
				{
					continue;
				}
				float deg = AngleX(st.surfHinge[i]) + AngleX(st.surfRotator[i]) + AngleX(st.surfServo[i]);
				float v = r.sign[i] * deg / a.mainAngle;   // + = clip A, in units of its travel
				if (brake > 0f)
				{
					// 0.1.1 (Tom 30 Nov 23:15: "in the air only the rudders deploy for speed brakes, the flaperons did nothing"): the
					// Raptor's speedbrake pose, as Aryx's eight Airbrake components set it on his model - outer flaperons 15 deg up,
					// inner flaperons 15 deg down, both rudders toed 15 deg - on top of where the FCS has each surface. It is the
					// model's pose, as on the Raptor: the brake's drag is the airbrake's own force. On the ground the FCS's aero-brake
					// has both flaperon pairs up at their travel, so the flaperons' share fades out with it (the rudders keep theirs).
					if (r.rudder[i])
					{
						v += (r.leftSide[i] ? AirbrakePoseDeg : -AirbrakePoseDeg) / a.mainAngle * brake;
					}
					else if (r.kind[i] == 1)
					{
						v -= AirbrakePoseDeg / a.mainAngle * brake * (1f - gnd);
					}
					else if (r.kind[i] == 2)
					{
						v += AirbrakePoseDeg / a.mainAngle * brake * (1f - gnd);
					}
				}
				v = Mathf.Clamp(v, -1.5f, 1.5f);
				if (v >= 0f)
				{
					Follow(a, r.pivots, v);
				}
				else
				{
					ClipPose b = r.b[i];
					if (b != null && b.mainAngle > 0.5f)
					{
						Follow(b, r.pivots, -v * a.mainAngle / b.mainAngle);
					}
					else
					{
						Follow(a, r.pivots, v);
					}
				}
			}
			// leading-edge flaps: the FCS's slats. The model has two segments a side, and so has the FCS (0.1.1, SlatOuterPair):
			// the inner one is station 1, the outer one stations 2 and 3 moving as one surface.
			for (int sd = 0; sd < 2; sd++)
			{
				ClipPose le = (sd == 0) ? r.leL : r.leR;
				if (le == null || le.mainAngle < 0.5f)
				{
					continue;
				}
				float inner = AngleX(st.slats[sd * 3]);
				float outer = AngleX(st.slats[sd * 3 + 1]);
				Follow(le, r.pivots, Mathf.Clamp(inner / le.mainAngle, 0f, 1.3f), "FrontFlap_02");
				Follow(le, r.pivots, Mathf.Clamp(outer / le.mainAngle, 0f, 1.3f), "FrontFlap_01");
			}
		}
	}
}
