using System;
using System.Collections.Generic;
using System.Reflection;
using GSGE;
using GSGE.Code.GUI;
using HarmonyLib;
using static GSGE.ProgressManager;

namespace BastionAP
{
	// Turns the Lost-and-Found into Archipelago locations. Each one is listed under the thing it replaces, which gives it the game's own price and, for now, icon.
	internal static class Shop
	{
		private const string UpgradedRegion = "The True Lost-and-Found";

		// The parts of the shop screen that the game keeps private.
		private static FieldInfo pane, nameText, description, typeText, watermark;

		public static void Apply()
		{
			Type screen = typeof(ItemPurchaseScreen);
			pane = Game.Field(screen, "m_weaponPane");
			nameText = Game.Field(screen, "m_nameText");
			description = Game.Field(screen, "m_description");
			typeText = Game.Field(screen, "m_typeText");
			watermark = Game.Field(screen, "m_watermarkIcon");
			
			// When the shop is opened, run our own code before and after. 
			Game.Patch(Game.Constructor(screen), typeof(Shop), prefix: nameof(BeforeShop), postfix: nameof(AfterShop), finalizer: nameof(RestoreFlags));
			// When a shop entry is selected, run our own code after. 
			Game.Patch(Game.Method(screen, "updateSelected"), typeof(Shop), postfix: nameof(AfterSelected));
			// When something is bought, run our own code first. 
			Game.Patch(Game.Method(screen, "purchase"), typeof(Shop), prefix: nameof(BeforePurchase));
		}

		// Replaces the shop's stock with the locations still to be bought.
		// Filters those locations based on game rules as well, i.e. show only slots in logic. 
		private static void BeforeShop(out List<KeyValuePair<HashSet<string>, string>> __state)
		{
			__state = new List<KeyValuePair<HashSet<string>, string>>();
			try
			{
				// Wipe vanilla shop stock. 
				foreach (CounterSet set in new[] { CounterSet.STORE_WEAPONS, CounterSet.STORE_SEEDS, CounterSet.STORE_UPGRADES })
					ProgressManager.clearCounterSet(set);

				// Check if the Lost-and-Found has been upgraded.
				bool upgraded = ProgressManager.getCounterValue(CounterSet.STRUCTURE_RANKS, "ItemPurchaseStructure") >= 2;

				// Check what items we've received (used for calculating the logic rules).
				long[] received = ApClient.ReceivedItems();
				int locked = 0;

				foreach (ApData.ShopSlot slot in ApData.ShopSlots.Values)
				{
					// Don't show slots associated with the True Lost-and-Found if we haven't upgraded the shop.
					if (slot.Region == UpgradedRegion && !upgraded) continue;

					// Don't show slots that the server or our internal AP state has marked as completed, to avoid e.g. wasting money on !collected locations.
					if (ApClient.IsLocationDone(slot.Id)) continue;

					// Hidden until logic expects the player to be able to buy it; increment a counter just for logging.
					if (!ApData.IsOpen(slot, received))
					{
						locked++;
						continue;
					}

					CounterSet? stock = StoreSet(slot.CodeName);
					if (stock == null)
					{
						Log.Write("Shop: no item in apdata.json has the code name " + slot.CodeName);
						continue;
					}
					ProgressManager.setCounter(stock.Value, slot.CodeName, 1);

					// The shop leaves out things already owned, so hide that while it is built, to show the slots associated with items you might have received elsewhere.
					Hide(FlagSet.WEAPONS_UNLOCKED, slot.CodeName, __state);
					Hide(FlagSet.UPGRADES_UNLOCKED, slot.CodeName, __state);
				}

				Log.Write("Shop opened with " + locked + " entries still locked.");
			}
			catch (Exception ex)
			{
				Log.Write("Shop stock FAILED: " + ex);
			}
		}

