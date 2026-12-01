using System.Collections.Generic;
using NuclearOption.Jobs;
using UnityEngine;

namespace F35C_LightningII.FCS
{
	// 2.2.0: game-side flap-camber coupling (see Camber). Adds, every physics step, the host part's force increment for
	// its control surface's current deflection, at the host's centre of lift.
	internal class CamberForce : MonoBehaviour
	{
		private Aircraft ac;

		private readonly List<ControlSurface> surfs = new List<ControlSurface>();

		private readonly List<AeroPart> hosts = new List<AeroPart>();

		private readonly List<AirfoilTable> tables = new List<AirfoilTable>();

		private AirfoilScaleForce scale;

		private bool scaleLooked;

		public static int Attach(Aircraft a)
		{
			if (a == null)
			{
				return 0;
			}
			GameObject go = ((Component)(object)a).gameObject;
			if (go.GetComponent<CamberForce>() != null)
			{
				return 0;
			}
			AircraftParameters prm = a.GetAircraftParameters();
			Dictionary<string, AeroPart> byName = new Dictionary<string, AeroPart>();
			foreach (UnitPart p in a.partLookup)
			{
				if (p is AeroPart ap)
				{
					byName[Names.Canon(ap.gameObject.name).Replace("Aryx_KingRaptor_", "")] = ap;
				}
			}
			CamberForce c = null;
			foreach (ControlSurface cs in Acc.Collect<ControlSurface>(a))
			{
				string hn = Camber.HostOf(Names.Canon(cs.gameObject.name));
				if (hn == null || !byName.TryGetValue(hn, out var host))
				{
					continue;
				}
				int idx = Acc.AP_airfoil(host);
				Airfoil af = (idx >= 0 && prm != null && prm.airfoils != null && idx < prm.airfoils.Length) ? prm.airfoils[idx] : null;
				if (af == null || af.liftCoef == null || af.dragCoef == null || Acc.CS_visible(cs) == null)
				{
					continue;
				}
				if (c == null)
				{
					c = go.AddComponent<CamberForce>();
					c.ac = a;
				}
				c.surfs.Add(cs);
				c.hosts.Add(host);
				c.tables.Add(StallStagger.TableFor(host, af, liftShaped: false));
			}
			return (c != null) ? c.surfs.Count : 0;
		}

		// F-22E 3.1.3: timed for the TickTimerLog line (this force hook runs in the game's FixedUpdate, outside the FCS tick)
		private void FixedUpdate()
		{
			if (!Plugin.TickTimerLog)
			{
				FixedUpdateBody();
				return;
			}
			long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
			FixedUpdateBody();
			HookTimer.Note(1, (UnityEngine.Object)(object)ac != null && (UnityEngine.Object)(object)ac.Player != null, System.Diagnostics.Stopwatch.GetTimestamp() - t0);
		}

		private void FixedUpdateBody()
		{
			if ((Object)(object)ac == null)
			{
				Destroy(this);
				return;
			}
			if (!ac.LocalSim || (Plugin.FinCamberK <= 0f && Plugin.WingCamberK <= 0f))
			{
				return;
			}
			float rho = ac.airDensity;
			if (rho <= 0f)
			{
				return;
			}
			Vector3 wind = Vector3.zero;
			try
			{
				wind = ac.GetWindVelocity();
			}
			catch
			{
			}
			for (int i = 0; i < surfs.Count; i++)
			{
				ControlSurface cs = surfs[i];
				AeroPart host = hosts[i];
				if (cs == null || host == null || host.rb == null || host.IsDetached() || !Acc.JobCreated(cs))
				{
					continue;
				}
				ref ControlSurfaceFields job = ref Acc.Job(cs);
				if (job.IsDetached)
				{
					continue;
				}
				float k = Camber.KForName(Names.Canon(cs.gameObject.name));
				if (k <= 0f)
				{
					continue;
				}
				Transform vis = Acc.CS_visible(cs).transform;
				float delta = Camber.DeflectionOf(vis, job.restingRotation);
				Transform lt = Acc.AP_liftNormal(host);
				if (lt == null)
				{
					continue;
				}
				Vector3 v = host.rb.velocity - wind;
				float v2 = v.sqrMagnitude;
				if (v2 < 25f)
				{
					continue;
				}
				float qS = 0.5f * rho * v2 * Acc.AP_wingArea(host) * Acc.AP_wingEff(host);
				Vector3 dF = Camber.Delta(v, lt.rotation, vis.rotation * Vector3.right, k, delta, tables[i], qS);
				if (dF.sqrMagnitude > 0f)
				{
					// 4.8.0: a host whose airfoil force is scaled (fin blanking, slat-coupled aft lift) has its camber increment scaled too
					if (FcsController.FinBlankMin != 1f || FcsController.SlatAftGain != 0f)
					{
						if (!scaleLooked)
						{
							scaleLooked = true;
							scale = ((Component)(object)ac).gameObject.GetComponent<AirfoilScaleForce>();
						}
						if (scale != null)
						{
							dF *= scale.ScaleOf(host);
						}
					}
					host.rb.AddForceAtPosition(dF, host.rb.worldCenterOfMass + lt.rotation * Acc.AP_centerOfLift(host));
				}
			}
		}
	}
}
