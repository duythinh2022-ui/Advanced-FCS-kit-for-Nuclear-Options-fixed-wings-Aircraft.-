using System;
using System.Collections.Generic;
using UnityEngine;

namespace F35C_LightningII.FCS
{
	// 2.0.0: staggered stall of the horizontal control surfaces.
	// Aryx gives every horizontal surface the same airfoil (F22E_Wing, lift peak at +/-35 deg local AoA). Each
	// family (stabilators, inner flaperons Flap_*, outer flaperons Aileron_*) gets its own copy of that curve with the
	// peak moved to its own stall AoA. Shape-preserving remap, symmetric on the negative side:
	//   |x| <= P:       CL'(x) = A * CL(x * P0 / P)                  (A = (P/P0)^LiftSlope)
	//   P < |x| <= 90:  CL'(x) = A(x) * CL(P0 + (|x|-P)(90-P0)/(90-P)) (A fades back to 1 at 90)
	//   |x| > 90:       unchanged (reversed flow)
	// LiftSlope 1 keeps the small-angle lift slope (the peak CL scales with the stall AoA, like a real wing whose
	// stall moves); 0 keeps the peak CL (the slope scales instead). Drag follows the same angle map (drag rise moves
	// with the stall), without the amplitude factor.
	// Shared by the plugin and the bench: the game's aero job reads the remapped charts (StallStaggerJobs), the FCS's
	// effector and body models read the same 128-point tables through TableFor.
	internal static class StallStagger
	{
		public enum Fam
		{
			None = -1,
			Stab = 0,
			Inner = 1,
			Outer = 2,
			BodyFore = 3,
			BodyAft = 4,
			// 2.4.6: main wing panels (positive-AoA lift shaping) and the fuselage sections outside the fore / aft balance
			Wing = 5,
			BodyMid = 6
		}

		public const int ChartN = 128;

		public const float ChartStep = 0.04908734f;

		// family of a part whose chart is replaced: a staggered control surface (with StallStagger) or a 2.0.8 body
		// section (with BodyLiftShaping), else None
		public static Fam FamilyOf(string name)
		{
			Fam f = SurfaceFamilyOf(name);
			if (f != Fam.None)
			{
				return Plugin.StallStagger ? f : Fam.None;
			}
			Fam b = BodyLift.FamilyOf(name);
			if (b != Fam.None)
			{
				// 2.4.6: a fuselage section gets its own chart for the fore / aft balance (BodyLiftShaping) and / or the
				// positive-AoA lift boost (LiftShape.BodyOn); the mid sections only for the boost
				bool on = LiftShape.BodyOn || (Plugin.BodyLiftShaping && b != Fam.BodyMid);
				return on ? b : Fam.None;
			}
			if (LiftShape.WingOn && LiftShape.IsWingPanel(name))
			{
				return Fam.Wing;
			}
			return Fam.None;
		}

		public static Fam SurfaceFamilyOf(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return Fam.None;
			}
			if (name.Contains("Elevator"))
			{
				return Fam.Stab;
			}
			if (name.Contains("Aileron"))
			{
				return Fam.Outer;
			}
			if (name.Contains("Flap") && !name.Contains("Servo") && !name.Contains("Drive"))
			{
				return Fam.Inner;
			}
			return Fam.None;
		}

		public static bool Enabled => Plugin.StallStagger || Plugin.BodyLiftShaping || LiftShape.WingOn || LiftShape.BodyOn;

		public static bool IsBody(Fam f)
		{
			return f == Fam.BodyFore || f == Fam.BodyAft || f == Fam.BodyMid;
		}

		public static float PeakFor(Fam f)
		{
			switch (f)
			{
			case Fam.Stab:
				return Plugin.StabStallAoA;
			case Fam.Inner:
				return Plugin.InnerFlaperonStallAoA;
			case Fam.Outer:
				return Plugin.OuterFlaperonStallAoA;
			default:
				return 0f;
			}
		}

