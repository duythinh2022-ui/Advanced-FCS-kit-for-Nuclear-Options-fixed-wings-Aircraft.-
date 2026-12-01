using System;
using System.Collections.Generic;
using UnityEngine;

namespace F35C_LightningII.FCS
{
	// Bench diagnostic (off unless Allocator.AttribOn): for each main solve whose commands jump from the last tick's, re-solve
	// this tick with one input group put back to the last tick's (target, tables, ranges, costs, start pose) and count which
	// substitution takes the jump away.
	internal static class AttribDbg
	{
		static EffectorMirror prevIn, curIn, work;
		static Vector3 prevT;
		static float[] prevOut = new float[0];
		static bool have;
		public static readonly string[] Names = { "target", "tables", "ranges", "costs", "start", "all", "tgtRoll", "tgtPitch", "tgtYaw", "target+tables", "target+ranges", "target+start", "tables+ranges", "target+tables+ranges", "target+now", "target+cmd", "now", "cmd" };
		public static long Jumps, Ticks;
		public static readonly long[] Fixed = new long[18];
		public static readonly double[] Resid = new double[18];
		public static float JumpDeg = 3f; public static string ProfName = null; public static float ProfT0 = 0f, ProfT1 = -1f, BenchT;
		public static readonly Dictionary<string, double> SensPer = new Dictionary<string, double>(); public static bool SensOn; public static long MnN, MnBig; public static double MnRatio; public static long SensN, SensBig, SensHuge; public static double SensSum;
		public static long PathN, PathJump, GapN, Gap2, Gap10, GapNeg, NsN, Ns3, Ns10; public static List<double> NsMed = new List<double>(); public static long[] UnN = new long[2], Un5 = new long[2], Un20 = new long[2]; public static long UnFlip, UnJ; public static double PathMax, DT, TT;

		public static void Before(List<Effector> effs, Allocator a)
		{
			if (curIn == null) { prevIn = new EffectorMirror(); curIn = new EffectorMirror(); work = new EffectorMirror(); }
			curIn.Sync(effs, a);
		}

		static void Copy(Effector d, Effector s, int g)
		{
			switch (g)
			{
				case 1:
					Array.Copy(s.M, d.M, Math.Min(s.M.Length, d.M.Length)); Array.Copy(s.grid, d.grid, Math.Min(s.grid.Length, d.grid.Length));
					d.N = s.N; d.nodeOn = s.nodeOn; d.nodeK = s.nodeK; d.nodeC = s.nodeC; d.nodeD = s.nodeD; d.Mnow = s.Mnow;
					if (s.yTrue != null && d.yTrue != null) Array.Copy(s.yTrue, d.yTrue, Math.Min(s.yTrue.Length, d.yTrue.Length));
					break;
				case 2: d.lo = s.lo; d.hi = s.hi; d.active = s.active; break;
				case 3:
					d.mu = s.mu; d.lam = s.lam; d.symCost = s.symCost; d.antiCost = s.antiCost; d.symTarget = s.symTarget;
					d.anchor = s.anchor; d.band = s.band; d.anchorK = s.anchorK; d.regNorm = s.regNorm; break;
				case 4: d.cmd = s.cmd; d.now = s.now; d.cmdOut = s.cmdOut; d.cmdLag = s.cmdLag; break;
			}
		}

