using System;
using System.Reflection;
using Archipelago.MultiClient.Net.Enums;
using GSGE;
using GSGE.Code.DataStructures;
using GSGE.Code.Helpers;
using GSGE.Code.Things;
using Microsoft.Xna.Framework;

namespace BastionAP
{
	// How pickups look. One that is an Archipelago location is shown on the ground as the icon of the item really there.
	// Disable the game's own pop-up naming what was picked up, as our notifications take its place.
	internal static class PickupLooks
	{
		private const float IconWidth = 80f;        // how wide the icon is in the game world

		// A trap is shown as one of these instead until picked up).
		private static readonly ItemFlags[] Disguises = { ItemFlags.Advancement, ItemFlags.NeverExclude, ItemFlags.None };

		// The game's animation for a thing. While it has one, it draws that in place of its picture.
		private static FieldInfo animation;

		public static void Apply()
		{
			animation = Game.Field(typeof(Thing), "m_animation");
			// Runs when the game puts a pickup into the world.
			Game.Patch(Game.Method(typeof(Loot), "init",
				new[] { typeof(Vector2), typeof(LootData), typeof(MapThing), typeof(Map) }),
				typeof(PickupLooks), postfix: nameof(AfterInit));
			Game.Patch(Game.Method(typeof(Loot), "displayPickUpMessage"), typeof(PickupLooks), prefix: nameof(SkipMessage));
		}

		// Returning false stops the game's own method from running.
		private static bool SkipMessage()
		{
			return false;
		}

		// __instance is the new pickup, and __3 the map it is on.
		private static void AfterInit(Loot __instance, Map __3)
		{
			try
			{
				long id;
				if (!ApData.TryGetPickup(__3.getName(), __instance.getName(), out id)) return;
				// If we have never been told what is here, leave the game's own graphic.
				Notice there = ApClient.ContentsOf(id);
				if (there == null) return;

				ItemFlags shown = there.Flags;
				if (ItemStyle.ClassOf(shown) == ItemStyle.Class.Trap) shown = Disguise(id + "|" + there.Item + "|" + there.Player);
				TextureHandle? icon = ItemStyle.Icon(shown);
				if (icon == null) return;

				animation.SetValue(__instance, null);
				__instance.setTexture(icon.Value);
				__instance.Scale = IconWidth / icon.Value.Width;
			}
			catch (Exception ex)
			{
				Log.Write("Pickup graphic FAILED: " + ex);
			}
		}

		// Looks random, but is worked out from what is there, so that a trap keeps its disguise if the level is played again.
		private static ItemFlags Disguise(string what)
		{
			uint hash = 2166136261;                 // the FNV-1a hash
			foreach (char letter in what) hash = unchecked((hash ^ letter) * 16777619);
			return Disguises[hash % (uint)Disguises.Length];
		}
	}
}