		// 2.2.13: the stabilators may use their own slope mode (StabilatorLiftSlope; < 0 = the global StallStaggerLiftSlope)
		public static float SlopeFor(Fam f)
		{
			if (f == Fam.Stab && Plugin.StabLiftSlope >= 0f)
			{
				return Plugin.StabLiftSlope;
			}
			return Plugin.StallStaggerLiftSlope;
		}

		// cache key: one remapped chart per (source airfoil, peak, slope mode)
		public static string Key(object af, Fam f)
		{
			if (IsBody(f))
			{
				return (af == null ? 0 : af.GetHashCode()) + "|" + (int)f + "|" + BodyLift.KeyPart(f);
			}
			if (f == Fam.Wing)
			{
				return (af == null ? 0 : af.GetHashCode()) + "|" + (int)f + "|" + LiftShape.WingKey();
			}
			return (af == null ? 0 : af.GetHashCode()) + "|" + (int)f + "|" + PeakFor(f).ToString("F2") + "|" + SlopeFor(f).ToString("F3") + "|" + ((f == Fam.Stab) ? Plugin.StabCLScale : 1f).ToString("F3") + ((f == Fam.Stab && Plugin.StabPlateCurve) ? ("|plate" + Plugin.StabPlateDip.ToString("F3") + "/" + Plugin.StabPlateDipWidth.ToString("F2") + "/" + Plugin.StabPlateCN90.ToString("F3")) : "");
		}

		// peak AoA (deg, magnitude) of a lift curve on one side (sign +1 / -1), searched 2..89 deg
		public static float FindPeakDeg(Func<float, float> clOfRad, int sign)
		{
			float best = 0f, bestA = 35f;
			for (float a = 2f; a <= 89f; a += 0.25f)
			{
				float c = sign * clOfRad(sign * a * Mathf.Deg2Rad);
				if (c > best)
				{
					best = c;
					bestA = a;
				}
			}
			return bestA;
		}

		// angle map for one side: x = |AoA| (deg), returns the source |AoA| (deg) and the lift amplitude
		public static void Map(float x, float P, float P0, float slope, out float m, out float amp)
		{
			P = Mathf.Clamp(P, 5f, 80f);
			float aP = Mathf.Pow(P / P0, Mathf.Clamp01(slope));
			if (x <= P)
			{
				m = x * P0 / P;
				amp = aP;
			}
			else if (x <= 90f)
			{
				float t = (x - P) / (90f - P);
				m = P0 + t * (90f - P0);
				amp = aP + (1f - aP) * t;
			}
			else
			{
				m = x;
				amp = 1f;
			}
		}

		// fills 128-point lift and drag charts (the game's sampling: index i <-> (i - 64) * ChartStep rad)
		public static void BuildCharts(Func<float, float> clOfRad, Func<float, float> cdOfRad, float P, float slope, float[] cl, float[] cd, float clScale = 1f)
		{
			float p0Pos = FindPeakDeg(clOfRad, 1);
			float p0Neg = FindPeakDeg(clOfRad, -1);
			for (int i = 0; i < ChartN; i++)
			{
				float a = (i - 64) * ChartStep;
				float xd = Mathf.Abs(a) * Mathf.Rad2Deg;
				int s = (a < 0f) ? -1 : 1;
				Map(xd, P, (s > 0) ? p0Pos : p0Neg, slope, out float m, out float amp);
				float src = s * m * Mathf.Deg2Rad;
				if (xd > 90f)
				{
					src = a;
				}
				cl[i] = clScale * amp * clOfRad(src);
				cd[i] = cdOfRad(src);
			}
		}

