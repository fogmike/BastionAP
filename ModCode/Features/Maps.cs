using System;
using System.Collections.Generic;
using GSGE;
using static GSGE.ProgressManager;

namespace BastionAP
{
	// Follows which map is being played, and sends the locations for finishing a level.
	internal static class Maps
	{
		// Checking if we're on the Bastion map is explicitly used in a few other places, so define it more helpfully.
		public const string Bastion = "ProtoTown03";

		private static DateTime started = DateTime.MaxValue;

		// The level last quit without finishing, until another map starts.
		private static Map abandoned;

		// The game's name for the current map, or "" before the first one. Other code will often check Maps.Current. 
		public static string Current { get; private set; }

		// Helper property that resolves to true once a map has been running long enough to be safe to change.
		public static bool Settled
		{
			get { return started != DateTime.MaxValue && DateTime.UtcNow >= started.AddSeconds(3); }
		}

		public static void Apply()
		{
			Current = "";
			// When the game loads a map it calls 'onWorldBegin', and we then call some additional code of our own (e.g. to store which map was loaded). 
			Game.Patch(Game.Method(typeof(Map), nameof(Map.onWorldBegin)), typeof(Maps), postfix: nameof(OnBegin));
			// Similarly, the 'complete' method is called when a map is finished, so we hook in extra code here too to do things like send locations on level completion. 
			Game.Patch(Game.Method(typeof(Map), nameof(Map.complete)), typeof(Maps), postfix: nameof(OnComplete));
			// And finally the 'wipeProgress' method is only called on quitting, restarting, or dying, so we can use this to detect that a level was exited for the 'wrong' reasons.
			Game.Patch(Game.Method(typeof(Map), nameof(Map.wipeProgress)), typeof(Maps), postfix: nameof(OnAbandoned));
		}
		
		// When a map is loaded, register which map it is under Current for other code to reference, as well as certain resets for other code. 
		private static void OnBegin(Map __instance)
		{
			Log.Guard("Map tracking", () =>
			{
				Current = __instance.getName();
				abandoned = null;
				started = DateTime.UtcNow;
				Log.Write("Map started: " + Current);

				Packages.Forget();
				// Clear the Skipped list in Items, for a one-off(-per-map) reattempt for robustness. 
				Items.RetryFailed();
				Loadout.OnMapBegin(Current);
				TazalTerminals.OnMapBegin(__instance);
			});
		}
		
		// Record a level that was abandoned. 
		private static void OnAbandoned(Map __instance)
		{
			abandoned = __instance;
		}
		
		// When a map is completed, double check it was completed properly, and then send Archipelago locations for it. Note that for level completion, multiple IDs are sent for one action. 
		private static void OnComplete(Map __instance)
		{
			Log.Guard("Level completion check", () =>
			{
				string map = __instance.getName();
				// Exiting from the main menu "completes" a level that was quit earlier, so we check it wasn't actually abandoned. 
				if (ReferenceEquals(__instance, abandoned))
				{
					Log.Write("Ignored completion of a level that was prematurely quit: " + map);
					return;
				}

				List<long> ids;
				// Retrieve the Archipelago location IDs associated with the level completion. 
				if (!ApData.TryGetLevel(map, out ids)) return;
				// Jawson's Bog is left once halfway through, for its middle section, so we double check the game's own progress monitoring to confirm if this was the 'true' completion, and return early if not. 
				if (map == "Scenes02" && !ProgressManager.hasFlag(FlagSet.GLOBAL_SCRIPTS, "FlagGlobalCompleteScenes02")) return;

				Log.Write("Level completed: " + map + " (IDs: " + string.Join(", ", ids) + ")");
				// Record the locations as done. 
				foreach (long id in ids) ApClient.SendLocation(id);
			});
		}
	}
}
