using System;
using System.Collections.Generic;
using System.Reflection;
using GSGE;
using GSGE.Code.GUI;
using HarmonyLib;
using Microsoft.Xna.Framework;
using static GSGE.ProgressManager;

namespace BastionAP
{
	// Turns the Lost-and-Found into Archipelago locations. Each entry shows the item that is really there,
	// but is stocked as the thing it replaces, which gives it the game's own price.
	internal static class Shop
	{
		private const string UpgradedRegion = "The True Lost-and-Found";

		// The widest a name may be before it is shrunk to fit, for a 1920 by 1080 screen.
		private const float MostEntryWidth = 420f, MostTitleWidth = 460f;
		private const float IconWidth = 82f;        // about the size of the game's own icons in the list

		// The parts of the shop screen that the game keeps private.
		private static FieldInfo pane, nameText, description, typeText, watermark;
		private static FieldInfo entryIcon;     // and of one entry in its list

		public static void Apply()
		{
			Type screen = typeof(ItemPurchaseScreen);
			pane = Game.Field(screen, "m_weaponPane");
			nameText = Game.Field(screen, "m_nameText");
			description = Game.Field(screen, "m_description");
			typeText = Game.Field(screen, "m_typeText");
			watermark = Game.Field(screen, "m_watermarkIcon");
			
			// The game keeps its shop entry class private, so find it by name.
			Type entry = AccessTools.Inner(screen, "ItemComponent");
			entryIcon = Game.Field(entry, "Icon");

			// When the shop is opened, run our own code before and after. 
			Game.Patch(Game.Constructor(screen), typeof(Shop), prefix: nameof(BeforeShop), finalizer: nameof(RestoreFlags));
			// When each entry in its list is made, change how it looks.
			Game.Patch(Game.Constructor(entry), typeof(Shop), postfix: nameof(AfterEntry));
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

		// Shows the item and its icon in place of the thing being replaced. __instance is the new entry, and __0 its code name.
		private static void AfterEntry(GUIComponent __instance, string __0)
		{
			try
			{
				ApData.ShopSlot slot;
				if (!ApData.ShopSlots.TryGetValue(__0, out slot)) return;

				// The game's name for the label is also private.
				var label = (GUIComponentText)AccessTools.Property(__instance.GetType(), "NameText").GetValue(__instance, null);
				Notice there = ApClient.ContentsOf(slot.Id);
				if (there == null)
				{
					// We have not been told what is here, so name the location.
					SetToFit(label, LocationName(slot), Fonts.MEDIUM_LETTERS, MostEntryWidth);
					return;
				}

				SetToFit(label, there.Item, Fonts.MEDIUM_LETTERS, MostEntryWidth);
				Colour(label, there, 1.5f);

				TextureHandle? picture = ItemStyle.Icon(there.Flags);
				if (picture == null) return;
				var icon = (GUIComponentImage)entryIcon.GetValue(__instance);
				icon.setTexture(picture.Value);
				icon.setScale(IconWidth / picture.Value.Width);
			}
			catch (Exception ex)
			{
				Log.Write("Shop entry FAILED: " + ex);
			}
		}

		private static string LocationName(ApData.ShopSlot slot)
		{
			string name = slot.Name.Substring(slot.Name.IndexOf(':') + 1).Trim();
			return slot.Region == UpgradedRegion ? "True " + name : name;
		}

		// Sets a line of text, shrinking it if it is too long for its place.
		private static void SetToFit(GUIComponentText label, string text, string font, float most)
		{
			// Names from other games may use characters the game's fonts lack, and it crashes on those.
			label.setText(ConnectionScreen.Printable(text, font));
			float width = label.getSize().X;
			label.ScaleModifier = width > most ? most / width : 1f;
		}

		// The item's colour, with a dark edge so that it can be read on a pale background.
		private static void Colour(GUIComponentText label, Notice there, float edge)
		{
			label.setTextColor(ItemStyle.Colour(there.Flags));
			label.setOutlineColor(Color.Black);
			label.OutlineThickness = edge;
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

				var title = (GUIComponentText)nameText.GetValue(__instance);
				var subtitle = (GUIComponentText)typeText.GetValue(__instance);
				var picture = (GUIComponentImage)watermark.GetValue(__instance);
				Notice there = ApClient.ContentsOf(slot.Id);
				TextureHandle? icon = null;
				string details = slot.Name;
				if (there == null)
				{
					title.setText("Archipelago");
					subtitle.setText("-Location-");
				}
				else
				{
					SetToFit(title, there.Item, Fonts.MEDIUM_LETTERS, MostTitleWidth);
					Colour(title, there, 2f);
					// Player is null when the item is our own.
					string owner = there.Player == null ? "-For You-" : "-For " + there.Player + "-";
					SetToFit(subtitle, owner, Fonts.SMALL_LETTERS, MostTitleWidth);
					icon = ItemStyle.Icon(there.Flags);
					// The box starts a new line at a \n standing on its own.
					details = "Type: " + ItemStyle.ClassOf(there.Flags) + @" \n " + slot.Name;
				}

				var box = (GUIComponentTextBox)description.GetValue(__instance);
				box.setStatSource((UpgradeData)null);
				box.setText(details);

				// The large faded picture behind the description.
				if (icon == null)
				{
					picture.hide();
					return;
				}
				picture.setTexture(icon.Value);
				picture.show();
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
