using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace BastionAP
{
	// Turns the Lost-and-Found into Archipelago locations. Each one is listed under the thing it replaces, which gives it the game's own price and, for now, icon.
	internal static class Shop
	{
		private const string UpgradedRegion = "The True Lost-and-Found";

		private static Type statType;
		private static FieldInfo pane, nameText, description, typeText, watermark;

		public static void Apply()
		{
			Type screen = Game.Find("GSGE.Code.GUI.ItemPurchaseScreen");
			pane = Game.Field(screen, "m_weaponPane");
			nameText = Game.Field(screen, "m_nameText");
			description = Game.Field(screen, "m_description");
			typeText = Game.Field(screen, "m_typeText");
			watermark = Game.Field(screen, "m_watermarkIcon");
			statType = Game.Find("GSGE.UpgradeData");
			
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
				foreach (string set in new[] { "STORE_WEAPONS", "STORE_SEEDS", "STORE_UPGRADES" })
					Game.ClearCounters(set);

				// Check if the Lost-and-Found has been upgraded.
				bool upgraded = Game.Counter("STRUCTURE_RANKS", "ItemPurchaseStructure") >= 2;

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

					string stock = StoreSet(slot.CodeName);
					if (stock == null)
					{
						Log.Write("Shop: no item in apdata.json has the code name " + slot.CodeName);
						continue;
					}
					Game.SetCounter(stock, slot.CodeName, 1);

					// The shop leaves out things already owned, so hide that while it is built, to show the slots associated with items you might have received elsewhere.
					Hide("WEAPONS_UNLOCKED", slot.CodeName, __state);
					Hide("UPGRADES_UNLOCKED", slot.CodeName, __state);
				}

				Log.Write("Shop opened with " + locked + " entries still locked.");
			}
			catch (Exception ex)
			{
				Log.Write("Shop stock FAILED: " + ex);
			}
		}

		// Renames each entry from the thing it replaces to its location name.
		private static void AfterShop(object __instance)
		{
			try
			{
				object list = pane.GetValue(__instance);
				var entries = (IEnumerable)AccessTools.Method(list.GetType(), "getItems").Invoke(list, null);
				foreach (object entry in entries)
				{
					ApData.ShopSlot slot = SlotOf(entry);
					if (slot == null) continue;

					string name = slot.Name.Substring(slot.Name.IndexOf(':') + 1).Trim();
					if (slot.Region == UpgradedRegion) name = "True " + name;
					SetText(AccessTools.Property(entry.GetType(), "NameText").GetValue(entry, null), name);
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
		private static void AfterSelected(object __instance)
		{
			try
			{
				object list = pane.GetValue(__instance);
				object entry = AccessTools.Method(list.GetType(), "getSelected").Invoke(list, null);
				if (entry == null) return;
				ApData.ShopSlot slot = SlotOf(entry);
				if (slot == null) return;

				SetText(nameText.GetValue(__instance), "Archipelago");
				SetText(typeText.GetValue(__instance), "-Location-");

				object box = description.GetValue(__instance);
				AccessTools.Method(box.GetType(), "setStatSource", new[] { statType })
					.Invoke(box, new object[] { null });
				SetText(box, slot.Name);

				object icon = watermark.GetValue(__instance);
				AccessTools.Method(icon.GetType(), "hide", Type.EmptyTypes).Invoke(icon, null);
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

		private static ApData.ShopSlot SlotOf(object entry)
		{
			PropertyInfo property = AccessTools.Property(entry.GetType(), "Name");
			if (property == null) return null;

			ApData.ShopSlot slot;
			ApData.ShopSlots.TryGetValue((string)property.GetValue(entry, null), out slot);
			return slot;
		}

		// Which of the shop's three lists a thing belongs on.
		private static string StoreSet(string codeName)
		{
			if (ApData.AnyItem(codeName, item => item.Kind == ItemKind.SecretSkill)) return "STORE_WEAPONS";
			if (ApData.AnyItem(codeName, item => item.Kind == ItemKind.UpgradeComponent)) return "STORE_SEEDS";
			if (ApData.AnyItem(codeName, item => item.IsSpiritOrIdol)) return "STORE_UPGRADES";
			return null;
		}

		// Edits the game's flag list directly, so that no scripts react to the fact that flags are temporarily going away.
		private static void Hide(string set, string name, List<KeyValuePair<HashSet<string>, string>> hidden)
		{
			HashSet<string> flags = Game.Flags(set);
			if (flags != null && flags.Remove(name)) hidden.Add(new KeyValuePair<HashSet<string>, string>(flags, name));
		}

		private static void SetText(object component, string text)
		{
			AccessTools.Method(component.GetType(), "setText", new[] { typeof(string) })
				.Invoke(component, new object[] { text });
		}

	}
}
