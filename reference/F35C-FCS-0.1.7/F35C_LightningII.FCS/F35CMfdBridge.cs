using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace F35C_LightningII.FCS
{
	// F-35C FCS 0.1.1 (Tom 30 Nov 23:15: "the cockpit MFD shows fuel tanks state, can you make it show fuel balancing as well").
	// The mod's fuel page (F35C.F35CMfdFuel) draws eight tank boxes, all at the jet's overall fill and each labelled with a
	// fixed share of the total. On a jet this FCS has taken, the boxes show the real tanks instead - each box one tank (the
	// aft box: the rear-fuselage tank and the two tail tanks), filled to that tank's own level, its figure the kg in it, its
	// frame cyan while the balancer is moving fuel into or out of it - and a line under the status box gives the balancer's
	// state and how far the whole-jet CG is from where the balancer holds it.
	// Everything of the mod's is found once by reflection through its own plugin entry (no type lookups by name across
	// assemblies, nothing in a per-frame path that can miss); any failure leaves the mod's own page as it is.
	internal static class F35CMfdBridge
	{
		private sealed class Pane
		{
			public Aircraft ac;
			public bool looked;
			public bool live;
			public readonly float[] frac = new float[8];
			public readonly bool[] moving = new bool[8];
			public TMP_Text bal;
			public float nextCg;
			public float cgLong, cgLat;
			public float fuelLevel = 1f;
		}

		// the mod's tank boxes (F35CMfdFuel.Tanks): x, y, w, h in the pane's own units
		private static readonly float[,] Box =
		{
			{ 152f, 102f, 80f, 44f }, { 124f, 154f, 64f, 52f }, { 196f, 154f, 64f, 52f }, { 72f, 214f, 46f, 96f },
			{ 266f, 214f, 46f, 96f }, { 124f, 214f, 64f, 96f }, { 196f, 214f, 64f, 96f }, { 152f, 322f, 80f, 46f }
		};

		// which box each of the F-35C's tanks is shown in, by the part that holds it
		private static readonly Dictionary<string, int> BoxOf = new Dictionary<string, int>
		{
			{ "F35C", 0 }, { "wingRoot_L", 1 }, { "wingRoot_R", 2 }, { "wing1a_L", 3 }, { "wing1a_R", 4 },
			{ "wing1b_L", 5 }, { "wing1b_R", 6 }, { "fuselage_R", 7 }, { "tail_L", 7 }, { "tail_R", 7 }
		};

		private static Type fuelType;
		private static FieldInfo fReadouts, fStatus, fLevel;
		private static Action<VertexHelper, float, float, float, float, Color> dRect;
		private static Action<VertexHelper, float, float, float, float, float, Color> dOutline;
		private static Action<VertexHelper, Vector2, Vector2, float, Color> dLine;
		private static Func<float, float, Vector2> dPt;
		private static Color cGreen, cGreenDim, cGreenBright, cTankBlue, cTankFrame, cAmber, cRed, cCyan, cYellow;
		private static readonly Dictionary<int, Pane> panes = new Dictionary<int, Pane>();
		private static readonly float[] mass = new float[8], cap = new float[8];
		private static bool failedOnce, warnedNoJet;
		private static Type mfdType;
		private static FieldInfo fMfdAircraft;

		public static void Install(Harmony h)
		{
			try
			{
				if (!Chainloader.PluginInfos.TryGetValue(F35CAirframe.ModGuid, out BepInEx.PluginInfo info) || info.Instance == null)
				{
					return;   // the mod is not installed: nothing to bridge
				}
				Assembly asm = info.Instance.GetType().Assembly;
				Type ft = asm.GetType("F35C.F35CMfdFuel");
				Type ui = asm.GetType("F35C.F35CMfdUi");
				if (ft == null || ui == null)
				{
					Plugin.Log.LogWarning("F-35C fuel page: the mod's fuel page was not found (a newer version of the mod?). Its own page stands.");
					return;
				}
				BindingFlags inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
				BindingFlags stat = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
				fReadouts = ft.GetField("tankReadouts", inst);
				fStatus = ft.GetField("statusTxt", inst);
				fLevel = ft.GetField("fuelLevel", inst);
				MethodInfo set = ft.GetMethod("SetTelemetry", inst);
				MethodInfo mesh = ft.GetMethod("OnPopulateMesh", inst, null, new Type[1] { typeof(VertexHelper) }, null);
				MethodInfo mRect = ui.GetMethod("Rect", stat, null, new Type[6] { typeof(VertexHelper), typeof(float), typeof(float), typeof(float), typeof(float), typeof(Color) }, null);
				MethodInfo mOut = ui.GetMethod("OutlineRect", stat, null, new Type[7] { typeof(VertexHelper), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(Color) }, null);
				MethodInfo mLine = ui.GetMethod("Line", stat, null, new Type[5] { typeof(VertexHelper), typeof(Vector2), typeof(Vector2), typeof(float), typeof(Color) }, null);
				MethodInfo mPt = ui.GetMethod("Pt", stat, null, new Type[2] { typeof(float), typeof(float) }, null);
				if (fReadouts == null || fStatus == null || fLevel == null || set == null || mesh == null || mRect == null || mOut == null || mLine == null || mPt == null)
				{
					Plugin.Log.LogWarning("F-35C fuel page: the mod's fuel page is not laid out as in 2.0.0. Its own page stands.");
					return;
				}
				dRect = (Action<VertexHelper, float, float, float, float, Color>)Delegate.CreateDelegate(typeof(Action<VertexHelper, float, float, float, float, Color>), mRect);
				dOutline = (Action<VertexHelper, float, float, float, float, float, Color>)Delegate.CreateDelegate(typeof(Action<VertexHelper, float, float, float, float, float, Color>), mOut);
				dLine = (Action<VertexHelper, Vector2, Vector2, float, Color>)Delegate.CreateDelegate(typeof(Action<VertexHelper, Vector2, Vector2, float, Color>), mLine);
				dPt = (Func<float, float, Vector2>)Delegate.CreateDelegate(typeof(Func<float, float, Vector2>), mPt);
				cGreen = Col(ui, "Green", new Color32(126, 224, 92, 255));
				cGreenDim = Col(ui, "GreenDim", new Color32(62, 118, 52, 255));
				cGreenBright = Col(ui, "GreenBright", new Color32(174, 255, 132, 255));
				cTankBlue = Col(ui, "TankBlue", new Color32(66, 98, 248, 255));
				cTankFrame = Col(ui, "TankFrame", new Color32(138, 174, 255, 255));
				cAmber = Col(ui, "Amber", new Color32(255, 194, 44, 255));
				cRed = Col(ui, "Red", new Color32(255, 62, 72, 255));
				cCyan = Col(ui, "Cyan", new Color32(84, 232, 255, 255));
				cYellow = Col(ui, "Yellow", new Color32(255, 236, 40, 255));
				mfdType = asm.GetType("F35C.F35CMfd");
				fMfdAircraft = (mfdType != null) ? mfdType.GetField("aircraft", inst) : null;
				fuelType = ft;
				h.Patch(set, null, new HarmonyMethod(typeof(F35CMfdBridge), "TelemetryPostfix"));
				h.Patch(mesh, new HarmonyMethod(typeof(F35CMfdBridge), "MeshPrefix"));
				Plugin.Log.LogInfo("Installed hook: F35CMfdFuel (the cockpit fuel page shows each tank and the fuel balancer)");
			}
			catch (Exception ex)
			{
				fuelType = null;
				Plugin.Log.LogError("F-35C fuel page: " + ex);
			}
		}

		private static Color Col(Type ui, string name, Color fallback)
		{
			try
			{
				FieldInfo f = ui.GetField(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				if (f != null && f.FieldType == typeof(Color))
				{
					return (Color)f.GetValue(null);
				}
			}
			catch (Exception)
			{
			}
			return fallback;
		}

		private static Pane Get(MaskableGraphic g)
		{
			int id = g.GetInstanceID();
			if (!panes.TryGetValue(id, out Pane p))
			{
				if (panes.Count > 16)
				{
					panes.Clear();
				}
				p = new Pane();
				panes[id] = p;
			}
			return p;
		}

		public static void TelemetryPostfix(MaskableGraphic __instance)
		{
			if (fuelType == null || __instance == null)
			{
				return;
			}
			try
			{
				Pane p = Get(__instance);
				if (!p.looked)
				{
					p.looked = true;
					p.ac = __instance.GetComponentInParent<Aircraft>();
					if ((UnityEngine.Object)(object)p.ac == null && mfdType != null && fMfdAircraft != null)
					{
						// the display is not under the jet: the mod's display script holds its aircraft
						Component mfd = __instance.GetComponentInParent(mfdType);
						p.ac = (mfd != null) ? (fMfdAircraft.GetValue(mfd) as Aircraft) : null;
					}
					if ((UnityEngine.Object)(object)p.ac == null && !warnedNoJet)
					{
						warnedNoJet = true;
						Plugin.Log.LogWarning("F-35C fuel page: the display's aircraft was not found; the mod's own page stands.");
					}
				}
				p.live = false;
				Aircraft a = p.ac;
				if ((UnityEngine.Object)(object)a == null || !F35CAirframe.Applied(a))
				{
					return;
				}
				if (!FuelBalance.Snapshot(a, out FuelTank[] tanks, out float[] target, out int n, out bool active))
				{
					return;
				}
				for (int i = 0; i < 8; i++)
				{
					mass[i] = 0f;
					cap[i] = 0f;
					p.moving[i] = false;
				}
				float moveSum = 0f;
				for (int k = 0; k < n; k++)
				{
					FuelTank t = tanks[k];
					UnitPart part = FuelBalance.PartOf(t);
					if (t == null || part == null)
					{
						continue;
					}
					string nm = ((Component)(object)part).gameObject == ((Component)(object)a).gameObject ? "F35C" : part.gameObject.name;
					if (nm.EndsWith("(Clone)", StringComparison.Ordinal))
					{
						nm = nm.Substring(0, nm.Length - 7);
					}
					if (!BoxOf.TryGetValue(nm, out int b))
					{
						continue;
					}
					float c = t.GetCapacity();
					mass[b] += t.fuelMass;
					cap[b] += c;
					float d = Mathf.Abs(Mathf.Clamp(target[k], 0f, c) - t.fuelMass);
					moveSum += d;
					if (active && d > Mathf.Max(2f, 0.004f * c))
					{
						p.moving[b] = true;
					}
				}
				TMP_Text[] ro = fReadouts.GetValue(__instance) as TMP_Text[];
				for (int i = 0; i < 8; i++)
				{
					p.frac[i] = (cap[i] > 1f) ? Mathf.Clamp01(mass[i] / cap[i]) : 0f;
					if (ro != null && i < ro.Length && ro[i] != null)
					{
						ro[i].SetText("{0:0}", mass[i]);
					}
				}
				p.fuelLevel = (float)fLevel.GetValue(__instance);
				// the whole-jet CG against the balancer's target, as the balancer's last solve had it
				if (FuelBalance.CgError(a, out float exR, out float ezF))
				{
					p.cgLong = ezF;
					p.cgLat = exR;
				}
				if (p.bal == null)
				{
					TMP_Text st = fStatus.GetValue(__instance) as TMP_Text;
					if (st != null)
					{
						GameObject go = UnityEngine.Object.Instantiate(st.gameObject, st.transform.parent);
						go.name = "FuelBalanceVal";
						RectTransform rt = go.GetComponent<RectTransform>();
						RectTransform src = st.GetComponent<RectTransform>();
						// 0.1.3 (Tom 1 Dec 01:51: the line ran past the page's divider): the status box's own width, two lines (state / offsets),
						// and the font shrinks to fit rather than spill (0.1.2 widened the box by 200 and kept one line)
						rt.sizeDelta = new Vector2(src.sizeDelta.x, src.sizeDelta.y * 2f);
						rt.anchoredPosition = src.anchoredPosition + new Vector2(0f, -36f - src.sizeDelta.y * 0.5f);
						p.bal = go.GetComponent<TMP_Text>();
						if (p.bal != null)
						{
							p.bal.enableWordWrapping = false;
							p.bal.enableAutoSizing = true;
							p.bal.fontSizeMax = st.fontSize * 0.86f;
							p.bal.fontSizeMin = st.fontSize * 0.45f;
							p.bal.fontSize = st.fontSize * 0.86f;
							p.bal.overflowMode = TextOverflowModes.Truncate;
						}
					}
				}
				if (p.bal != null)
				{
					bool moving = active && moveSum > 8f;
					// forward / aft and left / right of the balancer's target, in cm
					float lo = p.cgLong * 100f, la = p.cgLat * 100f;
					string where = ((Mathf.Abs(lo) < 0.05f) ? "0.0" : ((lo > 0f) ? "F" : "A") + Mathf.Abs(lo).ToString("0.0")) + "  " + ((Mathf.Abs(la) < 0.05f) ? "0.0" : ((la > 0f) ? "R" : "L") + Mathf.Abs(la).ToString("0.0"));
					p.bal.text = (!Plugin.FuelBalanceOn ? "CG BAL OFF" : (moving ? "CG BAL XFER" : "CG BAL HOLD")) + "\n" + where + " cm";
					// 0.1.3 (Tom 1 Dec 01:51): flashes yellow / green (2 Hz) while fuel is being transferred
					bool flashY = Mathf.Repeat(Time.unscaledTime * 2f, 1f) < 0.5f;
					p.bal.color = !Plugin.FuelBalanceOn ? cGreenDim : (moving ? (flashY ? cYellow : cGreenBright) : ((Mathf.Abs(lo) > 5f || Mathf.Abs(la) > 3f) ? cAmber : cGreenBright));
				}
				p.live = true;
			}
			catch (Exception ex)
			{
				Fail(ex);
			}
		}

		// the mod's own drawing with each box at its own tank's level
		public static bool MeshPrefix(MaskableGraphic __instance, VertexHelper __0)
		{
			if (fuelType == null || __instance == null || __0 == null)
			{
				return true;
			}
			Pane p;
			if (!panes.TryGetValue(__instance.GetInstanceID(), out p) || !p.live)
			{
				return true;
			}
			try
			{
				VertexHelper vh = __0;
				vh.Clear();
				dRect(vh, 381.5f, 0f, 2.5f, 528f, cGreen);
				dLine(vh, dPt(192f, 146f), dPt(192f, 322f), 2f, cGreenDim);
				dLine(vh, dPt(118f, 262f), dPt(266f, 262f), 2f, cGreenDim);
				Color fill = (p.fuelLevel <= 0.12f) ? cRed : ((p.fuelLevel <= 0.25f) ? cAmber : cTankBlue);
				Color frame = (p.fuelLevel <= 0.12f) ? cRed : ((p.fuelLevel <= 0.25f) ? cAmber : cTankFrame);
				Color back = new Color(0.05f, 0.08f, 0.16f, 0.85f);
				for (int i = 0; i < 8; i++)
				{
					float x = Box[i, 0], y = Box[i, 1], w = Box[i, 2], hh = Box[i, 3];
					dRect(vh, x, y, w, hh, back);
					float lvl = (hh - 4f) * p.frac[i];
					if (lvl > 0.5f)
					{
						dRect(vh, x + 2f, y + hh - 2f - lvl, w - 4f, lvl, fill);
					}
					dOutline(vh, x, y, w, hh, p.moving[i] ? 2.6f : 1.8f, p.moving[i] ? cCyan : frame);
				}
				dLine(vh, dPt(8f, 492f), dPt(376f, 492f), 1.5f, cGreenDim);
				return false;
			}
			catch (Exception ex)
			{
				Fail(ex);
				return true;
			}
		}

		private static void Fail(Exception ex)
		{
			if (!failedOnce)
			{
				failedOnce = true;
				Plugin.Log.LogError("F-35C fuel page (the mod's own page stands): " + ex);
			}
			fuelType = null;
		}
	}
}
