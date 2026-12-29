using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace BastionAP
{
	// Keeps Cores and Shards apart. The game has one counter for both and picks each scene from the total number banked, so the choice is made here:
	//   Cores banked  = the script counter NumGlobalCoresBanked (only this class adds to it)
	//   Shards banked = everything banked, less the Cores
	// Both are part of the save, as is the number of upgraded buildings.
	internal static class Monument
	{
		// Keep a limit of the max number of cores/shards that do something, to handle potentially receiving too many, e.g. by server console commands or start inventory.
		private const int MaxCores = 7, MaxShards = 7;

		// List of Building names.
		private static readonly string[] Structures =
		{
			"WeaponRack", "UpgradeRack", "WeaponStore", "EnemyUpgradeStructure", "ItemPurchaseStructure", "QuestProgressStructure",
		};

		private static MethodInfo getPlant, isBuildPlot;
		private static PropertyInfo upgradeAvailable, interactData, spendGoalPiece;
		private static string onPlayer, banked;
		private static int coresReceived, shardsReceived;

		private enum Piece { None, Core, Shard }

		public static void Apply()
		{
			Type progress = Game.Find("GSGE.ProgressManager");
			// Name of the game's internal counter for whether the player is holding something that can be banked (is only ever 1 or 0 rather than a true count of how many pieces).
			onPlayer = (string)Game.Field(progress, "GOAL_PIECES_ON_PLAYER").GetValue(null);
			// Name of the game's internal counter for the total number of Cores/Shards used. 
			banked = (string)Game.Field(progress, "GOAL_PIECES_BANKED").GetValue(null);

			upgradeAvailable = Game.Property(Game.Find("GSGE.Code.Things.GeneratorManager"), "UpgradeAvailable");

			Type interact = Game.Find("GSGE.Code.Things.Interact");
			interactData = Game.Property(interact, "Data");
			spendGoalPiece = Game.Property(interactData.PropertyType, "SpendGoalPiece");

			Type generator = Game.Find("GSGE.Code.Things.Generator");
			getPlant = Game.Method(generator, "getPlant");
			isBuildPlot = Game.Method(generator, "isBuildPlot");

			// Patch the game's general Use method - which is every interaction ever, but our code contains a check it's the Monument.
			Game.Patch(Game.Method(interact, "use"), typeof(Monument), prefix: nameof(BeforeUse), postfix: nameof(AfterUse));
			// Identify only the Generator's own onUsed, not one it inherits.
			MethodInfo plotUsed = AccessTools.DeclaredMethod(generator, "onUsed");
			if (plotUsed == null) throw new MissingMethodException(generator.FullName, "onUsed");
			// Patch the specific onUsed method, which covers using an empty foundation for a building.
			Game.Patch(plotUsed, typeof(Monument), prefix: nameof(BeforePlotUsed), finalizer: nameof(AfterPlotUsed));
		}

		// Called about once a second.
		public static void Update(long[] received)
		{
			coresReceived = CountOf(received, "MonumentPiece");
			shardsReceived = CountOf(received, "MonumentPiece_Upgrade");
			Refresh();
		}

		private static int CountOf(long[] received, string codeName)
		{
			return ApData.Known(received).Count(item => item.CodeName == codeName);
		}

		// Method that tells the game whether there is something to put in the Monument, and whether a building is waiting to be upgraded.
		private static void Refresh()
		{
			int carried = NextPiece() == Piece.None ? 0 : 1;
			if (Game.Counter("GENERAL", onPlayer) != carried)
				Game.SetCounter("GENERAL", onPlayer, carried);

			upgradeAvailable.SetValue(null, Math.Min(ShardsBanked(), Structures.Length) > Ranked(2), null);
		}

		// Helper method to return what piece, if any, is available to put into the Monument.
		private static Piece NextPiece()
		{
			int cores = CoresBanked(), shards = ShardsBanked(), upgraded = Ranked(2);
			
			// If the number of Cores received (within the cap) exceeds the number of Cores used, then allow putting a Core into the monument. 
			// This runs first - if both Cores and Shards are available, the next usable piece is a Core. 
			if (cores < Math.Min(coresReceived, MaxCores)) return Piece.Core;
			
			// Otherwise, if there's no unbanked Shards (within the cap), then nothing is usable.
			if (shards >= Math.Min(shardsReceived, MaxShards)) return Piece.None;

			// Otherwise, we have Shards to spend, but...
			// The last Shard starts the ending, so it needs all seven Cores first. Therefore don't allow placement of the final Shard if insufficient Cores have been used.
			if (shards == MaxShards - 1) return cores >= MaxCores ? Piece.Shard : Piece.None;

			// Otherwise, the Shard is usable provided there isn't already a pending building upgrade from a previous Shard, and that there is a constructed building that can be upgraded.
			return shards <= upgraded && Ranked(1) > upgraded ? Piece.Shard : Piece.None;
		}

		// Before putting a piece into the Monument, identify what it should be. 
		// The game's 'use' here is just going to spend the item, not actually trigger much else yet, so it's correct to always let the vanilla method fire.
		private static void BeforeUse(object __instance, out Piece __state)
		{
			__state = Piece.None;
			try
			{
				object data = interactData.GetValue(__instance, null);
				// Check that this is indeed a Monument use, and that it's about to spend a core/shard.
				if ((bool)spendGoalPiece.GetValue(data, null)) __state = NextPiece();
			}
			catch (Exception ex)
			{
				Log.Write("Monument check FAILED: " + ex);
			}
		}

		// The game has now added one to its total. Play the matching scene.
		// We have to separate Cores/Shards, because the vanilla game doesn't.
		private static void AfterUse(Piece __state)
		{
			if (__state == Piece.None) return;
			try
			{
				if (__state == Piece.Core)
				{
					// The script watches this counter and opens the next foundation.
					Game.ChangeCounter("GLOBAL_SCRIPTS", "NumGlobalCoresBanked", 1);
					Log.Write("Core banked: " + CoresBanked());
				}
				else
				{
					// Shard scenes are numbered 8 to 14 in the script.
					int shard = ShardsBanked();
					Game.SetFlag("LOCAL_SCRIPTS", "BankSequence" + (7 + shard).ToString("00"));
					Log.Write("Shard banked: " + shard);
				}
				Refresh();
			}
			catch (Exception ex)
			{
				Log.Write("Monument banking FAILED: " + ex);
			}
		}

		// While an upgrade is waiting, the game originally ignores empty foundations. Let them be built on.
		private static void BeforePlotUsed(object __instance, out bool __state)
		{
			__state = false;
			try
			{
				if (!(bool)upgradeAvailable.GetValue(null, null)) return;
				if (!(bool)isBuildPlot.Invoke(__instance, null) || getPlant.Invoke(__instance, null) != null) return;

				upgradeAvailable.SetValue(null, false, null);
				__state = true;
			}
			catch (Exception ex)
			{
				Log.Write("Foundation check FAILED: " + ex);
			}
		}

		private static void AfterPlotUsed(bool __state)
		{
			if (__state) upgradeAvailable.SetValue(null, true, null);
		}
		
		// Helper methods to count the number of Cores and Shards banked.
		// Cores we count ourselves.
		public static int CoresBanked()
		{
			return Game.Counter("GLOBAL_SCRIPTS", "NumGlobalCoresBanked");
		}
		// Shards have to be calculated based on what the game thinks for the total, minus the number of them that we've tracked were cores.
		private static int ShardsBanked()
		{
			return Math.Max(0, Game.Counter("GENERAL", banked) - CoresBanked());
		}

		// Helper method to count how many buildings are at least this rank (1 = built, 2 = upgraded).
		private static int Ranked(int rank)
		{
			return Structures.Count(name => Game.Counter("STRUCTURE_RANKS", name) >= rank);
		}

	}
}
