using UnityEngine;

namespace F35C_LightningII.FCS
{
	internal abstract class Effector
	{
		public string name;

		public bool active;

		public float min;

		public float max;

		public float now;

		public float cmd;

		public float cmdOut;

		public float cmdLag;

		public RateTraj outTraj;

		public float rate;

		// 2.41.0: the allocator balances the other effectors against where this one will be within reachTau s (its servo's
		// reach toward its command), not against the command itself. 0 = not used.
		public float reachTau;

		// 2.42 (Allocator.TwoHorizon): this effector's reach plan is scored against its destination plan
		public bool twoHorizon;

		public float mu = 0.0001f;

		public float muBase = -1f;

		public float lam = 2E-05f;

		public float lo;

		public float hi;

		public Effector partner;

		public float pairSign = 1f;

		public float symCost;

		// 2.0.6: symmetric-part target (deg, the common deflection both pair members are pulled toward; rudder toe)
		public float symTarget;

		public float regNorm;

		public float RegN => (regNorm > 0f && Allocator.RegOrigRange) ? regNorm : Mathf.Max(1f, max);

		public float antiCost;

		// 1.8.32 nozzle budget: beyond +-band of anchor, each degree costs anchorK x (deg/RegN)^2 on top of mu/lam.
		public float anchor;

		public float band;

		public float anchorK;

		public int N;

		public float[] grid;

		public Vector3[] M;

		public Vector3 Mnow;

		// F-22E 5.0.0 (Allocator.PairBlocks): this effector's true pitch curve over the grid, past its lift peak included, where the
		// pitch column of M is a monotone envelope (the stabilators: SurfaceEffector.rawY). null = M.y is the true curve.
		public float[] yTrue;

		// F-35C 0.1.4 (Allocator.FoldSplitK): the surface's local AoA as a line in its deflection (fA0 + fSl * c) and its lift
		// peak (fSt), set each tick by the controller; fOn = known this tick
		public bool fOn;

		public float fA0, fSl, fSt;

		// F-35C 0.1.4 (Allocator.StallCommitK): how far the surface's actual position is at or past its lift peak (0..1)
		public float fCommit;

		// 1.8.41: roll-fight group for the Allocator: 1 = stabilators, 2 = outboard flaperons, 3 = inboard flaperons, 0 = none
		public int rollGroup;

		// 1.8.42: pitch-fight group: 1 = stabilators, 2 = TVC, 0 = none
		public int pitchGroup;

		public float Step => (max - min) / (float)(N - 1);

		protected void AllocGrid(int n)
		{
			N = n;
			grid = new float[n];
			M = new Vector3[n];
		}

		internal static bool SmoothTables = false;

		public Vector3 MAt(float c)
		{
			if (N < 2)
			{
				return Vector3.zero;
			}
			float num = (c - min) / Step;
			if (num <= 0f)
			{
				return M[0];
			}
			if (num >= (float)(N - 1))
			{
				return M[N - 1];
			}
			int num2 = (int)num;
			float num3 = num - (float)num2;
			Vector3 m;
			if (SmoothTables && N >= 3)
			{
				// F-35C 0.1.4: C1 (cubic Hermite, Catmull-Rom tangents) between the table points, so the solve's optimum moves
				// continuously with its target instead of sitting on a table point (the linear table's corners)
				Vector3 p0 = M[num2], p1 = M[num2 + 1];
				Vector3 m0 = (num2 > 0) ? (0.5f * (p1 - M[num2 - 1])) : (p1 - p0);
				Vector3 m1 = (num2 + 2 < N) ? (0.5f * (M[num2 + 2] - p0)) : (p1 - p0);
				float t = num3, t2 = t * t, t3 = t2 * t;
				m = (2f * t3 - 3f * t2 + 1f) * p0 + (t3 - 2f * t2 + t) * m0 + (-2f * t3 + 3f * t2) * p1 + (t3 - t2) * m1;
			}
			else
			{
				m = M[num2] + (M[num2 + 1] - M[num2]) * num3;
			}
			// F-22E 3.0.1 (AnchorLateral): the live point as an extra node of the table, between its two grid neighbours
			if (nodeOn && num2 == nodeK)
			{
				float g0 = min + (float)num2 * Step;
				float w = (c <= nodeC) ? ((nodeC > g0) ? ((c - g0) / (nodeC - g0)) : 1f) : ((g0 + Step > nodeC) ? ((g0 + Step - c) / (g0 + Step - nodeC)) : 1f);
				m += nodeD * w;
			}
			return m;
		}

