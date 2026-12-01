using System.Collections.Generic;
using UnityEngine;

namespace Aryx_F22E_StrikeRaptor.FCS
{
	// 2.7.5: measured per-axis capacity estimator — TELEMETRY ONLY, drives nothing.
	// 2.7.6: fixed per-group gains, one lumped online gain per axis, horizon-discounted committed term (12:31 log).
	//
	// What each axis can still do toward a side, in deg/s^2, as three parts that are each either measured or the
	// allocator's own decision (no independent table sums):
	//   1. what the axis is doing now: the filtered measured angular acceleration (passive airframe + effectors at `now`);
	//   2. what is already committed and still arriving within CapHorizon: the table increment from `now` to this tick's
	//      command, per effector group, counted only as far as the servo gets there within the horizon (12:31 log, push
	//      from 65 deg: a 65 deg stab swing was reversed by the allocator before it arrived, and counting it whole read
	//      2-4x the yaw the jet made), scaled by the group's gain;
	//   3. what the allocator would still give: a probe — the allocator solved once more from this tick's commands for a
	//      large extra demand toward the side, with the rest of its target unchanged — read per group and scaled by the
	//      same gains, then the commands restored.
	//
	// F-22E 4.7.0 / Revoker 1.7.0 (fromHold): the probes start from the HOLD allocation, not from this tick's command. The command is
	// what the rate loops ask for this tick; the governor's roll target is one of their inputs, so a capacity read from the command
	// closes a loop: capacity -> rate cap -> roll target -> the target's feed-forward -> command -> capacity. In held loaded rolls
	// that loop ran as a limit cycle (Revoker, 24 Nov 02:21 log, 46-57 s: cap 15-40 deg/s at 1.8 Hz, the roll demand +-60 deg/s^2,
	// canards and ailerons at their servo rate 30-55 % of the time). The hold allocation is the effectors that make zero angular
	// acceleration at the present rates: hold = mNowF - I wdotF, INDI's own synchronised estimate of everything the effectors are
	// not doing, with its sign turned. It moves with the flight condition, not with the rate loops. It is the estimator's own state
	// from tick to tick (one solve a tick, warm-started from its last answer), and each probe continues from its own last answer
	// too, so the figures are converged and continuous instead of one iteration away from wherever the command was.
	// A side's capacity is then the acceleration the allocator reaches from the hold allocation, and never less than what the axis
	// is already doing toward that side (parts 1 and 2 above): where a probe finds nothing more (the coordinated-rotation probe at
	// negative AoA, a push-over with the yaw already flowing) the figure is the 4.6.6 one.
	// Gains (achieved acceleration per table-modelled moment): per-group constants identified from the 2 Nov logs
	// (62,701 samples; rudders ~1.0, stabilators ~0.7, flaperons ~1.0 in yaw; ~1.0 / ~0.65 / ~1.0 in roll, nearly
	// constant with AoA). A per-group online identification was tried in 2.7.5 and collapsed in flight (stabs and
	// flaperons move together; the three gains sat at the clamp 22-68 % of the 12:31 log); what remains online is one
	// lumped gain per axis (achieved per modelled total effector moment, RLS on 0.1 s differences), logged only.
	internal sealed class CapacityEstimator
	{
		internal static bool CapEstOn = true;

		internal static float ProbeZ = 400f;      // deg/s^2 of extra yaw asked of the allocator in the probe

		internal static float ProbeX = 1500f;     // deg/s^2 of extra roll

		internal static int ProbeIters = 1;       // allocator solves per probe (warm-started from this tick's command)

		// 2.14.0: the two-axis probe. Past the rudder fade (and without fins at any AoA) the yaw the governor budgets is not an axis
		// of its own: the velocity-vector roll is one demand split cos a : sin a over body roll and yaw, served by the same
		// surfaces. A yaw-only probe lets the allocator re-purpose those surfaces for yaw that the real allocation keeps on roll
		// (2-4x over-read in the no-fin push-overs, 18:47 / 19:30 logs), and the allocator's per-axis unmet counts one shortfall
		// twice (the no-fin stop at 65 deg, 19:30 log 164 s: 8-13 read where the stabs had 40). The probe along the velocity-roll
		// direction asks for the whole rotation, reads what every group adds along it, and takes the unmet along it once.
		internal static float ProbeS = 800f;      // deg/s^2 of extra velocity-roll acceleration asked in the two-axis probe