		public static void After(List<Effector> effs, Vector3 target, Allocator a, Action<Allocator, List<Effector>, Vector3> solve)
		{
			int n = effs.Count;
			Ticks++;
			{
				Vector3 ach = Vector3.zero; for (int i = 0; i < n; i++) ach += effs[i].MAt(effs[i].cmd);
				Vector3 er = a.AccelDbg(ach - target), tg = a.AccelDbg(target);
				float fr = er.magnitude / Mathf.Max(1e-4f, tg.magnitude);
				bool jmp = false;
				if (have && prevOut.Length == n) for (int i = 0; i < n; i++) if (effs[i] is SurfaceEffector && Mathf.Abs(effs[i].cmd - prevOut[i]) >= JumpDeg) jmp = true;
				int b = jmp ? 1 : 0; UnN[b]++; if (fr > 0.05f) Un5[b]++; if (fr > 0.2f) Un20[b]++;
				if (jmp && have) { Vector3 ap = Vector3.zero; for (int i = 0; i < n; i++) ap += effs[i].MAt(Mathf.Clamp(prevOut[i], effs[i].lo, effs[i].hi)); Vector3 e0 = a.AccelDbg(ap - target); for (int q = 0; q < 3; q++) if (Mathf.Abs(e0[q]) > 0.05f * tg.magnitude || Mathf.Abs(er[q]) > 0.05f * tg.magnitude) { if (Mathf.Sign(e0[q]) != Mathf.Sign(er[q])) UnFlip++; } UnJ++; }
			}
			if (have && prevOut.Length == n)
			{
				float j = 0f;
				for (int i = 0; i < n; i++) if (effs[i] is SurfaceEffector) j = Mathf.Max(j, Mathf.Abs(effs[i].cmd - prevOut[i]));
				if (j >= JumpDeg)
				{
					Jumps++;
					// null-space share: the jump's net moment change vs the smallest surface change that makes it
					{
						var J = new List<Vector3>(); var dU = new List<float>(); Vector3 dM = Vector3.zero;
						for (int i = 0; i < n; i++)
						{
							Effector e = effs[i]; if (!(e is SurfaceEffector)) continue;
							float c0 = Mathf.Clamp(prevOut[i], e.lo, e.hi), c1 = e.cmd;
							dM += a.AccelDbg(e.MAt(c1) - e.MAt(c0));
							float h = 0.5f, lo2 = Mathf.Max(e.lo, 0.5f * (c0 + c1) - h), hi2 = Mathf.Min(e.hi, 0.5f * (c0 + c1) + h);
							J.Add((a.AccelDbg(e.MAt(hi2)) - a.AccelDbg(e.MAt(lo2))) / Mathf.Max(1e-3f, hi2 - lo2)); dU.Add(c1 - c0);
						}
						double[,] G = new double[3, 3];
						foreach (var g in J) for (int r1 = 0; r1 < 3; r1++) for (int r2 = 0; r2 < 3; r2++) G[r1, r2] += g[r1] * g[r2];
						for (int r1 = 0; r1 < 3; r1++) G[r1, r1] += 1e-9;
						double det = G[0,0]*(G[1,1]*G[2,2]-G[1,2]*G[2,1]) - G[0,1]*(G[1,0]*G[2,2]-G[1,2]*G[2,0]) + G[0,2]*(G[1,0]*G[2,1]-G[1,1]*G[2,0]);
						if (Math.Abs(det) > 1e-15)
						{
							double[,] Inv = new double[3, 3];
							for (int r1 = 0; r1 < 3; r1++) for (int r2 = 0; r2 < 3; r2++) { int a1 = (r2 + 1) % 3, a2 = (r2 + 2) % 3, b1 = (r1 + 1) % 3, b2 = (r1 + 2) % 3; Inv[r1, r2] = (G[a1, b1] * G[a2, b2] - G[a1, b2] * G[a2, b1]) / det; }
							double[] lv = new double[3]; for (int r1 = 0; r1 < 3; r1++) lv[r1] = Inv[r1, 0] * dM.x + Inv[r1, 1] * dM.y + Inv[r1, 2] * dM.z;
							double mn = 0, ac = 0; for (int k = 0; k < J.Count; k++) { double u = J[k].x * lv[0] + J[k].y * lv[1] + J[k].z * lv[2]; mn += u * u; ac += dU[k] * dU[k]; }
							double ratio = Math.Sqrt(ac / Math.Max(1e-9, mn)); NsN++; if (ratio > 3) Ns3++; if (ratio > 10) Ns10++; NsMed.Add(ratio);
						}
					}
					for (int g = 0; g < 18; g++)
					{
						work.Sync(curIn.effs, a);
						for (int i = 0; i < n; i++)
						{
							if (g == 5) { for (int q = 1; q <= 4; q++) Copy(work.effs[i], prevIn.effs[i], q); }
							else if (g > 0 && g < 5) Copy(work.effs[i], prevIn.effs[i], g);
							if (g == 9 || g == 12 || g == 13) Copy(work.effs[i], prevIn.effs[i], 1);
							if (g == 10 || g == 12 || g == 13) Copy(work.effs[i], prevIn.effs[i], 2);
							if (g == 11) Copy(work.effs[i], prevIn.effs[i], 4);
							if (g == 14 || g == 16) { work.effs[i].now = prevIn.effs[i].now; work.effs[i].cmdOut = prevIn.effs[i].cmdOut; work.effs[i].cmdLag = prevIn.effs[i].cmdLag; }
							if (g == 15 || g == 17) work.effs[i].cmd = prevIn.effs[i].cmd;
						}
						Vector3 t = (g == 0 || g == 5 || g == 9 || g == 10 || g == 11 || g == 13 || g == 14 || g == 15) ? prevT : target;
						if (g == 6) t.x = prevT.x; if (g == 7) t.y = prevT.y; if (g == 8) t.z = prevT.z;
						solve(work.alloc, work.effs, t);
						float r = 0f;
						for (int i = 0; i < n; i++) if (effs[i] is SurfaceEffector) r = Mathf.Max(r, Mathf.Abs(work.effs[i].cmd - prevOut[i]));
						Resid[g] += r / j;
						if (r < 0.3f * j) Fixed[g]++;
					}
					// cost gap: last tick's answer scored under this tick's problem, against this tick's answer
					{
						float jNew = a.lastCost;
						work.Sync(curIn.effs, a);
						for (int i = 0; i < n; i++) { Effector w = work.effs[i]; float c = Mathf.Clamp(prevOut[i], w.lo, w.hi); w.lo = w.hi = c; }
						solve(work.alloc, work.effs, target);
						float jOld = work.alloc.lastCost;
						float gap = (jOld - jNew) / Mathf.Max(1e-9f, Mathf.Abs(jNew));
						GapN++; if (gap < 0.02f) Gap2++; if (gap < 0.10f) Gap10++; if (gap < 0f) GapNeg++;
					}
					// target path: this tick's inputs, target walked from last tick's to this one's in 8 steps; the largest single
					// step's share of the whole change (1/8 = smooth, ~1 = a jump at one point of the path)
					float[] last = new float[n]; float tot = 0f, mx = 0f;
					for (int k = 0; k <= 8; k++)
					{
						work.Sync(curIn.effs, a);
						solve(work.alloc, work.effs, Vector3.Lerp(prevT, target, k / 8f));
						if (k > 0)
						{
							float st = 0f;
							for (int i = 0; i < n; i++) if (effs[i] is SurfaceEffector) st = Mathf.Max(st, Mathf.Abs(work.effs[i].cmd - last[i]));
							mx = Mathf.Max(mx, st); tot += st;
						}
						for (int i = 0; i < n; i++) last[i] = work.effs[i].cmd;
					}
					if (tot > 1f) { PathN++; PathMax += mx / tot; if (mx / tot > 0.5f) PathJump++; }
					Vector3 dT = a.AccelDbg(target - prevT), T0 = a.AccelDbg(target);
					DT += dT.magnitude; TT += T0.magnitude;
				}
			}
			// sensitivity: this tick's inputs, target nudged by 1 % of its size along each axis; the largest surface move
			if (SensOn && (Ticks % 4) == 0)
			{
				float tm = target.magnitude;
				if (tm > 1e-3f)
				{
					for (int ax = 0; ax < 3; ax++)
					{
						work.Sync(curIn.effs, a);
						Vector3 t1 = target; t1[ax] += 0.01f * tm;
						solve(work.alloc, work.effs, t1);
						// minimum-norm change through the local slopes (accel units), and the actual change's norm
						{
							var J = new List<Vector3>(); var dU = new List<float>();
							for (int i = 0; i < n; i++)
							{
								Effector e = effs[i]; if (!(e is SurfaceEffector)) continue;
								float c = e.cmd, h = 0.5f;
								Vector3 g = (a.AccelDbg(e.MAt(Mathf.Min(e.hi, c + h))) - a.AccelDbg(e.MAt(Mathf.Max(e.lo, c - h)))) / Mathf.Max(1e-3f, Mathf.Min(e.hi, c + h) - Mathf.Max(e.lo, c - h));
								J.Add(g); dU.Add(work.effs[i].cmd - c);
							}
							// G = J J^T (3x3), min-norm du = J^T G^-1 dA
							double[,] G = new double[3, 3];
							foreach (var g in J) for (int r1 = 0; r1 < 3; r1++) for (int r2 = 0; r2 < 3; r2++) G[r1, r2] += g[r1] * g[r2];
							Vector3 dA = a.AccelDbg(t1 - target);
							double det = G[0,0]*(G[1,1]*G[2,2]-G[1,2]*G[2,1]) - G[0,1]*(G[1,0]*G[2,2]-G[1,2]*G[2,0]) + G[0,2]*(G[1,0]*G[2,1]-G[1,1]*G[2,0]);
							if (Math.Abs(det) > 1e-12)
							{
								double[,] Inv = new double[3, 3];
								for (int r1 = 0; r1 < 3; r1++) for (int r2 = 0; r2 < 3; r2++)
								{
									int a1 = (r2 + 1) % 3, a2 = (r2 + 2) % 3, b1 = (r1 + 1) % 3, b2 = (r1 + 2) % 3;
									Inv[r1, r2] = (G[a1, b1] * G[a2, b2] - G[a1, b2] * G[a2, b1]) / det;
								}
								double[] lamv = new double[3];
								for (int r1 = 0; r1 < 3; r1++) lamv[r1] = Inv[r1, 0] * dA.x + Inv[r1, 1] * dA.y + Inv[r1, 2] * dA.z;
								double mn = 0, ac = 0;
								for (int k = 0; k < J.Count; k++) { double u = J[k].x * lamv[0] + J[k].y * lamv[1] + J[k].z * lamv[2]; mn += u * u; ac += dU[k] * dU[k]; }
								if (mn > 1e-8) { MnN++; MnRatio += Math.Sqrt(ac / mn); if (ac > 9 * mn) MnBig++; }
							}
						}
						float r = 0f;
						for (int i = 0; i < n; i++) if (effs[i] is SurfaceEffector) { float dd = Mathf.Abs(work.effs[i].cmd - effs[i].cmd); r = Mathf.Max(r, dd); if (!SensPer.ContainsKey(effs[i].name)) SensPer[effs[i].name] = 0; SensPer[effs[i].name] += dd; }
						SensN++; SensSum += r; if (r > 1f) SensBig++; if (r > 3f) SensHuge++;
					}
				}
			}
			if (ProfName != null && BenchT >= ProfT0 && BenchT <= ProfT1)
			{
				int pi = effs.FindIndex(e => e.name == ProfName);
				if (pi >= 0)
				{
					Effector pe = effs[pi];
					var sb = new System.Text.StringBuilder();
					sb.Append("PROF t=" + BenchT.ToString("F3") + " cmd=" + pe.cmd.ToString("F1") + " now=" + pe.now.ToString("F1") + " J=" + a.lastCost.ToString("E3") + " :");
					for (int k = 0; k < pe.N; k++)
					{
						float g = pe.grid[k]; if (g < pe.lo - 1e-4f || g > pe.hi + 1e-4f) continue;
						work.Sync(curIn.effs, a);
						for (int i = 0; i < n; i++) { Effector w = work.effs[i]; float c = (i == pi) ? g : Mathf.Clamp(effs[i].cmd, w.lo, w.hi); w.lo = w.hi = c; }
						solve(work.alloc, work.effs, target);
						sb.Append(" " + g.ToString("F0") + ":" + (work.alloc.lastCost / Mathf.Max(1e-12f, a.lastCost)).ToString("F3"));
					}
					Console.Error.WriteLine(sb.ToString());
					var sm = new System.Text.StringBuilder("PROFM t=" + BenchT.ToString("F3") + " aoaLocal@0=" + ((pe is SurfaceEffector se0) ? se0.LocalAoAAt(0f).ToString("F1") : "?") + " stall=" + ((pe is SurfaceEffector se1) ? se1.stallAoA.ToString("F1") : "?") + " (roll,pitch,yaw deg/s2):");
					for (int k = 0; k < pe.N; k += 2) { Vector3 ac = a.AccelDbg(pe.M[k]) * Mathf.Rad2Deg; sm.Append(" " + pe.grid[k].ToString("F0") + ":(" + ac.x.ToString("F0") + "," + ac.y.ToString("F0") + "," + ac.z.ToString("F0") + ")"); }
					sm.Append("  target-others=" + V(a.AccelDbg(target) * Mathf.Rad2Deg));
					Console.Error.WriteLine(sm.ToString());
				}
			}
			// roll: this tick's inputs become the previous ones
			EffectorMirror tmp = prevIn; prevIn = curIn; curIn = tmp;
			prevT = target;
			if (prevOut.Length != n) prevOut = new float[n];
			for (int i = 0; i < n; i++) prevOut[i] = effs[i].cmd;
			have = true;
		}

