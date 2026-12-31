using GSGE;
using GSGE.Code.GUI;

namespace BastionAP
{
	// Disables various tutorial-esque popups. 
	// This has some overlap in function with disabling certain scripts in the Bastion, but those are handled in BastionScripts.
	internal static class DisableTutorials
	{
		public static void Apply()
		{
			// Various building one-off popups are fired using 'displayInfoPanelOnce' calls.
			// Nothing else calls this method other than the popups we want to disable, so we can skip it always. 
			Game.Patch(Game.Method(typeof(MenuScreen), "displayInfoPanelOnce"), typeof(DisableTutorials), prefix: nameof(Skipped));
			// When using certain buildings, there are warnings about leaving slots unfilled, but we might not have any items to fill them. 
			// These are all controlled by ConfigOptions.LoadoutWarnings being true, so we set it to false.
			// This is set by the game's ConfigOptions startup methods, so pick the last point of that code to then run ours after.
			Game.Patch(Game.Method(typeof(ConfigOptions), nameof(ConfigOptions.setShipOptions)), typeof(DisableTutorials), postfix: nameof(DisableLoadoutWarnings));
		}
		
		// When notification would be called by displayInfoPanelOnce: don't. 
		// Return __result as false for the game's original method, which means 'already seen', so it doesn't re-fire. 
		private static bool Skipped(ref bool __result)
		{
			__result = false;
			return false;
		}
		
		private static void DisableLoadoutWarnings()
		{
			ConfigOptions.LoadoutWarnings = false;
		}
	}
}
