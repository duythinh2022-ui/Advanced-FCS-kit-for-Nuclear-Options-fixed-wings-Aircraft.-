using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using NuclearOption.Jobs;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace F35C_LightningII.FCS
{
	// 2.0.0: puts StallStagger's remapped lift/drag curves into the game's aero job.
	// The aero job (AeroJob_Math) reads each part's lift and drag from one global chart array (128 points per airfoil,
	// built once by JobManager.GenerateCharts) at the part's job-field airfoilID. The remapped charts are appended to
	// that array and the staggered surfaces' airfoilID pointed at them. Both happen in a prefix of
	// AeroJobSettings.Schedule: the previous aero job was completed in FixedUpdateLate, so nothing is reading the array
	// while it is swapped. Registration (Registry.EnsureSetup) only queues the part.
	internal static class StallStaggerJobs
	{
		private static readonly AccessTools.FieldRef<AeroPart, int> AP_airfoilID = AccessTools.FieldRefAccess<AeroPart, int>("airfoilID");

		private static readonly AccessTools.FieldRef<AeroPart, PtrAllocation<AeroPartFields>> AP_job = AccessTools.FieldRefAccess<AeroPart, PtrAllocation<AeroPartFields>>("JobFields");

		private static readonly AccessTools.FieldRef<AeroJobSettings, JobHandle> AJ_handleMath = AccessTools.FieldRefAccess<AeroJobSettings, JobHandle>("handleMath");

		private sealed class Entry
		{
			public AeroPart part;

			public Airfoil af;

			public StallStagger.Fam fam;

			public string key;

			public float peak;

			public float slope;
		}

		private sealed class State
		{
			public int length;

			public readonly Dictionary<string, int> ids = new Dictionary<string, int>();

			// F-35C 0.1.9: four values of each chart this plugin wrote, to tell "another plugin appended its charts" (ours are still
			// where we put them) from "the game regenerated the array" (they are gone)
			public readonly Dictionary<string, Vector4> sig = new Dictionary<string, Vector4>();
		}

		private static readonly List<Entry> entries = new List<Entry>();

		private static readonly HashSet<int> registered = new HashSet<int>();

		private static readonly ConditionalWeakTable<AeroJobSettings, State> states = new ConditionalWeakTable<AeroJobSettings, State>();

		private static bool loggedError;

		private static int loggedCharts;

		public static int Register(Aircraft a)
		{
			if (a == null)
			{
				return 0;
			}
			// F-35C: with StallStagger off the transplanted parts still need their Raptor foils charted (as plain parts)
			bool staggerOn = StallStagger.Enabled;
			AircraftParameters prm = a.GetAircraftParameters();
			int n = 0;
			foreach (UnitPart p in a.partLookup)
			{
				if (!(p is AeroPart ap) || !registered.Add(ap.GetInstanceID()))
				{
					continue;
				}
				StallStagger.Fam f = staggerOn ? StallStagger.FamilyOf(Names.Canon(ap.gameObject.name)) : StallStagger.Fam.None;
				int idx = Acc.AP_airfoil(ap);
				bool plain = f == StallStagger.Fam.None;
				if ((plain && !F35CAirframe.IsTransplanted(ap)) || prm == null || prm.airfoils == null || idx < 0 || idx >= prm.airfoils.Length)
				{
					continue;
				}
				Airfoil af = prm.airfoils[idx];
				if (af == null || af.liftCoef == null || af.dragCoef == null)
				{
					continue;
				}
				entries.Add(new Entry
				{
					part = ap,
					af = af,
					fam = f,
					key = plain ? ("plain|" + af.GetHashCode()) : StallStagger.Key(af, f),
					peak = StallStagger.PeakFor(f),
					slope = Plugin.StallStaggerLiftSlope
				});
				n++;
			}
			return n;
		}

		public static void SchedulePrefix(AeroJobSettings __instance)
		{
			if (entries.Count == 0 || __instance == null)
			{
				return;
			}
			try
			{
				if (!__instance.liftCharts.IsCreated || !__instance.dragCharts.IsCreated)
				{
					return;
				}
				State st = states.GetOrCreateValue(__instance);
				if (st.length != __instance.liftCharts.Length)
				{
					// F-35C 0.1.9 (Tom 1 Dec 23:07: FPS dropped for a few seconds after ejecting from one jet and spawning in another): the array's
					// length changes whenever ANY FCS plugin appends its charts, not only when the game regenerates it. Every plugin read
					// a length change as "regenerated", forgot its ids and appended its charts again, which changed the length for the
					// next plugin: with an F-22E and an F-35C alive together (the abandoned jet and the new one) the two re-appended
					// every physics tick, each time copying the whole and still growing array (23:03 log: charts 72 -> 208 in the first
					// 16 rounds logged, and it went on until the abandoned jet was gone). Now a chart is forgotten only if it is
					// really gone: beyond the end of the array or holding other values than we wrote. Appending by another plugin
					// copies ours unchanged, so they stay.
					int len = __instance.liftCharts.Length;
					List<string> gone = null;
					foreach (KeyValuePair<string, int> kv in st.ids)
					{
						if (!st.sig.TryGetValue(kv.Key, out Vector4 sg) || !SigMatches(__instance, kv.Value, len, sg))
						{
							if (gone == null)
							{
								gone = new List<string>();
							}
							gone.Add(kv.Key);
						}
					}
					if (gone != null)
					{
						foreach (string g in gone)
						{
							st.ids.Remove(g);
							st.sig.Remove(g);
						}
					}
					st.length = len;
				}
				List<Entry> need = null;
				for (int i = entries.Count - 1; i >= 0; i--)
				{
					Entry e = entries[i];
					if ((UnityEngine.Object)(object)e.part == null)
					{
						entries.RemoveAt(i);
						continue;
					}
					if (!st.ids.ContainsKey(e.key))
					{
						if (need == null)
						{
							need = new List<Entry>();
						}
						if (!need.Exists(x => x.key == e.key))
						{
							need.Add(e);
						}
					}
				}
				if (need != null)
				{
					Extend(__instance, st, need);
				}
				for (int j = 0; j < entries.Count; j++)
				{
					Entry e2 = entries[j];
					if (!st.ids.TryGetValue(e2.key, out int id))
					{
						continue;
					}
					AP_airfoilID(e2.part) = id;
					ref PtrAllocation<AeroPartFields> pa = ref AP_job(e2.part);
					if (pa.IsCreated && pa.Ref().airfoilID != id)
					{
						pa.Ref().airfoilID = id;
					}
				}
			}
			catch (Exception ex)
			{
				if (!loggedError)
				{
					loggedError = true;
					Plugin.Log.LogError("F-35C staggered stall (aero job charts): " + ex);
				}
			}
		}

		private const int SigA = 20, SigB = 64, SigC = 100;

		private static bool SigMatches(AeroJobSettings js, int id, int len, Vector4 sg)
		{
			int off = id * StallStagger.ChartN;
			if (id < 0 || off + StallStagger.ChartN > len || off + StallStagger.ChartN > js.dragCharts.Length)
			{
				return false;
			}
			return Same(js.liftCharts[off + SigA], sg.x) && Same(js.liftCharts[off + SigB], sg.y) && Same(js.liftCharts[off + SigC], sg.z) && Same(js.dragCharts[off + SigB], sg.w);
		}

		private static bool Same(float a, float b)
		{
			return a == b || (float.IsNaN(a) && float.IsNaN(b));
		}

		private static void Extend(AeroJobSettings js, State st, List<Entry> need)
		{
			AJ_handleMath(js).Complete();
			int n0 = js.liftCharts.Length;
			int n1 = n0 + need.Count * StallStagger.ChartN;
			NativeArray<float> lift = new NativeArray<float>(n1, Unity.Collections.Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
			NativeArray<float> drag = new NativeArray<float>(n1, Unity.Collections.Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
			NativeArray<float>.Copy(js.liftCharts, 0, lift, 0, n0);
			NativeArray<float>.Copy(js.dragCharts, 0, drag, 0, n0);
			float[] cl = new float[StallStagger.ChartN];
			float[] cd = new float[StallStagger.ChartN];
			for (int k = 0; k < need.Count; k++)
			{
				Entry e = need[k];
				if (e.fam == StallStagger.Fam.None)
				{
					// F-35C: a transplanted part outside the staggered families flies its Raptor foil as the game charts it
					for (int ci = 0; ci < StallStagger.ChartN; ci++)
					{
						float rad = (float)(ci - 64) * 0.04908734f;
						cl[ci] = e.af.liftCoef.Evaluate(rad);
						cd[ci] = e.af.dragCoef.Evaluate(rad);
					}
				}
				else
				{
					StallStagger.BuildFor(e.fam, r => e.af.liftCoef.Evaluate(r), r => e.af.dragCoef.Evaluate(r), cl, cd);
				}
				int off = n0 + k * StallStagger.ChartN;
				for (int i = 0; i < StallStagger.ChartN; i++)
				{
					lift[off + i] = cl[i];
					drag[off + i] = cd[i];
				}
				st.ids[e.key] = off / StallStagger.ChartN;
				st.sig[e.key] = new Vector4(cl[SigA], cl[SigB], cl[SigC], cd[SigB]);
			}
			NativeArray<float> oldL = js.liftCharts;
			NativeArray<float> oldD = js.dragCharts;
			js.liftCharts = lift;
			js.dragCharts = drag;
			oldL.Dispose();
			oldD.Dispose();
			st.length = n1;
			if (loggedCharts < 8)
			{
				loggedCharts++;
				string s = string.Join(", ", need.ConvertAll(e => StallStagger.IsBody(e.fam) ? $"{e.fam} lift x{BodyLift.Core(e.fam):F2} (+AoA boost {LiftShape.BodyKey()}) -> chart {st.ids[e.key]}" : (e.fam == StallStagger.Fam.Wing ? $"Wing panels +AoA lift {LiftShape.WingKey()} -> chart {st.ids[e.key]}" : $"{e.fam} stall {e.peak:F0} deg -> chart {st.ids[e.key]}")));
				Plugin.Log.LogInfo($"F-35C staggered stall / body lift: aero charts {n0 / StallStagger.ChartN} -> {n1 / StallStagger.ChartN} ({s}; lift slope mode {need[0].slope:F2}).");
			}
		}
	}
}