		// F-22E 3.0.1 (AnchorLateral): INDI builds its target on the live moment (sum Mnow); the allocator answers from this table,
		// linear between grid points. Where the two disagree at the surface's position, the difference was added to every tick's
		// target as if the pilot had asked for it, and the rate loop settled with a standing error of (mismatch) / (I K): a slow
		// roll / yaw creep with the stick centred whenever a trim puts the left and right surfaces at different deflections (an
		// engine out, a load, damage), where their errors stop cancelling. The surface sets its live point as a node of the roll
		// and yaw columns: the table passes through the live moment there and is unchanged at every grid point, so it stays the
		// table everywhere else (a whole-table shift, Ifrit 0.8.3, carried the error at 'now' to deflections far from it).
		public bool nodeOn;

		public int nodeK;

		public float nodeC;

		public Vector3 nodeD;

		public void SetLiveNode(float c, Vector3 live)
		{
			nodeOn = false;
			if (N < 2)
			{
				return;
			}
			float u = (c - min) / Step;
			if (u <= 0f || u >= (float)(N - 1))
			{
				return;
			}
			Vector3 at = MAt(c);
			nodeK = (int)u;
			nodeC = c;
			nodeD = new Vector3(live.x - at.x, 0f, live.z - at.z);
			nodeOn = true;
		}

		// F-22E 3.0.4 (EstimatorJob): the worker's copy of this effector. Same concrete type (the allocator and the estimator test
		// 'is TvcEffector' / 'is SurfaceEffector' and read SurfaceEffector.kind, readonly and carried by the clone), its own tables.
		internal Effector ProbeClone()
		{
			Effector c = (Effector)MemberwiseClone();
			c.grid = null;
			c.M = null;
			c.yTrue = null;
			c.partner = null;
			return c;
		}

		// every Effector field by value (the tables copied into the clone's own arrays); partner is re-pointed by the caller
		internal void ProbeSyncFrom(Effector s)
		{
			name = s.name;
			active = s.active;
			min = s.min;
			max = s.max;
			now = s.now;
			cmd = s.cmd;
			cmdOut = s.cmdOut;
			cmdLag = s.cmdLag;
			outTraj = s.outTraj;
			rate = s.rate;
			reachTau = s.reachTau;
			twoHorizon = s.twoHorizon;
			mu = s.mu;
			lam = s.lam;
			lo = s.lo;
			hi = s.hi;
			pairSign = s.pairSign;
			symCost = s.symCost;
			symTarget = s.symTarget;
			regNorm = s.regNorm;
			antiCost = s.antiCost;
			anchor = s.anchor;
			band = s.band;
			anchorK = s.anchorK;
			fOn = s.fOn;
			fA0 = s.fA0;
			fSl = s.fSl;
			fSt = s.fSt;
			fCommit = s.fCommit;
			N = s.N;
			if (s.grid == null)
			{
				grid = null;
			}
			else
			{
				if (grid == null || grid.Length != s.grid.Length)
				{
					grid = new float[s.grid.Length];
				}
				System.Array.Copy(s.grid, grid, s.grid.Length);
			}
			if (s.M == null)
			{
				M = null;
			}
			else
			{
				if (M == null || M.Length != s.M.Length)
				{
					M = new Vector3[s.M.Length];
				}
				System.Array.Copy(s.M, M, s.M.Length);
			}
			Mnow = s.Mnow;
			if (s.yTrue == null)
			{
				yTrue = null;
			}
			else
			{
				if (yTrue == null || yTrue.Length != s.yTrue.Length || ReferenceEquals(yTrue, s.yTrue))
				{
					yTrue = new float[s.yTrue.Length];
				}
				System.Array.Copy(s.yTrue, yTrue, s.yTrue.Length);
			}
			rollGroup = s.rollGroup;
			pitchGroup = s.pitchGroup;
			nodeOn = s.nodeOn;
			nodeK = s.nodeK;
			nodeC = s.nodeC;
			nodeD = s.nodeD;
		}

		public abstract void Evaluate(ref EvalContext ctx);

		protected static Vector3 ToAero(Quaternion rootInv, Vector3 worldMoment)
		{
			Vector3 vector = rootInv * worldMoment;
			return new Vector3(0f - vector.z, 0f - vector.x, vector.y);
		}
	}
}