		internal static float CapHorizon = 0.15f; // s, how far ahead the committed increment is counted

		// 2.21.0: the trade (the rolling-pull pitch share, FcsController ~6700) reads capZeP/N low-passed over this time. The trade
		// decides the pitch share for the next few tenths of a second from a reading that includes the allocator's per-tick unmet,
		// which can spike for a tick when it reshuffles a stab between roll and pitch (bench replay of the 3 Nov 09:53 log, 40.17 s:
		// unmet -9 -> -17 -> -20 for two ticks, capacity 34 -> 13 -> 24, the trade's share 27 -> 9 and the pitch command 30 -> 11
		// for one tick), and in the game the same read stepped the command twice in a rolling-pull entry (39.9-40.5 s). A one-tick
		// reading is not a capacity; a loss that lasts (rudders pinning, the shed in a push-over) comes through in a few ticks.
		// Tried and rejected alongside it: crediting the rudders' committed travel over 0.4 s instead of CapHorizon (a rudder sent
		// to its stop arrives) - it lifted the entry's pitch floor by 2-3 deg/s on the replay and put the bench's pull + roll
		// reversal at 450 km/h from 17 to 31 deg of sideslip: in a reversal the same credit promises the new side's yaw while the
		// rudders are still crossing and the measured term still reads the old side.
		internal static float TradeCapTau = 0.05f;   // s (3 ticks; 0.1 cost the bench 450 km/h pull + roll reversal 17.4 -> 19.0 deg and the 556 corkscrew-entry roll dip 63 -> 47 - the lag on a real loss)

		// per-group gains, yaw (rudders, stabilators, flaperons) and roll — from the 2 Nov logs
		internal static float CapGainZR = 1.0f, CapGainZS = 0.7f, CapGainZF = 1.0f;
		internal static float CapGainXR = 1.0f, CapGainXS = 0.65f, CapGainXF = 1.0f;

		internal static float GainTau = 10f;      // s, RLS forgetting (lumped online gain, telemetry)

		internal static float GainRidge = 0.002f; // per tick pull toward the prior of 1

		internal static float GainLo = 0.2f;

		internal static float GainHi = 1.6f;

		internal static float GainExcite = 3f;    // deg/s^2 of 0.1 s moment change needed to update

		internal static int DiffTicks = 6;        // 0.1 s at 60 Hz

		// telemetry (deg/s^2 unless noted); Z = yaw, X = roll; P/N = toward the positive/negative side of the axis
		public float wdZ, wdX;                                   // measured angular acceleration (filtered)
		public float cmZr, cmZs, cmZf, cmXr, cmXs, cmXf;         // committed increment per group, undiscounted
		public float dr, ds, df;                                 // discount per group: the share of the committed travel arriving within CapHorizon
		public float prZPr, prZPs, prZPf, prZNr, prZNs, prZNf;   // probe delivery per group, yaw
		public float prXPr, prXPs, prXPf, prXNr, prXNs, prXNf;   // probe delivery per group, roll
		public float prZPx, prZNx, prXPz, prXNz;                 // the probe's collateral on the other axis (total)
		public float gZ = 1f, gX = 1f;                           // lumped online gains (telemetry)
		public float capZP, capZN, capXP, capXN;                 // the composite: fixed gains, discounted committed term
		public float capZPraw, capZNraw, capXPraw, capXNraw;     // every gain at 1, committed term undiscounted
		public float prSPs, prSPf, prSNs, prSNf, prSPr, prSNr;   // 2.14.0: two-axis probe delivery per group, along the velocity-roll direction
		public float capSP, capSN;                               // 2.14.0: capacity along the velocity-roll direction (deg/s^2 of velocity-roll acceleration), toward +S / -S
		public float capZeP, capZeN;                             // 2.14.0: effective yaw capacity the consumers read: the yaw component of capS where the rudders are not the yaw axis, capZ where they are
		public float rudWDbg;                                    // the blend (1 = rudders are the yaw axis)
		public float capTrZeP, capTrZeN;                         // 2.21.0: capZeP/N low-passed over TradeCapTau (the trade's read)
		// 2.22.0: the same composites without the stabilators - what the yaw keeps once the pitch takes the stabs back (the shed cap's
		// read for a sweep that will cross the stabs' return to pitch). Measured term less the stabs' modelled yaw at `now`, committed
		// and probe terms less the stab group's, same unmet.
		public float capZeNsP, capZeNsN;
		public float wdZNs;                                      // measured yaw acceleration less the stabs' modelled share
		// 5.3.0: the pitch probe (see ProbeY). All as the effectors' modelled pitch moment x 1/Iyy, deg/s^2, nose-up positive.
		public int prYside;                                      // -1 = probed toward nose-down, +1 = nose-up, 0 = not probed this tick
		public float prYend;                                     // the effectors' pitch at the probe's answer: the furthest they go toward the side with the roll and yaw kept
		public float prYfreeLo, prYfreeHi;                       // the same without keeping the roll and yaw: every effector at its own nose-down / nose-up end (table sums)
		public float prYcolX, prYcolZ;                           // the roll and yaw the probe's answer is off the kept ones by
		public float prYkeepX, prYkeepZ;                         // the roll and yaw kept
		public float prYsurfRem;                                 // how much further toward the side the surfaces (everything but the nozzles) go in the probe's answer than in this tick's command (>= 0)
		private bool trInit;
		public int gUpdZ, gUpdX;                                 // whether the RLS updated this tick

