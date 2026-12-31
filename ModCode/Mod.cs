using System;
using GSGE;
using GSGE.Code.Players;
using GSGE.Code.Things;
using Microsoft.Xna.Framework;

namespace BastionAP
{
	// Where the mod starts inside the game: it switches each feature on, then runs the regular tasks while the game is running.
	internal static class Mod
	{
		private static DateTime nextTick = DateTime.MinValue;

		public static void Apply()
		{
			// These come first, as the features rely on them.
			// Get hold of the private parts of Bastion that are shared between features.
			Game.Load();
			// Load all of our own injected data, e.g. what AP items/locations exist and their IDs.
			ApData.Load();
			// Register some helper code to interact with Bastion's own save data.
			SaveLink.Apply();
			
			// Hijack game handling of item pickups to send AP locations instead of receiving vanilla items. 
			Pickups.Apply();
			// Hijack game display of pickups that are AP locations to show an AP icon, and drop the game's own pickup pop-up.
			PickupLooks.Apply();
			// Hijack map handling on load and completion, to expose the current map to other classes, and send level completion AP locations. 
			Maps.Apply();
			// Hijack the Skyway overworld map creation, to ensure levels are reachable based on AP items only, and repeatable.
			LevelAccess.Apply();
			// Hijack various scripts or behaviours about the Tazal Terminals, to make it behave like any other level.
			TazalTerminals.Apply();
			// Hijack level-completion behaviour of Langston River to return to the Bastion instead of going straight to Prosper's Bluff. 
			LangstonRiver.Apply();
			// Hijack new game behaviour to start in the Bastion, not the tutorial.
			BastionStart.Apply();
			// Hijack game handling that normally awards two skills whenever the Arsenal is opened, and hijack any behaviour that would allow you to Roll before receiving the relevant item.
			WeaponRules.Apply();
			// Hijack the level scripts for the Bastion level, to ensure the Skyway is always available, the Dream portals spawn if you have the relevant memento, and that certain vanilla rewards are skipped. 
			BastionScripts.Apply();
			// Disable various tutorial-esque notifications and warnings to help speed up the game. 
			DisableTutorials.Apply();
			// Hijack game handling that normally unlocks Buildings, and ensure it only happens on receipt of relevant AP items. 
			Buildings.Apply();
			// Hijack game handling that normally unlocks Upgrades (Spirits and Idols), and ensure it only happens on receipt of relevant AP items. 
			Upgrades.Apply();
			// Hijack the game behaviour around the Monument/Foundations - track Cores and Shards separately, allow Buildings to be built even if an upgrade is pending, etc.
			Monument.Apply();
			// Hijack game handling around endgame conversations (to remove certain requirements) and to detect game completion (to report to AP).
			Goal.Apply();
			// Hijack various parts of shop behaviour - insert our stuff, remove vanilla stuff.
			Shop.Apply();
			// Hijack game handling of conversations to inject our own bonus one that supplies starting items.
			StartingItems.Apply();
			// Trim the Story menu to only offer continuing or starting an Archipelago run.
			Menu.Apply();
			// Add the Archipelago Mod menu to the main menu and the pause menu.
			ModMenu.Apply();
			// Draw pop-up messages over the game.
			Notifications.Apply();

			// Hijack the game's normal update every tick, and once its own code finishes, run our own constant code.
			Game.Patch(Game.Method(typeof(App), "Update"), typeof(Mod), postfix: nameof(OnUpdate));
			Log.Write("Game hooks installed.");
		}

		// Runs on the game thread after every frame. __0 is the game's clock.
		private static void OnUpdate(GameTime __0)
		{
			// Every frame, so that a save just loaded or started matches the No-Sweat setting before anything can happen in it.
			Log.Guard("Applying No-Sweat", NoSweat.Update);

			// While a package is loading, keep it moving every frame.
			if (Packages.Busy)
			{
				// Act on what was waiting for it straight away.
				if (Packages.Continue(__0)) nextTick = DateTime.MinValue;
				return;
			}

			DateTime now = DateTime.UtcNow;
			// Return early if it hasn't been a second yet since the last time.
			if (now < nextTick) return;
			nextTick = now.AddSeconds(1);
			// Else, call the EverySecond method.
			Log.Guard("Update", EverySecond);
		}

		// Each task that runs constantly is guarded separately, so that one failing does not stop the rest of EverySecond from running.
		private static void EverySecond()
		{
			Log.Guard("Listing new items", Items.LogNew);

			// Give a new map a few seconds to settle before changing anything.
			if (!Maps.Settled) return;

			// Proving Grounds and the Tazal Terminals lend a loadout, so leave it alone until the player is out. Items received meanwhile are given afterwards. Still check the Milestones anyway during this part.
			if (Loadout.Lends(Maps.Current))
			{
				Log.Guard("Checking milestones", Milestones.Update);
				return;
			}
	
			// Don't do anything on screens without a player, like the main menu.
			PlayerUnit unit = PlayerManager.getFirstPlayerUnit();
			if (unit == null) return;

			Log.Guard("Linking the save", ApClient.SyncSave);
			// Parse the save data and look for any reached Milestones (sending locations if they've been cleared). 
			Log.Guard("Checking milestones", Milestones.Update);
			// Get a copy of the list of received AP Items, maintained by the ApClient code. 
			long[] received = ApClient.ReceivedItems();

			// Restore loadouts when returning from a Proving Ground.
			// The "restored" is false until the loadout from before a Proving Ground is back, to prevent us from storing the interim loadout during a challenge.
			bool restored = false;
			Log.Guard("Restoring the loadout", () => restored = Loadout.Restore(unit));

			// Confiscate weapons that the player has but shouldn't, i.e. borrowed weapons for Proving Grounds. 
			// Only fires in the Bastion, so that a level which hands out a weapon still works for the duration of that level.
			if (Maps.Current == Maps.Bastion)
				Log.Guard("Taking back weapons", () => WeaponRules.TakeBackUnreceived(unit, received));
			
			// Update the counts and state of the Monument pieces (Cores and Shards).
			Log.Guard("Updating the Monument", () => Monument.Update(received));
			// Iterate through received items and attempt to award them to the player.
			Log.Guard("Giving items", () => Items.Give(unit, received));
			// Enforce an unlock of Health Tonics (rather than waiting on finding one to unlock them, which is the normal tutorial behaviour).
			Log.Guard("Equipping Health Tonics", () => Items.GivePotion(unit));

			// If a loadout's been restored, then we're back to normal behaviour, so store the current loadout (in case we later visit a Proving Ground).
			if (restored) Log.Guard("Remembering the loadout", () => Loadout.Remember(unit));
		}
	}
}
