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
			// Pretend we've already finished the game more than once, so that end credits don't lead to the New Game Plus info screen. 
			Game.Patch(Game.Method(typeof(EndCreditsScreen), "closeScreen"), typeof(DisableTutorials), prefix: nameof(OverrideGameCompletionsCounter));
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
		
		// If this value == 1, the game shows the NG+ info screen after the credits.
		// At the point this is run, if this is the first completion, it will have just reached 1, and we then jump it to 2 before it loads the next screen.
		// If it's a later completion, we force it to 2, but we're not expecting multiple completions in one AP save, and the value isn't used for anything else that impacts us. 
		private static void OverrideGameCompletionsCounter()
		{
			ProgressManager.setCounter(ProgressManager.CounterSet.GENERAL, ProgressManager.STORY_MODE_COMPLETIONS, 2);
		}
	}
}