		// 4.6.0: a thin, sharp-edged plate (the stabilators with StabilatorPlateCurve). Work in the force normal to the surface,
		// CN, which is what a plate makes once its flow has separated at the sharp leading edge:
		//   |x| <= P:            the source curve remapped to peak P with its small-angle slope kept (LiftSlope 1), CN from it
		//   P < |x| <= P + W:    CN eases from the peak value down to dip x peak (smoothstep: zero slope at both ends)
		//   P + W < |x| <= 90:   CN eases from there up to CN90 (smoothstep), the slow rise of a plate's normal force
		//   90 < |x| <= 110:     blended back into the source curve's reversed-flow branch (unchanged beyond 110)
		// with CL = CN cos x and CD = CD0 + CN sin x (CD0: the source's drag at the remapped angle minus its CN sin part, held
		// at its peak value past P). Symmetric on the negative side.
		public static void BuildPlate(Func<float, float> clOfRad, Func<float, float> cdOfRad, float P, float clScale, float dip, float W, float cn90, float[] cl, float[] cd)
		{
			float p0Pos = FindPeakDeg(clOfRad, 1);
			float p0Neg = FindPeakDeg(clOfRad, -1);
			P = Mathf.Clamp(P, 5f, 80f);
			W = Mathf.Clamp(W, 1f, 89f - P);
			for (int i = 0; i < ChartN; i++)
			{
				float a = (i - 64) * ChartStep;
				float xd = Mathf.Abs(a) * Mathf.Rad2Deg;
				int s = (a < 0f) ? -1 : 1;
				float P0 = (s > 0) ? p0Pos : p0Neg;
				float aP = clScale * P / P0;
				// the remapped source at x (pre-peak) and at the peak itself
				float clx = 0f, cdx = 0f;
				{
					float xr = Mathf.Min(xd, P);
					float srcR = s * xr * P0 / P * Mathf.Deg2Rad;
					clx = aP * clOfRad(srcR);
					cdx = cdOfRad(srcR);
				}
				float xrRad = Mathf.Min(xd, P) * Mathf.Deg2Rad;
				float cnPre = s * clx * Mathf.Cos(xrRad) + cdx * Mathf.Sin(xrRad);
				float cd0 = Mathf.Max(0f, cdx - cnPre * Mathf.Sin(xrRad));
				if (xd <= P)
				{
					cl[i] = clx;
					cd[i] = cdx;
					continue;
				}
				float cnP = cnPre; // value at the peak (xr = P)
				float cn;
				if (xd <= P + W)
				{
					float t = (xd - P) / W;
					cn = cnP * (1f - (1f - dip) * t * t * (3f - 2f * t));
				}
				else
				{
					float t = Mathf.Clamp01((xd - P - W) / Mathf.Max(1f, 90f - P - W));
					float lo = cnP * dip;
					cn = lo + (cn90 - lo) * t * t * (3f - 2f * t);
				}
				float xr2 = Mathf.Min(xd, 90f) * Mathf.Deg2Rad;
				float clP = s * cn * Mathf.Cos(xr2);
				float cdP = cd0 + cn * Mathf.Sin(xr2);
				if (xd <= 90f)
				{
					cl[i] = clP;
					cd[i] = cdP;
					continue;
				}
				// reversed flow: blend from the plate at 90 into the source branch by 110
				float b = Mathf.Clamp01((xd - 90f) / 20f);
				b = b * b * (3f - 2f * b);
				float clS = clOfRad(a), cdS = cdOfRad(a);
				float cn90v = cn, clAt90 = 0f, cdAt90 = cd0 + cn;
				cl[i] = Mathf.Lerp(clAt90, clS, b);
				cd[i] = Mathf.Lerp(cdAt90, cdS, b);
			}
		}

		// the chart for a family: the stall remap for a control surface, the lift multiplier for a body section
		public static void BuildFor(Fam f, Func<float, float> clOfRad, Func<float, float> cdOfRad, float[] cl, float[] cd)
		{
			if (IsBody(f))
			{
				BodyLift.BuildCharts(f, clOfRad, cdOfRad, cl, cd);
				return;
			}
			if (f == Fam.Wing)
			{
				LiftShape.BuildWing(clOfRad, cdOfRad, cl, cd);
				return;
			}
			if (f == Fam.Stab && Plugin.StabPlateCurve)
			{
				BuildPlate(clOfRad, cdOfRad, PeakFor(f), Plugin.StabCLScale, Plugin.StabPlateDip, Plugin.StabPlateDipWidth, Plugin.StabPlateCN90, cl, cd);
				return;
			}
			BuildCharts(clOfRad, cdOfRad, PeakFor(f), SlopeFor(f), cl, cd, (f == Fam.Stab) ? Plugin.StabCLScale : 1f);
		}