		// lumped RLS state
		private float thZ = 1f, thX = 1f, PZ = 1f, PX = 1f;
		private readonly float[] ringMZ, ringMX, ringWdZ, ringWdX;
		private int ringN, ringHead;
		private readonly float[] savedCmd = new float[16];
		// 4.7.0 (fromHold): the hold allocation (this object's own state from tick to tick), the probes' starting point, and each
		// probe's last answer
		private readonly float[] baseCmd = new float[16], holdCmd = new float[16];
		private int holdN;
		private bool holdOn;
		private readonly float[][] probeCmd = new float[7][];
		private readonly int[] probeN = new int[7];
		public float holdZ, holdX;   // yaw / roll acceleration at the hold allocation (0 = the hold is reachable)

		public CapacityEstimator()
		{
			int n = Mathf.Max(2, DiffTicks);
			ringMZ = new float[n]; ringMX = new float[n]; ringWdZ = new float[n]; ringWdX = new float[n];
		}

		internal static int SlatEstGroup = 2;

		private static int Group(Effector e)
		{
			if (e is SurfaceEffector s)
			{
				if (s.kind == SurfaceKind.Rudder) return 0;
				if (s.kind == SurfaceKind.Stabilator) return 1;
				return 2;   // flaperons / ailerons
			}
			if (e is SlatEffector) return SlatEstGroup;   // 4.6.1: the slats as wing roll effectors (2, with the flaperons) or not counted (-1)
			return -1;      // TVC: pitch only on this jet; its yaw/roll share is not modelled
		}

