using GSGE.Code.Players;

namespace BastionAP
{
	// Ensure that Building plans come only from Archipelago. 
	// Building plans are simply awarded to the player via one method, so put a blanket block on that in general (for buildings only), and override our own block when we actually want it.
	// (Contrast with Pickups, where we want a lot of animation/delete item from map/etc. code to still fire, and only override the actual award, so that code is more complicated.)
	internal static class Buildings
	{
		// Have a flag to mark whether we're actually deliberately giving the plans (from Archipelago item receipt).
		private static bool giving;

		public static void Apply()
		{
			// Hook into the game's code for picking up building plans, and run some of our own code first.
			Game.Patch(Game.Method(typeof(PlayerTechManager), nameof(PlayerTechManager.pickupSchematic)), typeof(Buildings), prefix: nameof(BeforePickUp));
		}

		// Helper function to actually award a Building, that can be called when we receive the relevant AP item.
		public static void Give(string codeName)
		{
			giving = true;
			try
			{
				PlayerTechManager.pickupSchematic(codeName);
			}
			finally
			{
				giving = false;
			}
		}

		// Returning false stops the game doing anything, therefore the plan isn't awarded. 
		// __0 is the plan's name.
		private static bool BeforePickUp(string __0)
		{
			// If we're allowing the building to be given, let the game's code run.
			if (giving) return true;
			// Or if it's not a building, let the game's code run. 
			if (!ApData.AnyItem(__0, item => item.Kind == ItemKind.Building))
				return true;

			Log.Write("Held back the game's own plans for " + __0);
			// Otherwise, exit without letting the game's code do anything. 
			return false;
		}
	}
}