		// F-35C 0.1.3 (Tom 1 Dec 01:39: the stabs to stall at 15 deg body AoA averaged over the whole stab, with 0.1.2's performance and
		// the same or less trim cost): the outboard zone of the two-zone stab gets its own curve. It is the stab's own curve below
		// StabOutPeak (local AoA, deg) and on the whole negative side, so the small-angle lift slope (trim, stability) and every
		// negative-AoA number are unchanged. Past StabOutPeak the zone behaves as the thin sharp-edged tip it is: the force normal to
		// it falls to StabOutDip of its peak value over StabOutDipW deg (the leading-edge separation), then recovers onto the stab's
		// own curve by StabOutRejoin deg local (above that unchanged again: the high-AoA trim and nose-down authority are kept).
		// Drag: the stab's own zero-lift part at each angle plus the new normal force's share. StabOutPeak 0 = off (0.1.2).
		public static bool OutOn => FcsController.StabOutPeak > 0f;

		private static string OutKey()
		{
			return FcsController.StabOutPeak.ToString("F2") + "|" + FcsController.StabOutDip.ToString("F3") + "|" + FcsController.StabOutDipW.ToString("F2") + "|" + FcsController.StabOutRejoin.ToString("F2") + "|" + OutAmp().ToString("F4");
		}

		// the zone's lift per degree of body AoA below its stall is kept at what the 0.24 upwash gave (TwoZoneStabOutSlopeRef): more upwash
		// moves where the tip stalls without steepening its small-angle lift (trim and stability at low AoA unchanged). 1 = no scaling.
		public static float OutAmp()
		{
			float r = FcsController.StabOutSlopeRef;
			return (r > 0f) ? Mathf.Clamp((1f + r) / (1f + FcsController.StabOutUpwash), 0.5f, 1.5f) : 1f;
		}

		public static void BuildStabOut(float[] cl, float[] cd, float[] clo, float[] cdo)
		{
			float P = FcsController.StabOutPeak, dip = Mathf.Clamp01(FcsController.StabOutDip);
			float W = Mathf.Max(1f, FcsController.StabOutDipW);
			float R = Mathf.Max(P + W + 1f, FcsController.StabOutRejoin);
			// the stabs' lift axis is mounted so that a positive body AoA is a NEGATIVE local AoA on their chart (bench part dump:
			// 20 deg body AoA -> -8 deg local inboard): the early stall goes on that side
			const float sd = -1f;
			float CnAt(float xd)
			{
				float idx = Mathf.Clamp(sd * xd * Mathf.Deg2Rad / ChartStep + 64f, 0f, ChartN - 1);
				int i0 = (int)idx;
				int i1 = Math.Min(ChartN - 1, i0 + 1);
				float f = idx - i0;
				float c = Mathf.Lerp(cl[i0], cl[i1], f), d = Mathf.Lerp(cd[i0], cd[i1], f);
				float r = xd * Mathf.Deg2Rad;
				return sd * c * Mathf.Cos(r) + d * Mathf.Sin(r);
			}
			float k = OutAmp();
			float Amp(float xd)
			{
				if (xd <= P + W) return k;
				return Mathf.Lerp(k, 1f, Mathf.Clamp01((xd - P - W) / Mathf.Max(1f, R - P - W)));
			}
			float cnP = k * CnAt(P);
			for (int i = 0; i < ChartN; i++)
			{
				clo[i] = cl[i];
				cdo[i] = cd[i];
				float xd = sd * (i - 64) * ChartStep * Mathf.Rad2Deg;
				if (P <= 0f || xd <= 0f || xd >= R)
				{
					continue;
				}
				if (xd <= P)
				{
					clo[i] = k * cl[i];
					cdo[i] = cd[i];
					continue;
				}
				float r = xd * Mathf.Deg2Rad;
				float cnB = sd * cl[i] * Mathf.Cos(r) + cd[i] * Mathf.Sin(r);
				float cd0 = cd[i] - cnB * Mathf.Sin(r);
				float cn;
				if (xd <= P + W)
				{
					float t = (xd - P) / W;
					cn = cnP * (1f - (1f - dip) * t * t * (3f - 2f * t));
				}
				else
				{
					float t = (xd - P - W) / (R - P - W);
					cn = Mathf.Lerp(cnP * dip, Amp(xd) * cnB, t * t * (3f - 2f * t));
				}
				clo[i] = sd * cn * Mathf.Cos(r);
				cdo[i] = cd0 + cn * Mathf.Sin(r);
			}
		}