		// Called once per tick right after the allocation, with the effectors' cmd = this tick's decision and Mnow at `now`.
		// wdot: filtered measured angular acceleration (rad/s^2, aero frame x roll / y pitch / z yaw).
		// hold: the total effector moment that makes zero angular acceleration now (mNowF - I wdotF, same units as target).
		// fromHold: the 4.7.0 read (see the header); false = the 4.6.6 read exactly.
		public void Step(List<Effector> effs, Allocator alloc, Vector3 wdot, float[,] IaInv, Vector3 target, float dt, Vector3 unmet, float alphaDeg, float rudW, Vector3 hold, bool fromHold, int pitchSide = 0)
		{
			if (!CapEstOn) return;
			float ix = IaInv[0, 0] * 57.29578f, iz = IaInv[2, 2] * 57.29578f;
			wdZ = wdot.z * 57.29578f;
			wdX = wdot.x * 57.29578f;
			// ---- group moments at now, the committed increment to cmd, and the share of it arriving within the horizon
			float[] cmZ = { 0f, 0f, 0f }, cmX = { 0f, 0f, 0f }, cmZd = { 0f, 0f, 0f }, cmXd = { 0f, 0f, 0f }, trav = { 0f, 0f, 0f }, travIn = { 0f, 0f, 0f };
			float mNowZ = 0f, mNowX = 0f, mNowZs = 0f;
			for (int i = 0; i < effs.Count; i++)
			{
				Effector e = effs[i];
				if (!e.active) continue;
				int g = Group(e);
				if (g < 0) continue;
				Vector3 mn = e.Mnow, mc = e.MAt(e.cmd);
				mNowZ += mn.z * iz; mNowX += mn.x * ix;
				if (g == 1) mNowZs += mn.z * iz;
				float dz = (mc.z - mn.z) * iz, dx = (mc.x - mn.x) * ix;
				cmZ[g] += dz; cmX[g] += dx;
				float tr = Mathf.Abs(e.cmd - e.now);
				float share = (tr > 1E-03f) ? Mathf.Clamp01(Mathf.Max(1f, e.rate) * CapHorizon / tr) : 1f;
				cmZd[g] += dz * share; cmXd[g] += dx * share;
				trav[g] += tr; travIn[g] += tr * share;
			}
			cmZr = cmZ[0]; cmZs = cmZ[1]; cmZf = cmZ[2];
			cmXr = cmX[0]; cmXs = cmX[1]; cmXf = cmX[2];
			dr = (trav[0] > 1E-03f) ? travIn[0] / trav[0] : 1f;
			ds = (trav[1] > 1E-03f) ? travIn[1] / trav[1] : 1f;
			df = (trav[2] > 1E-03f) ? travIn[2] / trav[2] : 1f;
			// ---- lumped online gains (telemetry)
			gUpdZ = Rls(ref thZ, ref PZ, ringMZ, ringWdZ, mNowZ, wdZ, dt) ? 1 : 0;
			gUpdX = Rls(ref thX, ref PX, ringMX, ringWdX, mNowX, wdX, dt) ? 1 : 0;
			int n = ringMZ.Length;
			ringHead = (ringHead + 1) % n;
			ringMZ[ringHead] = mNowZ; ringMX[ringHead] = mNowX; ringWdZ[ringHead] = wdZ; ringWdX[ringHead] = wdX;
			if (ringN < n) ringN++;
			gZ = thZ; gX = thX;
			// ---- allocator probes from this tick's commands (restored afterwards)
			int cnt = Mathf.Min(effs.Count, savedCmd.Length);
			for (int i = 0; i < cnt; i++) savedCmd[i] = effs[i].cmd;
			// the probes' starting point and what they add to: this tick's command (4.6.6), or the hold allocation
			fromHold = fromHold && !float.IsNaN(hold.x + hold.y + hold.z) && !float.IsInfinity(hold.x + hold.y + hold.z);
			holdOn = fromHold;
			float hZ = 0f, hX = 0f, hZs = 0f;
			if (fromHold)
			{
				if (holdN != cnt)
				{
					for (int i = 0; i < cnt; i++) holdCmd[i] = savedCmd[i];
					for (int k = 0; k < probeN.Length; k++) probeN[k] = 0;
					holdN = cnt;
				}
				for (int i = 0; i < cnt; i++) effs[i].cmd = Mathf.Clamp(holdCmd[i], effs[i].lo, effs[i].hi);
				alloc.Solve(effs, hold);
				for (int i = 0; i < cnt; i++)
				{
					Effector e = effs[i];
					holdCmd[i] = e.cmd;
					baseCmd[i] = e.cmd;
					if (!e.active) continue;
					Vector3 mh = e.MAt(e.cmd);
					hZ += mh.z; hX += mh.x;
					if (Group(e) == 1) hZs += mh.z * iz;
				}
				// the acceleration the jet has with the effectors at the hold allocation: zero where the hold is reachable
				hZ = (hZ - hold.z) * iz; hX = (hX - hold.x) * ix;
				target = hold;
				unmet = Vector3.zero;   // the unmet is this tick's command's, not the hold allocation's
			}
			else
			{
				for (int i = 0; i < cnt; i++) baseCmd[i] = savedCmd[i];
				holdN = 0;
			}
			float[] dZ = new float[3], dX = new float[3];
			float colX, colZ;
			Probe(0, effs, alloc, target, new Vector3(0f, 0f, ProbeZ / iz), ix, iz, dZ, out colX, out colZ, cnt, true);
			prZPr = dZ[0]; prZPs = dZ[1]; prZPf = dZ[2]; prZPx = colX;
			Probe(1, effs, alloc, target, new Vector3(0f, 0f, -ProbeZ / iz), ix, iz, dZ, out colX, out colZ, cnt, true);
			prZNr = -dZ[0]; prZNs = -dZ[1]; prZNf = -dZ[2]; prZNx = colX;
			Probe(2, effs, alloc, target, new Vector3(ProbeX / ix, 0f, 0f), ix, iz, dX, out colX, out colZ, cnt, false);
			prXPr = dX[0]; prXPs = dX[1]; prXPf = dX[2]; prXPz = colZ;
			Probe(3, effs, alloc, target, new Vector3(-ProbeX / ix, 0f, 0f), ix, iz, dX, out colX, out colZ, cnt, false);
			prXNr = -dX[0]; prXNs = -dX[1]; prXNf = -dX[2]; prXNz = colZ;
			// 2.14.0: along the velocity-roll direction u = (cos a, 0, sin a) in body (roll, pitch, yaw) acceleration space
			float ca = Mathf.Cos(alphaDeg * (3.14159274f / 180f)), sa = Mathf.Sin(alphaDeg * (3.14159274f / 180f));
			// 2.15.0: the probe's answer is read per axis. 2.16.0: the yaw consumers budget the YAW component of what the coordinated
			// rotation can do - the probe is sent along +/-u (so the roll surfaces stay on the roll; a pure-yaw probe re-purposes them,
			// 2.14.0's over-read) and read on the yaw axis alone, with the measured and committed yaw and the yaw unmet, exactly as capZP/N
			// are read from the yaw-only probe. 2.15.0's limiting-axis read let the roll axis's measured deceleration (the roll cut by a
			// rate limit) and the roll's unmet read as a yaw shortfall: 20:19 log (both fins gone), 120.7-121.3 s, capZeP -8...-27 while
			// the yaw was measurably shedding 15-23 deg/s^2.
			float sgZ = (sa >= 0f) ? 1f : -1f;
			float[] dSx = new float[3], dSzU = new float[3], dSzD = new float[3];
			ProbeS2(4, effs, alloc, target, new Vector3(ProbeS * ca / ix, 0f, ProbeS * sa / iz), ix, iz, dSx, dSzU, cnt);
			ProbeS2(5, effs, alloc, target, new Vector3(-ProbeS * ca / ix, 0f, -ProbeS * sa / iz), ix, iz, dSx, dSzD, cnt);
			ProbeY(6, effs, alloc, target, pitchSide, ix, IaInv[1, 1] * 57.29578f, iz, cnt);
			for (int i = 0; i < cnt; i++) effs[i].cmd = savedCmd[i];
			// +Z side = the rotation about sign(sin a) u; -Z side the other way. Per group, the yaw increment toward that side.
			float[] zP = (sa >= 0f) ? dSzU : dSzD, zN = (sa >= 0f) ? dSzD : dSzU;
			prSPr = sgZ * zP[0]; prSPs = sgZ * zP[1]; prSPf = sgZ * zP[2];
			prSNr = -sgZ * zN[0]; prSNs = -sgZ * zN[1]; prSNf = -sgZ * zN[2];
			// ---- composite capacity toward each side (positive magnitudes; negative = the axis cannot even hold this side)
			// 2.8.1: a probe cannot promise what the allocator reports it is not delivering of the demand it already has toward that
			// side (the 15:29 pushes from 65 deg: unmet yaw 55-90 deg/s^2 with the probe still reading 30-40, capacity 2.3x the shed
			// the axis made; less the unmet, 1.3x)
			holdZ = hZ; holdX = hX;
			float uZP = Mathf.Max(0f, unmet.z), uZN = Mathf.Max(0f, 0f - unmet.z), uXP = Mathf.Max(0f, unmet.x), uXN = Mathf.Max(0f, 0f - unmet.x);
			float comZ = CapGainZR * cmZd[0] + CapGainZS * cmZd[1] + CapGainZF * cmZd[2];
			float comX = CapGainXR * cmXd[0] + CapGainXS * cmXd[1] + CapGainXF * cmXd[2];
			capZP = Cap(wdZ + comZ, hZ, Mathf.Max(0f, CapGainZR * prZPr + CapGainZS * prZPs + CapGainZF * prZPf - uZP));
			capZN = Cap(-wdZ - comZ, -hZ, Mathf.Max(0f, CapGainZR * prZNr + CapGainZS * prZNs + CapGainZF * prZNf - uZN));
			capXP = Cap(wdX + comX, hX, Mathf.Max(0f, CapGainXR * prXPr + CapGainXS * prXPs + CapGainXF * prXPf - uXP));
			capXN = Cap(-wdX - comX, -hX, Mathf.Max(0f, CapGainXR * prXNr + CapGainXS * prXNs + CapGainXF * prXNf - uXN));
			float comZ1 = cmZr + cmZs + cmZf, comX1 = cmXr + cmXs + cmXf;
			capZPraw = holdOn ? Mathf.Max(wdZ + comZ1, hZ + prZPr + prZPs + prZPf) : (wdZ + comZ1 + prZPr + prZPs + prZPf);
			capZNraw = holdOn ? Mathf.Max(-wdZ - comZ1, -hZ + prZNr + prZNs + prZNf) : (-wdZ - comZ1 + prZNr + prZNs + prZNf);
			capXPraw = holdOn ? Mathf.Max(wdX + comX1, hX + prXPr + prXPs + prXPf) : (wdX + comX1 + prXPr + prXPs + prXPf);
			capXNraw = holdOn ? Mathf.Max(-wdX - comX1, -hX + prXNr + prXNs + prXNf) : (-wdX - comX1 + prXNr + prXNs + prXNf);
			// 2.16.0: the yaw the coordinated rotation can add toward each side (same gains, same measured / committed / unmet terms
			// as capZP/N; only the probe differs). capSP/SN keep their names in the telemetry.
			capSP = Cap(wdZ + comZ, hZ, Mathf.Max(0f, CapGainZR * prSPr + CapGainZS * prSPs + CapGainZF * prSPf - uZP));
			capSN = Cap(-wdZ - comZ, -hZ, Mathf.Max(0f, CapGainZR * prSNr + CapGainZS * prSNs + CapGainZF * prSNf - uZN));
			// the yaw the consumers may budget: with the rudders as the yaw axis (rudW 1) the yaw-only figure; without them the yaw
			// component of what the whole rotation can do
			float capZSP = capSP, capZSN = capSN;
			rudWDbg = Mathf.Clamp01(rudW);
			capZeP = Mathf.Lerp(capZSP, capZP, rudWDbg);
			capZeN = Mathf.Lerp(capZSN, capZN, rudWDbg);
			// 2.22.0: without the stabilators (see the fields)
			float sMeas = CapGainZS * mNowZs, sCom = CapGainZS * cmZd[1];
			wdZNs = wdZ - sMeas;
			float comZNs = comZ - sCom;
			float hZNs = hZ - CapGainZS * hZs;
			float zPNs = Cap(wdZNs + comZNs, hZNs, Mathf.Max(0f, CapGainZR * prZPr + CapGainZF * prZPf - uZP));
			float zNNs = Cap(-wdZNs - comZNs, -hZNs, Mathf.Max(0f, CapGainZR * prZNr + CapGainZF * prZNf - uZN));
			float sPNs = Cap(wdZNs + comZNs, hZNs, Mathf.Max(0f, CapGainZR * prSPr + CapGainZF * prSPf - uZP));
			float sNNs = Cap(-wdZNs - comZNs, -hZNs, Mathf.Max(0f, CapGainZR * prSNr + CapGainZF * prSNf - uZN));
			capZeNsP = Mathf.Lerp(sPNs, zPNs, rudWDbg);
			capZeNsN = Mathf.Lerp(sNNs, zNNs, rudWDbg);
			// 2.21.0: the trade's read (see TradeCapTau)
			float trP = capZeP, trN = capZeN;
			if (!trInit) { capTrZeP = trP; capTrZeN = trN; trInit = true; }
			float kTr = dt / (Mathf.Max(0f, TradeCapTau) + dt);
			capTrZeP += (trP - capTrZeP) * kTr;
			capTrZeN += (trN - capTrZeN) * kTr;
		}

