using System;
using System.Globalization;
using UnityEngine;

namespace F35C_LightningII.FCS
{
	// 2.0.8: fore/aft body-lift balance. Every fuselage section uses Aryx's LERX airfoil, and most of that lifting area
	// sits ahead of the CG (LERX, intakes, cockpit, centre body: ~26 m^2 about 4 m ahead) against ~10.5 m^2 about 3.2 m
	// behind it (engine bays, tail booms, tail). With the stab downwash (Downwash.cs) unloading the tail, that
	// leaves the jet nose-up at every AoA with the stabs neutral. Each family gets its own copy of the airfoil with the
	// lift (not the drag) multiplied: the fore sections lose some lift and the aft sections gain more, which moves the
	// centre of lift aft and makes up the lift the stabs lose to the downwash.
	// Bench fit (2.0.8, stabs and nozzles neutral, flaperons 0, downwash 0.6, stab peak 25): the multipliers are nearly
	// constant from -10 to 42 deg AoA, so one value per family is used up to FadeStart (45) and faded back to Aryx's curve
	// by FadeEnd (60), where the stab downwash is gone too: above 60 deg the airframe is 2.0.7's (bench: fading at 60-85
	// instead cost a fifth of the post-stall yaw rate at 65 deg). 0.86 / 1.40 zeroes the pitching moment from -10 to 40
	// deg; the default 0.90 / 1.80 keeps a small stable margin and restores 2.0.7's lift per AoA.
	internal static class BodyLift
	{
		public const float FadeStart = 45f;

		public const float FadeEnd = 60f;

		public static StallStagger.Fam FamilyOf(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return StallStagger.Fam.None;
			}
			string n = name.Replace("(Clone)", "").Trim().Replace("Aryx_KingRaptor", "");
			switch (n)
			{
			case "":
			case "_Intake_L":
			case "_Intake_R":
			case "_Fore":
			case "_Cockpit":
			case "_LERX_L":
			case "_LERX_R":
				return StallStagger.Fam.BodyFore;
			case "_Engine_L":
			case "_Engine_R":
			case "_Tailboom_L":
			case "_Tailboom_R":
			case "_Tail":
				return StallStagger.Fam.BodyAft;
			// 2.4.6: the two fuselage sections outside the fore / aft balance (lift shaping only)
			case "_Rear":
			case "_Back":
				return StallStagger.Fam.BodyMid;
			default:
				return StallStagger.Fam.None;
			}
		}

		public static float Core(StallStagger.Fam f)
		{
			// 2.4.6: the families can now be active for the positive-AoA lift boost alone; the balance applies only when on
			if (!Plugin.BodyLiftShaping)
			{
				return 1f;
			}
			return f == StallStagger.Fam.BodyFore ? Plugin.BodyLiftFore : (f == StallStagger.Fam.BodyAft ? Plugin.BodyLiftAft : 1f);
		}

		public static float Mult(StallStagger.Fam f, float alphaDeg)
		{
			float m = Core(f);
			float x = Mathf.Abs(alphaDeg);
			if (x <= FadeStart)
			{
				return m;
			}
			if (x >= FadeEnd)
			{
				return 1f;
			}
			float t = (x - FadeStart) / (FadeEnd - FadeStart);
			return Mathf.Lerp(m, 1f, t * t * (3f - 2f * t));
		}

