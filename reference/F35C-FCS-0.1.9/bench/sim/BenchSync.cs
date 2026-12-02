using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using Aryx_F22E_StrikeRaptor.FCS;

// 27 Nov 2026 (bench recalibration): the game runs Plugin.SyncAirframe() at every spawn; it sets the law- and force-side numbers of
// the two-zone airframe and fin blanking on FcsController from the config. The Plugin stub has no SyncAirframe (its config entries
// have no stub fields), so before this every bench run that did not pass tools/tzf.env by hand ran the two-zone airframe's tables
// with StabOutFrac 0, SlatAftGain 0, FinBlankMin 1, CoupMeasFrac 0 ... — a different jet. This mirrors SyncAirframe line for line,
// reading Tom's values from tomcfg.cfg (the same file the stub is generated from). Name=value on the command line still wins.
static class BenchSync
{
    internal static void Apply()
    {
        var cfg = Load();
        float F(string k, float d) => cfg.TryGetValue(k, out var v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : d;
        bool B(string k, bool d) => cfg.TryGetValue(k, out var v) ? v.Equals("true", StringComparison.OrdinalIgnoreCase) : d;
        bool tz = Plugin.TwoZoneAirframe;
        bool fb = tz && Plugin.FinBlanking;
        FcsController.StabOutFrac = tz ? 0.5f : 0f;
        FcsController.SlatAftGain = tz ? Mathf.Clamp(F("TwoZoneSlatAftGain", 0.55f), 0f, 1.5f) : 0f;
        FcsController.SlatOverDroop = tz ? 15f : 0f;
        FcsController.SlatAftInSweep = tz;
        FcsController.CoupMeasFrac = tz ? Mathf.Clamp(F("TwoZoneRollReserve", 0.5f), 0f, 0.8f) : 0f;
        FcsController.CoupSplit = tz && B("TwoZoneStickSplit", true);
        FcsController.CoupArmMeasured = tz && B("TwoZoneArmRollCoupling", true);
        FcsController.TzOutClamp = tz && B("TwoZoneStabPeakClamp", true);
        FcsController.TzOutPitchMargin = B("TwoZoneStabClampPitchMargin", false);
        FcsController.TzOutPitchSlopeFrac = Mathf.Clamp(F("TwoZoneStabClampPitchSlope", 0.5f), 0f, 1f);
        FcsController.StabOutUpwash = Mathf.Clamp(F("TwoZoneStabUpwash", 0.24f), 0f, 0.6f);
        FcsController.StabOutPeak = Mathf.Clamp(F("TwoZoneStabOutStallAoA", 0f), 0f, 60f);
        FcsController.StabOutDip = Mathf.Clamp01(F("TwoZoneStabOutDip", 0.6f));
        FcsController.StabOutDipW = Mathf.Clamp(F("TwoZoneStabOutDipWidth", 8f), 1f, 40f);
        FcsController.StabOutRejoin = Mathf.Clamp(F("TwoZoneStabOutRejoin", 40f), 10f, 89f);
        FcsController.StabOutSlopeRef = Mathf.Clamp(F("TwoZoneStabOutSlopeRef", 0f), 0f, 0.6f);
        FcsController.StabSplitCost = Mathf.Clamp(F("StabSplitCost", 0.05f), 0f, 5f);
        FcsController.NoTvcCapIsLimit = B("NoTvcCapIsHardLimit", true);
        FcsController.PitchTrajAccK = Mathf.Clamp(F("PitchPlanAccelShare", 0.95f), 0.3f, 1.1f);
        FcsController.PlanFollowsJetRevOff = B("PlanFollowsJetOnlyWhenBraking", true);
        FcsController.AuthCapMarginQ = B("LowThrustCapMarginScalesWithQ", true);
        FcsController.AuthRateFullNet = B("AoARateLimitFullNoseDown", true);
        FcsController.BranchHoldT = Mathf.Clamp(F("StabBranchHold", 0.3f), 0f, 2f);
        FcsController.FinBlankMin = fb ? Mathf.Clamp(F("FinBlankMin", 0.5f), 0.1f, 1f) : 1f;
        FcsController.FinBlankAoA0 = Mathf.Clamp(F("FinBlankAoA0", 38f), 0f, 85f);
        FcsController.FinBlankAoA1 = Mathf.Clamp(F("FinBlankAoA1", 46f), 1f, 90f);
        FcsController.CapturePlanFresh = B("CapturePlanFresh", true);
        FcsController.PlanStabScale = Mathf.Clamp(F("CapturePlanStabStrength", 0.85f), 0.5f, 1.5f);
        FcsController.CoupUnmetNeed = B("RollYieldsPitchShortfall", true);
    }

    static Dictionary<string, string> Load()
    {
        var d = new Dictionary<string, string>();
        string p = Environment.GetEnvironmentVariable("BENCH_CFG");
        if (string.IsNullOrEmpty(p)) p = Path.Combine(AppContext.BaseDirectory, "..", "..", "f35c_bench.cfg");
        if (!File.Exists(p)) { Console.Error.WriteLine("# BenchSync: no " + p + " (defaults)"); return d; }
        foreach (var raw in File.ReadAllLines(p))
        {
            var l = raw.Trim();
            if (l.Length == 0 || l[0] == '#' || l[0] == '[') continue;
            int i = l.IndexOf('=');
            if (i > 0) d[l.Substring(0, i).Trim()] = l.Substring(i + 1).Trim();
        }
        return d;
    }
}
