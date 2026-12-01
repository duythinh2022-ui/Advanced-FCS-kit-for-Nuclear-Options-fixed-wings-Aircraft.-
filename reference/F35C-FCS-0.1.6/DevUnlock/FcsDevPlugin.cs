using BepInEx;

namespace F35C_LightningII.FCS.Dev
{
	// The dev/debug unlock for the F-35C Lightning II FCS: an empty plugin. While it is loaded, every setting other than
	// the player ones is bound to this plugin's config file (F35C_LightningII.FCS.Dev.cfg) and shows in the
	// ConfigurationManager under it; without it those settings are held at the F-35C defaults in memory.
	[BepInPlugin("F35C_LightningII.FCS.Dev", "F-35C Lightning II FCS - Dev/Debug settings", "0.1.6")]
	public class FcsDevPlugin : BaseUnityPlugin
	{
		private void Awake()
		{
			base.Logger.LogInfo("F-35C FCS dev/debug settings unlocked.");
		}
	}
}
