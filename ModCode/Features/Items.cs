using System;
using System.Collections.Generic;
using System.Linq;
using GSGE;
using GSGE.Code.Combat;
using GSGE.Code.Players;
using GSGE.Code.Things;
using static GSGE.ProgressManager;

namespace BastionAP
{
	// Gives the player the items received.
	internal static class Items
	{
		// Maintain a set of items that failed or are not supported, so they are not tried every second.
		private static readonly HashSet<long> Skipped = new HashSet<long>();

		private static int logged;

		// On each new map load, which also covers loading a different save, reset the list of skipped items to allow for another try, in case of some instability. 
		public static void RetryFailed()
		{
			Skipped.Clear();
		}

		// Add "Received BLAH" to the log for each new item received. 
		// Wants a revisit to be more robust, but can save for when we do item notifications. Only affects logging so fine as is for now.
		public static void LogNew()
		{
			long[] received = ApClient.ReceivedItems();
			// A different save can have a shorter list.
			if (logged > received.Length) logged = 0;
			for (; logged < received.Length; logged++)
			{
				ApData.Item item;
				Log.Write("Received " + (ApData.Items.TryGetValue(received[logged], out item)
					? item.Name : "unknown item " + received[logged]));
			}
		}
		
		// The game only unlocks Health Tonics at the first one picked up, which is problematic behaviour when doing the levels out of order, so equip them from the start. A newly equipped flask already holds its starting tonics.
		public static void GivePotion(PlayerUnit unit)
		{
			if (unit.getEquippedWeapon(Weapon.SlotType.CONSUMABLE) != null || !Packages.Ready("HealthPotion")) return;

			unit.pickupWeapon("HealthPotion");
			Log.Write("Equipped Health Tonics.");
		}
		
		// How many copies of an item have been paid out is kept in the save, so that restarting the game does not give them again.
		// Note this is different to the number of copies of an item the player currently has - for example, if a player has received 2x Something Fancy, and receives a third, they should be given +1, regardless of if they still have the original two or if they've spent one/both.
		// First, a helper method to uniquely name the data in the save. 
		private static string PaidName(long id)
		{
			return "AP_Paid_" + id;
		}
		// Then, a method to calculate the difference between received items (from the server) and paid items (from the local save), i.e. what's left to give the player. 
		private static int Unpaid(long id, long[] received)
		{
			return received.Count(other => other == id) - Game.GetModCounter(PaidName(id));
		}
		// Finally, a method to update the local save data with the fact that more has been paid.
		private static void AddPaid(long id, int copies)
		{
			ProgressManager.changeCounter(CounterSet.GENERAL, PaidName(id), copies);
		}
		
		// Per received item (irrespective of count), attempt to handle, and add to the Skipped list if something goes wrong. 
		public static void Give(PlayerUnit unit, long[] received)
		{
			foreach (long id in received.Distinct())
			{
				ApData.Item item;
				// Don't attempt things on the Skipped list, or items sent with an ID we don't recognise; instead exit early. 
				if (Skipped.Contains(id) || !ApData.Items.TryGetValue(id, out item)) continue;

				try
				{
					Grant(unit, id, item, received);
				}
				catch (Exception ex)
				{
					// Something went wrong - add to the Skipped list.
					Skipped.Add(id);
					Log.Write("Grant FAILED for " + item.Name + ": " + ex);
				}
			}
		}

		// Actually handle what giving the item does in-game. 
		// Returning early means there is nothing to do, at least for now - in some cases, this is because animations haven't loaded. The item will then be re-attempted on the following call. 
		private static void Grant(PlayerUnit unit, long id, ApData.Item item, long[] received)
		{
			switch (item.Kind)
			{
				case ItemKind.Weapon:
				case ItemKind.Shield:
				case ItemKind.SecretSkill:
					// If already unlocked, do nothing. 
					if (ProgressManager.hasFlag(FlagSet.WEAPONS_UNLOCKED, item.CodeName)) return;
					// If the animations are not yet in memory, skip for now, and it'll be retried on a later tick.
					if (!Packages.Ready(item.CodeName)) return;
					// Otherwise, fire the game's own method for picking up a new piece of equipment. 
					unit.pickupWeaponLoot(item.CodeName);
					break;

				case ItemKind.UpgradeComponent:
				case ItemKind.Memento:
					// Work out how many still need paying. 
					int copies = Unpaid(id, received);
					// If that's none, we're done here. 
					if (copies <= 0) return;
					// Otherwise, as many times as needed, award one, and save the fact that we awarded one. 
					for (int i = 0; i < copies; i++)
					{
						PlayerTechManager.pickupSchematic(item.CodeName);
						AddPaid(id, 1);
					}
					break;

				case ItemKind.Money:
					// The code_name of the item (from apdata) this time is the number of Fragments.
					// Work out how many copies of this unique item still need paying. 
					int owed = Unpaid(id, received);
					// If that's none, we're done here.
					if (owed <= 0) return;
					// Then pay, per unpaid copy, the right amount of fragments. E.g. two unpaid copies of '100 Fragments' = 200 fragments to pay. 
					ProgressManager.changeCounter(CounterSet.GENERAL, "MONEY", owed * int.Parse(item.CodeName));
					// Record the fact that we paid X amounts of that item, e.g. two copies of '100 Fragments'.
					AddPaid(id, owed);
					break;

				case ItemKind.Spirit:
				case ItemKind.Idol:
					// If already unlocked, do nothing. 
					if (ProgressManager.hasFlag(FlagSet.UPGRADES_UNLOCKED, item.CodeName)) return;
					// Otherwise, fire our own method for picking up a new spirit/idol item. 
					Upgrades.Give(item.CodeName);
					break;

				case ItemKind.Building:
					// The found flag stays set after building, so plans are given once per save. If already obtained, do nothing. 
					if (ProgressManager.hasFlag(FlagSet.SEEDS_FOUND, item.CodeName)) return;
					// Otherwise, fire our own method for picking up a new building. 
					Buildings.Give(item.CodeName);
					break;

				case ItemKind.Roll:
					// A new character has no move equipped until the game rebuilds it, so we need to equip Roll when received. But if something like Hop-Scotch is equipped, giving Jump, leave in place.
					if (unit.getEquippedWeapon(Weapon.SlotType.MOVE) != null) return;
					// If the animations are not yet in memory, skip for now, and it'll be retried on a later tick.
					if (!Packages.Ready(item.CodeName)) return;
					// Otherwise, fire the game's own method for picking up roll. 
					unit.pickupWeapon(item.CodeName);
					break;

				case ItemKind.Core:     // Monument.cs banks these, so nothing to be 'awarded'. 
				case ItemKind.Level:    // LevelAccess.cs applies these on the Skyway, so nothing to be 'awarded'. 
					return;

				default:
					// Code only reached if it matched no cases above, therefore add to Skipped. 
					Skipped.Add(id);
					Log.Write("Not supported yet: " + item.Name);
					return;
			}
			
			// If we successfully hit 'break' not 'return', then we did something, so log it. 
			Log.Write("Granted " + item.Name);
		}
	}
}