		// from the hold allocation each probe continues from its own last answer; from the command it restarts there every tick
		private void ProbeStart(int k, List<Effector> effs, int cnt)
		{
			if (holdOn && (probeCmd[k] == null || probeN[k] != cnt))
			{
				if (probeCmd[k] == null) probeCmd[k] = new float[savedCmd.Length];
				for (int i = 0; i < cnt; i++) probeCmd[k][i] = baseCmd[i];
				probeN[k] = cnt;
			}
			for (int i = 0; i < cnt; i++) effs[i].cmd = holdOn ? Mathf.Clamp(probeCmd[k][i], effs[i].lo, effs[i].hi) : baseCmd[i];
		}

		// One side's capacity. now: what the axis is doing toward the side (measured + committed). add: what the probe adds.
		// From this tick's command (4.6.6) the two add up. From the hold allocation the figure is what the allocator reaches from it
		// (hold + add), and never less than what the axis is already doing toward the side.
		private float Cap(float now, float hold, float add)
		{
			return holdOn ? Mathf.Max(now, hold + add) : (now + add);
		}
		private void Probe(int k, List<Effector> effs, Allocator alloc, Vector3 target, Vector3 dT, float ix, float iz, float[] outG, out float colX, out float colZ, int cnt, bool yaw)
		{
			ProbeStart(k, effs, cnt);
			for (int it = 0; it < ProbeIters; it++) alloc.Solve(effs, target + dT);
			if (holdOn) for (int i = 0; i < cnt; i++) probeCmd[k][i] = effs[i].cmd;
			outG[0] = outG[1] = outG[2] = 0f;
			colX = colZ = 0f;
			for (int i = 0; i < cnt; i++)
			{
				Effector e = effs[i];
				if (!e.active) continue;
				Vector3 d = e.MAt(e.cmd) - e.MAt(baseCmd[i]);
				colX += d.x * ix; colZ += d.z * iz;
				int g = Group(e);
				if (g < 0) continue;
				outG[g] += yaw ? d.z * iz : d.x * ix;
			}
		}

