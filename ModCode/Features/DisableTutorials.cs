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
		}
		
		// When notification would be called by displayInfoPanelOnce: don't. 
		// Return __result as false for the game's original method, which means 'already seen', so it doesn't re-fire. 
		private static bool Skipped(ref bool __result)
		{
			__result = false;
			return false;
		}
	}
}
