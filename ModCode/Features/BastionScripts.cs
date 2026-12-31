using System;
using System.Collections.Generic;
using System.Linq;
using GSGE;

namespace BastionAP
{
	// Adjusts the Bastion's level script as the game reads it. No game content files on disk are changed (to allow clean uninstallation of the mod without affecting the vanilla game).
	internal static class BastionScripts
	{
		// Only the Bastion's script contains this line, so use it as an identifier.
		private const string Marker = "AddToGroup VarOvermap 10627";

		// List the things we want to remove from the script entirely. 
		private static readonly string[] Removals =
		{
			// Things that switch the Skyway off (carrying a Core, or having to build) - we want it to always be open. 
			"UseableOff VarOvermap",
			"PlotWorld_Inactive VarOvermap",
			"UseableOff VarPortal",
			// Free skills, as these are instead now Archipelago items.
			"Unlock PlayerFullDeflection",
			"Unlock PlayerAreaRoot",
			"Unlock SummonPortalTurret",
			// Building plans, as these are instead now Archipelago items.
			"LootSeed WeaponRack",
			"LootSeed UpgradeRack",
			"LootSeed WeaponStore",
			"LootSeed QuestProgressStructure",
			"LootSeed ItemPurchaseStructure",
			"LootSeed EnemyUpgradeStructure",
			// We have Monument.cs count Cores itself, so that Shards are not counted with them.
			"IncrementGlobalCounter NumGlobalCoresBanked",
			// Idols going on sale in the Lost-and-Found - those slots are used in AP as locations instead.
			"IncrementCounter STORE_UPGRADES Enemy_",
			// The Dream mementos (Pipe and Stockpot are the two handled by this script), as these are instead now Archipelago items. 
			"LootSeed Onslaught",
			// Don't show various tutorial-esque hints.
			"Hint_NewTonics",
			"Hint_NewUpgrades",
			"Hint_NewItems",
			"Hint_NewIdols",
			"Hint_NewVigils",
			"Hint_ArsenalUpgrade",
			"Hint_MirrorShield",
			"Hint_UseForgeForWeapons",
			"NumGlobalSkywayHint",
			"NumGlobalSkywayStructureHint",
			"NumGlobalSkywayShardsHint",
			"Hint_ArsenalReminder",
			"Hint_UpgradeStructures",
		};

		// List the things we want to add to the script. 
		// These are all about activating the Skyway on any visit, so that it's always available. 
		// 10627 is the Skyway; 10704 appears to be scenery that drops in alongside it.
		private static readonly string[] Additions =
		{
			"OnLoad Activate 10627 ; DelaySeconds = 1.0",
			"OnLoad Activate 10704 ; DelaySeconds = 1.0",
			"OnLoad UseableOn VarOvermap ; DelaySeconds = 2.5",
			"OnLoad PlayAnimation PlotWorld_Active VarOvermap ; DelaySeconds = 2.5",
		};

		public static void Apply()
		{
			// Harmony patch at the point of the game's own code where it's about to read the level scripts, where we jump in first.
			Game.Patch(Game.Method(typeof(ScriptManager), nameof(ScriptManager.parseScripts)), typeof(BastionScripts),
				prefix: nameof(BeforeParse));
		}

		// __0 is the argument the game is using, which is the list of script lines about to be parsed.
		private static void BeforeParse(ref List<string> __0)
		{
			try
			{
				// Don't interfere if it's not the Bastion level script we're reading. 
				if (!__0.Any(line => line.Contains(Marker))) return;

				List<string> edited = __0
					// Grab all lines except ones we don't want, and use that as the starting script. 
					.Where(line => !Removals.Any(text => line.Contains(text)))
					.ToList();
				Log.Write("Bastion script: removed " + (__0.Count - edited.Count) + " lines.");
				// Update the script lines that govern if the Dream portals are open or not.
				GatePortals(edited);
				// Add the script additions we've already defined. 
				edited.AddRange(Additions);
				// Update the script that the game's code is about to read, and let it then get on with parsing our newly modified version.
				__0 = edited;
			}
			catch (Exception ex)
			{
				Log.Write("Bastion script changes FAILED: " + ex);
			}
		}

		// List each Dream's portal, and the code_name of the memento that opens it.
		private static readonly string[,] Portals =
		{
			{ "VarPortal01", "Onslaught01_Item" },
			{ "VarPortal02", "Onslaught02_Item" },
			{ "VarPortal03", "Onslaught03_Item" },
			{ "VarPortal04", "Warpstone_Onslaught04" },
		};

		// The game opens each portal when a particular level is completed. Replace that condition so that holding the relevant memento is all that matters. Takes effect on entering the Bastion.
		private static void GatePortals(List<string> lines)
		{
			var held = new HashSet<string>(
				ApData.Known(ApClient.ReceivedItems()).Select(item => item.CodeName));
			
			// Go through the list of Dream portals. 
			for (int portal = 0; portal < Portals.GetLength(0); portal++)
			{
				string name = Portals[portal, 0];
				// Check if the portal should be open, based on received items. 
				bool open = held.Contains(Portals[portal, 1]);

				// Find the line that activates the portal, then use that to find the condition above its block, and record which line of the script that is. 
				int line = lines.FindIndex(l => l.Trim().StartsWith("Activate " + name + " "));
				while (line > 0 && !lines[line].Trim().StartsWith("{")) line--;
				line--;
				
				// Complain if we can't identify a correct-looking condition. 
				if (line < 0 || !lines[line].Trim().StartsWith("OnLoad"))
				{
					Log.Write("Bastion script: could not find the condition for " + name);
					continue;
				}

				// Replace the conditional line with one of our own devising, referencing a flag such as "AP_Closed_VarPortal01". 
				// The flags are never set by any of our code. Instead, the non-existence of a flag matching "RequiredFlag" is effectively a forced-false (so the portal is never opened), while the non-existence of a flag matching "RequiredFalseFlag" is effectively a forced-true (and the portal is opened).
				// Each line must differ, as the game records which scripts have fired by their text, so use the portal name to distinguish.
				lines[line] = open
					? "OnLoad ; RequiredFalseFlag = AP_Closed_" + name + " ; SaveStatus = true"
					: "OnLoad ; RequiredFlag = AP_Open_" + name;
				if (open) Log.Write("Dream portal open: " + name);
			}
		}
	}
}
