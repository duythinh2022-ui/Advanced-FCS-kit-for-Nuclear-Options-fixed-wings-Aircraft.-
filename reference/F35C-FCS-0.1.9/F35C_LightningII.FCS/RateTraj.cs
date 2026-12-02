using UnityEngine;

namespace F35C_LightningII.FCS
{
	internal struct RateTraj
	{
		public float x;

		public float v;

		public void Reset(float x0)
		{
			x = x0;
			v = 0f;
		}

		public void Step(float target, float A, float J, float dt)
		{
			Step(target, A, J, J, dt);
		}

		public void Step(float target, float A, float J, float Jend, float dt)
		{
			Step(target, A, J, Jend, dt, 0f);
		}

		// 3.1.8: vT = the target's own rate of change. The capture lands on a moving target with the target's slope instead of with zero
		// (vT = 0 is the stationary capture, bit for bit)
		public void Step(float target, float A, float J, float Jend, float dt, float vT)
		{
			Step(target, A, J, Jend, dt, vT, -1f);
		}

		// F-22E 5.5.1: landTau >= 0 = on the tick the plan lands on its target, v becomes the plan's own move of that tick, (target - x) / dt,
		// instead of zero (landTau > 0: low-passed over landTau from the plan's rate before it). v is what the control law feeds
		// forward as the plan's acceleration. With a zero on the landing tick, a target that creeps (a roll limit following the
		// airspeed, 2 deg/s^2) made the plan land on one tick (v = 0) and run after it on the next (v = -1.6): feed-forward
		// 0 <-> -1.6 deg/s^2 every tick, the wing surfaces and rudders buzzing +-0.23 deg with it (bench, half-stick roll at 36 deg
		// AoA, 10 ticks). The low-pass is for a target that flickers from tick to tick (the roll limit, by 0.01 deg/s: fed forward
		// unfiltered that is +-0.6 deg/s^2). On a standing target v is zero again from the next tick. landTau < 0 is the old
		// landing, bit for bit.
		public void Step(float target, float A, float J, float Jend, float dt, float vT, float landTau)
		{
			Step(target, A, J, Jend, dt, vT, landTau, 0f);
		}

		// F-35C 0.1.5: landK > 0 = the last part of a capture is proportional. The plan's acceleration v follows the time-optimal
		// square-root curve sqrt(2 Jend e) down to the error e_l = Jend / landK^2 and landK x e from there (the two meet with the same
		// value and slope: the "proximate time-optimal" capture). The square-root curve alone has an unbounded slope at zero error, so a
		// target that moves a little - and the rate targets do, all the time: the roll limit follows the AoA and the airspeed, the
		// governors pace it, the pitch bounds follow the measured authority - made the plan's acceleration swing by sqrt(2 Jend x move):
		// 0.5 deg/s of target movement = 25 deg/s^2, fed forward to the surfaces one for one. On a ramping target the plan braked onto
		// it, found it gone, ran after it and braked again (F-35C 02:39 log of 1 Dec, 210.6 s: acceleration -116 / -94 / -156 / -62 / -17 / -75 / +11
		// deg/s^2 inside 0.8 s on a target falling steadily at 60 deg/s^2). Proportional, the same 0.5 deg/s moves it by landK x 0.5 and
		// a ramp is followed at the ramp's own slope, a constant e = slope / landK behind. Large changes (the stick) are flown on the
		// square-root curve and the acceleration and jerk limits exactly as before. landK = 0: the old capture, bit for bit.
		public void Step(float target, float A, float J, float Jend, float dt, float vT, float landTau, float landK)
		{
			if (landK > 0f && vT == 0f)
			{
				float e = target - x;
				float ae = Mathf.Abs(e);
				float el = Jend / (landK * landK);
				float vs = (ae <= el) ? (landK * ae) : Mathf.Sqrt(2f * Jend * (ae - 0.5f * el));
				float want = Mathf.Sign(e) * Mathf.Min(A, vs);
				// F-35C 0.1.8 (Tom 1 Dec 22:38: supersonic stick release "mushy", the nose bounces back; not in MPO): the plan must not carry
				// its acceleration away from the target. 0.1.5 kept v on the landing tick and when moving away (the jerk limit was to
				// carry it through zero), so a capture landed on zero with its full braking acceleration still on and ran past it at
				// the jerk limit: F-22E 22:33 log, 137.3 s, Mach 1.48, release from 44 deg/s, qT 0 -> -24 deg/s with the stick centred (bench
				// replay -42). Worst in the G regime, where the release shaping (ReleaseTauG) lowers the jerk limit. Now the same two
				// rules as the square-root capture below: moving away from the target drops v, and the landing tick sets it as
				// that capture does (zero, or the plan's own move with landTau).
				if (e * v < 0f)
				{
					v = 0f;
				}
				float vL0 = v;
				v = Mathf.MoveTowards(v, want, J * dt);
				float xn = x + v * dt;
				if ((target - xn) * e <= 0f)
				{
					xn = target;
					v = (landTau >= 0f && dt > 1E-06f) ? (vL0 + (e / dt - vL0) * (dt / (landTau + dt))) : 0f;
				}
				x = xn;
				return;
			}
			if (vT != 0f)
			{
				StepMoving(target, A, J, Jend, dt, vT);
				return;
			}
			float num = target - x;
			if (num * v < 0f)
			{
				v = 0f;
			}
			float v0 = v;
			float num2 = J * dt;
			float num4 = Jend * dt;
			float target2 = Mathf.Sign(num) * Mathf.Min(A, Mathf.Sqrt(0.25f * num4 * num4 + 2f * Jend * Mathf.Abs(num)) - 0.5f * num4);
			v = Mathf.MoveTowards(v, target2, J * dt);
			float num3 = x + v * dt;
			if ((target - num3) * num <= 0f)
			{
				num3 = target;
				v = (landTau >= 0f && dt > 1E-06f) ? (v0 + (num / dt - v0) * (dt / (landTau + dt))) : 0f;
			}
			x = num3;
		}
	
		private void StepMoving(float target, float A, float J, float Jend, float dt, float vT)
		{
			vT = Mathf.Clamp(vT, 0f - A, A);
			float num = target - x;
			float vRel = v - vT;
			if (num * vRel < 0f)
			{
				// moving away from the target relative to it: drop the relative part (as the stationary capture drops v)
				v = vT;
				vRel = 0f;
			}
			float num4 = Jend * dt;
			float rel = Mathf.Sign(num) * (Mathf.Sqrt(0.25f * num4 * num4 + 2f * Jend * Mathf.Abs(num)) - 0.5f * num4);
			float target2 = Mathf.Clamp(vT + rel, 0f - A, A);
			v = Mathf.MoveTowards(v, target2, J * dt);
			float num3 = x + v * dt;
			float tNext = target + vT * dt;
			if ((tNext - num3) * num <= 0f)
			{
				num3 = tNext;
				v = vT;
			}
			x = num3;
		}
	}
}