		// 2.14.0: probe along u; each group's delivery read as its (roll, yaw) acceleration increment projected on u, with the per-axis gains
		private void ProbeS2(int k, List<Effector> effs, Allocator alloc, Vector3 target, Vector3 dT, float ix, float iz, float[] outX, float[] outZ, int cnt)
		{
			ProbeStart(k, effs, cnt);
			for (int it = 0; it < ProbeIters; it++) alloc.Solve(effs, target + dT);
			if (holdOn) for (int i = 0; i < cnt; i++) probeCmd[k][i] = effs[i].cmd;
			outX[0] = outX[1] = outX[2] = 0f; outZ[0] = outZ[1] = outZ[2] = 0f;
			for (int i = 0; i < cnt; i++)
			{
				Effector e = effs[i];
				if (!e.active) continue;
				int g = Group(e);
				if (g < 0) continue;
				Vector3 d = e.MAt(e.cmd) - e.MAt(baseCmd[i]);
				float gx = (g == 0) ? CapGainXR : ((g == 1) ? CapGainXS : CapGainXF);
				float gz = (g == 0) ? CapGainZR : ((g == 1) ? CapGainZS : CapGainZF);
				outX[g] += gx * d.x * ix; outZ[g] += gz * d.z * iz;
			}
		}

		// 5.3.0: the pitch probe - how much further the effectors can take the pitch toward a side WITHOUT giving up the roll and yaw
		// they are holding. The roll governor (FcsController.RollGovStep) adds the surfaces' part of it to the nozzles' margin.
		// Until 5.2.2 the governor read the nozzles' remaining travel alone: with the nozzles on their stop it cut the roll whether
		// or not the stabs could still push the nose down (30 Nov plan, claude/F22E_roll_governor_total_pitch_reserve_plan_2026-11-30.md).
		// The probe is one more allocator solve like the others: the same effectors, tables, windows and costs, asked for a pitch
		// moment past every effector's own end toward the side (so it cannot be reached and the answer is the limit), with the roll and
		// yaw of its starting target (the hold allocation's: what keeps the present roll and yaw rates, not this tick's rate-loop
		// demand) weighted ProbeYKeep times over the pitch. The allocator's own weights put pitch first and would take the stabs
		// off the roll to answer; weighted this way the pitch gets what is left once the roll and yaw are served, which is the
		// question the governor asks. Read: how much further toward the side the surfaces (everything but the nozzles) are in the
		// answer than in this tick's command, on each effector's true pitch curve; beside it the plain table sums (roll and yaw let
		// go) and the roll / yaw the answer missed by, for the telemetry.
		internal static float ProbeYKeep = 10000f;   // roll and yaw weighted this many times over their own weights in the pitch probe

