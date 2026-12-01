using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx.Configuration;

namespace F35C_LightningII.FCS
{
	// F-35C FCS 0.1.0: the settings this FCS was benched with (f35c_bench.cfg: the F-22E FCS 5.5.2 settings in use on the
	// development machine, with the F-35C's own changes), embedded as F35C_Defaults.cfg and laid over the bound defaults
	// and the inherited F-22E migrations. The code's Bind defaults are the F-22E FCS's of each key's first version; the
	// values a fresh F-22E install ends up with come from its migration steps, and the ones the F-35C was tuned on are
	// neither. Applied once to a new player file, once to a new (or older-revision) dev file, and on every start to the
	// in-memory dev settings when the dev unlock is not installed. A key the table does not name keeps its bound default.
	internal static class F35CDefaults
	{
		// 2 (0.1.1): flaperon travel 30, ground aero-brake flaperons 30, high-AoA drag relief 0.10
		// 3 (0.1.3): two-zone stab outboard curve (whole-stab stall 15 deg), outboard upwash 0.3125
		public const int Revision = 3;

		private static Dictionary<string, string> Load()
		{
			Dictionary<string, string> t = new Dictionary<string, string>();
			using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("F35C_Defaults.cfg"))
			{
				if (s == null)
				{
					return t;
				}
				using (StreamReader r = new StreamReader(s))
				{
					string section = "";
					string line;
					while ((line = r.ReadLine()) != null)
					{
						line = line.Trim();
						if (line.Length == 0 || line[0] == '#')
						{
							continue;
						}
						if (line[0] == '[' && line[line.Length - 1] == ']')
						{
							section = line.Substring(1, line.Length - 2);
							continue;
						}
						int eq = line.IndexOf('=');
						if (eq > 0)
						{
							t[section + "\n" + line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
						}
					}
				}
			}
			return t;
		}

		private static int Lay(ConfigFile f, Dictionary<string, string> t)
		{
			if (f == null)
			{
				return 0;
			}
			bool save = f.SaveOnConfigSet;
			f.SaveOnConfigSet = false;
			int n = 0;
			try
			{
				foreach (ConfigDefinition d in new List<ConfigDefinition>(f.Keys))
				{
					if (d.Key == "F35CDefaultsRevision" || !t.TryGetValue(d.Section + "\n" + d.Key, out string v))
					{
						continue;
					}
					try
					{
						ConfigEntryBase e = f[d];
						if (e.GetSerializedValue() != v)
						{
							e.SetSerializedValue(v);
							n++;
						}
					}
					catch (Exception)
					{
					}
				}
			}
			finally
			{
				f.SaveOnConfigSet = save;
			}
			return n;
		}

		public static void Apply(ConfigFile cfg, ConfigFile dev, bool devUnlocked, bool cfgFresh, bool devFresh, ConfigEntry<int> rev)
		{
			try
			{
				bool doDev = !devUnlocked || devFresh || (rev != null && rev.Value < Revision);
				if (!cfgFresh && !doDev)
				{
					return;
				}
				Dictionary<string, string> t = Load();
				if (t.Count == 0)
				{
					Plugin.Log.LogError("F-35C FCS: the embedded default settings (F35C_Defaults.cfg) are missing - the inherited F-35C defaults are in use, which the F-35C was NOT tuned on.");
					return;
				}
				int nc = cfgFresh ? Lay(cfg, t) : 0;
				int nd = doDev ? Lay(dev, t) : 0;
				if (rev != null)
				{
					rev.Value = Revision;
				}
				if (cfgFresh)
				{
					cfg.Save();
				}
				if (devUnlocked && doDev)
				{
					dev.Save();
				}
				Plugin.Log.LogInfo($"F-35C FCS defaults (revision {Revision}, {t.Count} settings in the table): {nc} player and {nd} dev settings set to the benched values{(devUnlocked ? "" : " (dev settings held in memory: the dev unlock is not installed)")}.");
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("F-35C FCS defaults: " + ex);
			}
		}
	}
}
