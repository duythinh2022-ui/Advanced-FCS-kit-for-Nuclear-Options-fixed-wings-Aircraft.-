using System.Collections.Generic;

namespace F35C_LightningII.FCS
{
	// F-35C 0.1.0: the F-35C mod's part names (the FS-20 Vortex's, which the mod keeps) to the names the airframe model's rules
	// are written for (the Raptor's: BodyLift / LiftShape / StallStagger families, camber hosts, slat hosts). Each F-35C part
	// carries one element of the model (F35CAirframeData.Parts: which, its area and where it acts). A name that is not an F-35C
	// part's comes back as it is, so the bench (whose airframe file already uses the model's names) reads through unchanged.
	internal static class Names
	{
		public const string Root = "Aryx_KingRaptor";

		private static readonly Dictionary<string, string> map = new Dictionary<string, string>();

		public static void Set(string part, string canon)
		{
			map[part] = canon;
			map[part + "(Clone)"] = canon;
		}

		public static string Canon(string raw)
		{
			if (raw != null && map.Count > 0 && map.TryGetValue(raw, out string c))
			{
				return c;
			}
			return raw;
		}
	}
}