		// 3.2.0 (airframe X2): AoA-scheduled fore / aft lift multipliers on top of Core and the 2.4.6 boost, positive body AoA
		// only. "a:m,a:m,..." (Plugin.ForeLiftSchedule / AftLiftSchedule, empty = off), linear between knots, held past the last
		// knot, faded back to 1 from FadeStart to FadeEnd like the balance. Fitted so the two families move together: the lift
		// at each AoA is unchanged and the stabs-neutral, TVC-0 pitching moment is zero from 4 to 48 deg (more forward lift as
		// AoA grows: the LERX vortex's job, in a controlled way). A malformed string counts as off.
		private static float Interp(string tab, float x)
		{
			float pa = 0f, pm = 1f;
			bool first = true;
			foreach (string p in tab.Split(','))
			{
				string[] kv = p.Split(':');
				if (kv.Length != 2 || !float.TryParse(kv[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float a) || !float.TryParse(kv[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float m))
				{
					return 1f;
				}
				if (first)
				{
					if (x <= a)
					{
						return m;
					}
					first = false;
				}
				else if (x <= a)
				{
					return pm + (m - pm) * (x - pa) / Mathf.Max(0.001f, a - pa);
				}
				pa = a;
				pm = m;
			}
			return pm;
		}

		// 4.8.1 (Tom 25 Nov 21:58, two-zone pitch authority): the two-zone airframe's lift schedules as a blend of the X2e schedule
		// (w = 0) and the 25 Nov two-zone refit (w = 1), knot by knot at the union of both knot sets. Cached on its inputs.
		private static string blendA, blendB, blendOut;
		private static float blendW = float.NaN;

		internal static string BlendSchedule(string baseTab, string refitTab, float w)
		{
			if (w <= 0f)
			{
				return baseTab;
			}
			if (w >= 1f)
			{
				return refitTab;
			}
			if (blendOut != null && blendW == w && blendA == baseTab && blendB == refitTab)
			{
				return blendOut;
			}
			var knots = new System.Collections.Generic.SortedSet<float>();
			foreach (string tab in new[] { baseTab ?? "", refitTab ?? "" })
			{
				foreach (string p in tab.Split(','))
				{
					string[] kv = p.Split(':');
					if (kv.Length == 2 && float.TryParse(kv[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float a))
					{
						knots.Add(a);
					}
				}
			}
			var sb = new System.Text.StringBuilder();
			foreach (float a in knots)
			{
				float m = (1f - w) * Interp(baseTab ?? "", a) + w * Interp(refitTab ?? "", a);
				if (sb.Length > 0)
				{
					sb.Append(',');
				}
				sb.Append(a.ToString("0.###", CultureInfo.InvariantCulture)).Append(':').Append(m.ToString("F4", CultureInfo.InvariantCulture));
			}
			blendA = baseTab;
			blendB = refitTab;
			blendW = w;
			blendOut = sb.ToString();
			return blendOut;
		}

		public static float Sched(StallStagger.Fam f, float x)
		{
			string tab = f == StallStagger.Fam.BodyFore ? Plugin.ForeLiftSchedule : (f == StallStagger.Fam.BodyAft ? Plugin.AftLiftSchedule : null);
			if (string.IsNullOrEmpty(tab))
			{
				return 1f;
			}
			float m = Interp(tab, x);
			if (x <= FadeStart)
			{
				return m;
			}
			if (x >= FadeEnd)
			{
				return 1f;
			}
			float t = (x - FadeStart) / (FadeEnd - FadeStart);
			return Mathf.Lerp(m, 1f, t * t * (3f - 2f * t));
		}

		// 4.8.3 (Tom 25 Nov 23:54: unstable at low AoA, neutral 20-28 deg, unchanged past 28): additive lift-coefficient offsets
		// on the fore / aft families, "a:dCL,a:dCL,..." against body AoA, either sign (Plugin.ForeLiftOffset / AftLiftOffset,
		// empty = off), + = up, linear between knots, the first knot's value held below it, zero past the last knot. The two tables are fitted as a pair with no net normal force: a
		// pitching couple that is there at zero AoA and fades out as the AoA grows. The multipliers above cannot do this job:
		// they scale a lift that is zero at zero AoA, and any change of stability that leaves the moment past 28 deg alone has
		// to start from a different moment at zero.
		public static float Offset(StallStagger.Fam f, float bodyAoADeg)
		{
			string tab = f == StallStagger.Fam.BodyFore ? Plugin.ForeLiftOffset : (f == StallStagger.Fam.BodyAft ? Plugin.AftLiftOffset : null);
			if (string.IsNullOrEmpty(tab))
			{
				return 0f;
			}
			return InterpOffset(tab, bodyAoADeg);
		}

		private static float InterpOffset(string tab, float x)
		{
			float pa = 0f, pm = 0f;
			bool first = true;
			foreach (string p in tab.Split(','))
			{
				string[] kv = p.Split(':');
				if (kv.Length != 2 || !float.TryParse(kv[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float a) || !float.TryParse(kv[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float m))
				{
					return 0f;
				}
				if (first)
				{
					if (x <= a)
					{
						return m;
					}
					first = false;
				}
				else if (x <= a)
				{
					return pm + (m - pm) * (x - pa) / Mathf.Max(0.001f, a - pa);
				}
				pa = a;
				pm = m;
			}
			return 0f;
		}

		// F-35C 0.1.5: normal-force coefficient offset of a family at body AoA (deg), from Plugin.PostStallForeN ("a:dCN,..."); the aft
		// family carries the fore one x Plugin.PostStallAftRatio (negative: a couple, no net normal force)
		public static float NOffset(StallStagger.Fam f, float bodyAoADeg)
		{
			float k = Plugin.PostStallCouple;
			if (k <= 0f || (f != StallStagger.Fam.BodyFore && f != StallStagger.Fam.BodyAft))
			{
				return 0f;
			}
			string tab = Plugin.PostStallForeN;
			if (string.IsNullOrEmpty(tab))
			{
				return 0f;
			}
			float v = k * InterpOffset(tab, bodyAoADeg);
			return (f == StallStagger.Fam.BodyFore) ? v : (v * Plugin.PostStallAftRatio);
		}

		public static string KeyPart(StallStagger.Fam f)
		{
			return Plugin.ForeLiftSchedule + "|" + Plugin.AftLiftSchedule + "|" + Plugin.ForeLiftOffset + "|" + Plugin.AftLiftOffset + "|" + Plugin.PostStallCouple.ToString("F3") + "|" + Plugin.PostStallForeN + "|" + Core(f).ToString("F3") + "|" + LiftShape.BodyKey();
		}

		// 128-point charts in the game's sampling (index i <-> (i - 64) * ChartStep rad); drag is Aryx's. 2.4.6: x the
		// positive-AoA lift boost (LiftShape.BodyGain) on the negative chart angles (= positive body AoA) only
		public static void BuildCharts(StallStagger.Fam f, Func<float, float> clOfRad, Func<float, float> cdOfRad, float[] cl, float[] cd)
		{
			for (int i = 0; i < StallStagger.ChartN; i++)
			{
				float a = (i - 64) * StallStagger.ChartStep;
				float deg = a * 57.29578f;
				if (deg > 180f)
				{
					deg -= 360f;
				}
				cl[i] = clOfRad(a) * Mult(f, deg) * ((a < 0f) ? LiftShape.BodyGainFor(f, 0f - deg) : 1f);
				if (a < 0f)
				{
					cl[i] *= Sched(f, 0f - deg);
				}
				// chart angle = -body AoA; an upward force is a negative chart CL at every chart angle here (the lift acts along
				// -cross(v, right) x CL)
				cl[i] -= Offset(f, 0f - deg);
				cd[i] = cdOfRad(a);
				// F-35C 0.1.5 (PostStallCouple): a normal-force offset on the fore / aft families at post-stall body AoA (see
				// Plugin.PostStallForeN). Normal force N = L cos a + D sin a, so dCN is put on the lift chart x cos a and on the drag
				// chart x sin a: a force along the body's up axis at every AoA, nothing along the body's length.
				if (a < 0f)
				{
					float dn = NOffset(f, 0f - deg);
					if (dn != 0f)
					{
						float ar = (0f - deg) * (MathF.PI / 180f);
						cl[i] -= dn * Mathf.Cos(ar);
						// the aft family's share takes most of its plate drag away near 90-110 deg: never below a small positive drag
						cd[i] = Mathf.Max(cd[i] + dn * Mathf.Sin(ar), Mathf.Min(cd[i], 0.02f));
					}
				}
			}
		}
	}
}