		static string V(Vector3 v) => "(" + v.x.ToString("F0") + "," + v.y.ToString("F0") + "," + v.z.ToString("F0") + ")";

		public static string Report()
		{
			string s = "ATTRIB ticks=" + Ticks + " jumps(>=" + JumpDeg + "deg)=" + Jumps;
			for (int g = 0; g < 18; g++) s += " | " + Names[g] + " fixes " + (Jumps > 0 ? (100.0 * Fixed[g] / Jumps).ToString("F0") : "-") + "% resid " + (Jumps > 0 ? (Resid[g] / Jumps).ToString("F2") : "-");
			if (SensN > 0) s += "\nSENS 1% target nudge: mean largest surface move " + (SensSum / SensN).ToString("F2") + " deg, >1 deg " + (100.0 * SensBig / SensN).ToString("F0") + "%, >3 deg " + (100.0 * SensHuge / SensN).ToString("F0") + "%"; foreach (var kv in SensPer) s += "\n  " + kv.Key + " mean move " + (kv.Value / SensN).ToString("F2");
			s += "\nUNMET share of demand >5%: jump ticks " + (100.0 * Un5[1] / Math.Max(1, UnN[1])).ToString("F0") + "% vs other ticks " + (100.0 * Un5[0] / Math.Max(1, UnN[0])).ToString("F0") + "% ; >20%: " + (100.0 * Un20[1] / Math.Max(1, UnN[1])).ToString("F0") + "% vs " + (100.0 * Un20[0] / Math.Max(1, UnN[0])).ToString("F0") + "% ; shortfall changes sign on an axis in " + (100.0 * UnFlip / Math.Max(1, UnJ)).ToString("F0") + " per 100 jumps";
			if (NsN > 0) { NsMed.Sort(); s += "\nNULL jumps: actual/min-norm change for the same net moment: median " + NsMed[NsMed.Count / 2].ToString("F1") + ", >3x " + (100.0 * Ns3 / NsN).ToString("F0") + "%, >10x " + (100.0 * Ns10 / NsN).ToString("F0") + "%"; }
			if (GapN > 0) s += "\nGAP jumps where last tick's answer costs <2% more: " + (100.0 * Gap2 / GapN).ToString("F0") + "%, <10%: " + (100.0 * Gap10 / GapN).ToString("F0") + "%, costs LESS: " + (100.0 * GapNeg / GapN).ToString("F0") + "%";
			if (MnN > 0) s += "\nMINNORM actual/min-norm change ratio mean " + (MnRatio / MnN).ToString("F1") + ", >3x on " + (100.0 * MnBig / MnN).ToString("F0") + "%";
			if (PathN > 0) s += "\nPATH n=" + PathN + " largest-step share " + (PathMax / PathN).ToString("F2") + " single-point jumps " + (100.0 * PathJump / PathN).ToString("F0") + "% ; mean |dTarget| " + (DT / Jumps).ToString("F1") + " deg/s2 vs |target| " + (TT / Jumps).ToString("F1");
			return s;
		}
	}
}