		// Renames each entry from the thing it replaces to its location name.
		private static void AfterShop(ItemPurchaseScreen __instance)
		{
			try
			{
				var list = (GUIComponentVerticalScrollPane)pane.GetValue(__instance);
				foreach (GUIComponent entry in list.getItems())
				{
					ApData.ShopSlot slot = SlotOf(entry);
					if (slot == null) continue;

					string name = slot.Name.Substring(slot.Name.IndexOf(':') + 1).Trim();
					if (slot.Region == UpgradedRegion) name = "True " + name;
					// The game keeps its shop entry class private, so reach its label by name.
					var label = (GUIComponentText)AccessTools.Property(entry.GetType(), "NameText").GetValue(entry, null);
					label.setText(name);
				}
			}
			catch (Exception ex)
			{
				Log.Write("Shop labels FAILED: " + ex);
			}
		}

		// Helper function to return any flags concealed by Hide().
		private static void RestoreFlags(List<KeyValuePair<HashSet<string>, string>> __state)
		{
			if (__state == null) return;
			foreach (KeyValuePair<HashSet<string>, string> hidden in __state)
				hidden.Key.Add(hidden.Value);
		}

		// The game rewrites the side panel every frame, so write over it each time.
		private static void AfterSelected(ItemPurchaseScreen __instance)
		{
			try
			{
				var list = (GUIComponentVerticalScrollPane)pane.GetValue(__instance);
				GUIComponent entry = list.getSelected();
				if (entry == null) return;
				ApData.ShopSlot slot = SlotOf(entry);
				if (slot == null) return;

				((GUIComponentText)nameText.GetValue(__instance)).setText("Archipelago");
				((GUIComponentText)typeText.GetValue(__instance)).setText("-Location-");

				var box = (GUIComponentTextBox)description.GetValue(__instance);
				box.setStatSource((UpgradeData)null);
				box.setText(slot.Name);

				((GUIComponentImage)watermark.GetValue(__instance)).hide();
			}
			catch (Exception ex)
			{
				Log.Write("Shop description FAILED: " + ex);
			}
		}

		// Buying sends the location instead of giving anything. The game has already taken the Fragments. Returning __result as 0 removes the entry from the list.
		private static bool BeforePurchase(string __0, ref int __result)
		{
			ApData.ShopSlot slot;
			// If not an AP location, let the game's code continue as normal.
			if (!ApData.ShopSlots.TryGetValue(__0, out slot)) return true;

			Log.Write("Location bought: " + slot.Name + " (" + slot.Id + ")");
			ApClient.SendLocation(slot.Id);
			__result = 0;
			// Block the game's own code for buying the item from running (i.e. don't award the vanilla item).
			return false;
		}

		private static ApData.ShopSlot SlotOf(GUIComponent entry)
		{
			PropertyInfo property = AccessTools.Property(entry.GetType(), "Name");
			if (property == null) return null;

			ApData.ShopSlot slot;
			ApData.ShopSlots.TryGetValue((string)property.GetValue(entry, null), out slot);
			return slot;
		}

		// Which of the shop's three lists a thing belongs on, or null if it isn't one the shop can stock.
		private static CounterSet? StoreSet(string codeName)
		{
			if (ApData.AnyItem(codeName, item => item.Kind == ItemKind.SecretSkill)) return CounterSet.STORE_WEAPONS;
			if (ApData.AnyItem(codeName, item => item.Kind == ItemKind.UpgradeComponent)) return CounterSet.STORE_SEEDS;
			if (ApData.AnyItem(codeName, item => item.IsSpiritOrIdol)) return CounterSet.STORE_UPGRADES;
			return null;
		}

		// Edits the game's flag list directly, so that no scripts react to the fact that flags are temporarily going away.
		private static void Hide(FlagSet set, string name, List<KeyValuePair<HashSet<string>, string>> hidden)
		{
			HashSet<string> flags = Game.Flags(set);
			if (flags != null && flags.Remove(name)) hidden.Add(new KeyValuePair<HashSet<string>, string>(flags, name));
		}
	}
}