		private static readonly Dictionary<object, KeyValuePair<string, object>> outCache = new Dictionary<object, KeyValuePair<string, object>>();

		// the outboard zone's table for a stab table (the same table when StabOutPeak is off)
		private static readonly object outLock = new object();

		// the outboard zone's table for a stab table (the same table when StabOutPeak is off). Thread-safe: the FCS evaluates its
		// surfaces from worker threads as well as the main thread.
		public static AirfoilTable OutTable(AirfoilTable t)
		{
			if (t == null || !OutOn || t.Generic)
			{
				return t;
			}
			string k = OutKey();
			lock (outLock)
			{
				if (outCache.TryGetValue(t, out var e) && e.Key == k)
				{
					return (AirfoilTable)e.Value;
				}
				float[] clo = new float[ChartN], cdo = new float[ChartN];
				BuildStabOut(t.ClTable, t.CdTable, clo, cdo);
				var r = new AirfoilTable(clo, cdo);
				outCache[t] = new KeyValuePair<string, object>(k, r);
				return r;
			}
		}

		// the same for raw 128-point charts (bench plant / sweep)
		public static void OutCharts(float[] cl, float[] cd, out float[] clo, out float[] cdo)
		{
			if (!OutOn)
			{
				clo = cl;
				cdo = cd;
				return;
			}
			string k = OutKey();
			lock (outLock)
			{
				if (outCache.TryGetValue(cl, out var e) && e.Key == k)
				{
					var pr = (float[][])e.Value;
					clo = pr[0];
					cdo = pr[1];
					return;
				}
				clo = new float[ChartN];
				cdo = new float[ChartN];
				BuildStabOut(cl, cd, clo, cdo);
				outCache[cl] = new KeyValuePair<string, object>(k, new float[][] { clo, cdo });
			}
		}

		private static readonly Dictionary<string, AirfoilTable> tables = new Dictionary<string, AirfoilTable>();

		// the FCS's table for an AeroPart: the remapped one for a staggered control surface, else the airfoil's own.
		// 2.4.6: liftShaped = false gives a wing panel's unshaped table (the camber coupling's host foil, so the
		// flaperons' control power does not change with the wing's lift shaping)
		public static AirfoilTable TableFor(AeroPart part, Airfoil af, bool liftShaped = true)
		{
			Fam f = (part != null && Enabled && af != null && af.liftCoef != null && af.dragCoef != null) ? FamilyOf(Names.Canon(part.gameObject.name)) : Fam.None;
			if (f == Fam.Wing && !liftShaped)
			{
				f = Fam.None;
			}
			if (f == Fam.None)
			{
				return new AirfoilTable(af);
			}
			string k = Key(af, f);
			if (!tables.TryGetValue(k, out AirfoilTable t))
			{
				float[] cl = new float[ChartN];
				float[] cd = new float[ChartN];
				BuildFor(f, r => af.liftCoef.Evaluate(r), r => af.dragCoef.Evaluate(r), cl, cd);
				t = new AirfoilTable(cl, cd);
				tables[k] = t;
			}
			return t;
		}
	}
}