		internal static float ProbeYPast = 30f;      // deg/s^2 past the free end the probe asks for

		internal static int ProbeYIters = 1;

		private static float TrueY(Effector e, float c)
		{
			float[] t = e.yTrue;
			if (t == null || t.Length != e.N || e.N < 2) return e.MAt(c).y;
			float f = (c - e.min) / e.Step;
			if (f <= 0f) return t[0];
			if (f >= (float)(e.N - 1)) return t[e.N - 1];
			int i = (int)f;
			return t[i] + (t[i + 1] - t[i]) * (f - (float)i);
		}

		private void ProbeY(int k, List<Effector> effs, Allocator alloc, Vector3 target, int side, float ix, float iy, float iz, int cnt)
		{
			prYside = side;
			if (side == 0)
			{
				probeN[k] = 0;   // the next probe starts from the base again
				return;
			}
			float lo = 0f, hi = 0f;
			for (int i = 0; i < cnt; i++)
			{
				Effector e = effs[i];
				if (!e.active || e.N < 2) continue;
				// within the window the allocator may command this tick (lo..hi), the ends included
				float a = e.MAt(e.lo).y, b = e.MAt(e.hi).y;
				float mn = Mathf.Min(a, b), mx = Mathf.Max(a, b);
				for (int j = 0; j < e.N; j++)
				{
					float g = e.grid[j];
					if (g <= e.lo || g >= e.hi) continue;
					float y = e.M[j].y;
					if (y < mn) mn = y;
					if (y > mx) mx = y;
				}
				lo += mn; hi += mx;
			}
			prYfreeLo = lo * iy; prYfreeHi = hi * iy;
			ProbeStart(k, effs, cnt);
			Vector3 w0 = alloc.axisWeight;
			// (the stab branch scan is the real allocation's, not a probe's: the worker's allocator never has it, and with EstimatorThreaded
			// off this runs on the main allocator, which does)
			bool scan0 = alloc.branchScan;
			alloc.branchScan = false;
			alloc.axisWeight = new Vector3(Mathf.Max(1f, w0.x) * ProbeYKeep, w0.y, Mathf.Max(1f, w0.z) * ProbeYKeep);
			Vector3 ask = new Vector3(target.x, ((side < 0) ? lo : hi) + (float)side * ProbeYPast / iy, target.z);
			try
			{
				for (int it = 0; it < ProbeYIters; it++) alloc.Solve(effs, ask);
			}
			finally
			{
				alloc.axisWeight = w0;
				alloc.branchScan = scan0;
			}
			if (holdOn) for (int i = 0; i < cnt; i++) probeCmd[k][i] = effs[i].cmd;
			Vector3 sum = Vector3.zero;
			float dSurf = 0f;
			for (int i = 0; i < cnt; i++)
			{
				Effector e = effs[i];
				if (!e.active) continue;
				Vector3 m = e.MAt(e.cmd);
				sum += m;
				// read on the effector's true pitch curve where the table's is the monotone envelope (the stabs past their lift peak)
				float d = (TrueY(e, e.cmd) - TrueY(e, savedCmd[i])) * (float)side;
				if (!(e is TvcEffector)) dSurf += d;
			}
			prYsurfRem = Mathf.Max(0f, dSurf * iy);
			prYend = sum.y * iy;
			prYcolX = (sum.x - target.x) * ix; prYcolZ = (sum.z - target.z) * iz;
			prYkeepX = target.x * ix; prYkeepZ = target.z * iz;
		}

		// one-parameter RLS on DiffTicks-sample differences: d(wdot) = th . d(total effector moment)
		private bool Rls(ref float th, ref float P, float[] ringM, float[] ringWd, float mNow, float wd, float dt)
		{
			int n = ringM.Length;
			if (ringN < n) return false;
			int old = (ringHead + 1) % n;   // DiffTicks ticks back
			float x = mNow - ringM[old];
			float y = wd - ringWd[old];
			if (Mathf.Abs(x) < GainExcite) return false;
			float lam = Mathf.Exp(-dt / Mathf.Max(0.1f, GainTau));
			float px = P * x;
			float den = lam + x * px;
			if (den < 1E-06f) return false;
			float k = px / den;
			th += k * (y - x * th);
			P = Mathf.Min(5f, (P - k * px) / lam);
			th += GainRidge * (1f - th);
			th = Mathf.Clamp(th, GainLo, GainHi);
			return true;
		}
	}
}
