using System.Linq;
using GSGE;
using static GSGE.ProgressManager;

namespace BastionAP
{
	// Ensure that Spirits and Idols only come from Archipelago. 
	// The game calls both "upgrades".
	internal static class Upgrades
	{
		// Have a flag to mark whether we're actually deliberately giving the upgrades (from Archipelago item receipt).
		private static bool giving;

		public static void Apply()
		{
			// Hook into a couple of the game's methods of updating internal state, and run our own code first. 
			Game.Patch(Game.Method(typeof(ProgressManager), nameof(ProgressManager.setFlag)), typeof(Upgrades), prefix: nameof(BeforeSetFlag));
			Game.Patch(Game.Method(typeof(ProgressManager), nameof(ProgressManager.changeCounter)), typeof(Upgrades), prefix: nameof(BeforeChangeCounter));
		}

		// Helper function to actually award an upgrade, that can be called when we receive the relevant AP item.
		public static void Give(string codeName)
		{
			giving = true;
			try
			{
				ProgressManager.setFlag(FlagSet.UPGRADES_UNLOCKED, codeName);
			}
			finally
			{
				giving = false;
			}
		}

		// Returning false stops the game doing anything, therefore the upgrade isn't awarded. 
		// __0 is the flag set, __1 the name.
		private static bool BeforeSetFlag(FlagSet __0, string __1)
		{
			// Allow the change if we a) want it to, b) it isn't an upgrade in the first place so isn't relevant to be blocked here, or c) is an upgrade, but one without a corresponding AP Item, and therefore should be unlocked in its vanilla way.
			if (giving || __0 != FlagSet.UPGRADES_UNLOCKED || !IsApUpgrade(__1)) return true;

			Log.Write("Held back the game's own unlock of " + __1);
			// Otherwise, block the code from running. 
			return false;
		}

		// Stop upgrades going on sale in the Lost-and-Found, where buying one would waste Fragments and unlock nothing (because of the above block). 
		// __2 is the change in stock.
		private static bool BeforeChangeCounter(CounterSet __0, string __1, int __2)
		{
			return !(__2 > 0 && __0 == CounterSet.STORE_UPGRADES && IsApUpgrade(__1));
		}

		// Helper method that returns true if this Spirit or Idol is one that Archipelago gives, i.e. has a corresponding Item.
		private static bool IsApUpgrade(string codeName)
		{
			return ApData.AnyItem(codeName, item => item.IsSpiritOrIdol);
		}
	}
}
