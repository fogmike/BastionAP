using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace BastionAP
{
	// Stops the game handing out weapons that did not come from Archipelago.
	internal static class WeaponRules
	{
		private static MethodInfo arsenalWeapon;
		private static bool openingArsenal;

		public static void Apply()
		{
			// Identify when the game is opening an Arsenal and do work before/after.
			Game.Patch(Game.Constructor(Game.Find("GSGE.Code.GUI.WeaponInventoryScreen")), typeof(WeaponRules),
				prefix: nameof(BeforeArsenal), finalizer: nameof(AfterArsenal));
			// Identify when the game is unlocking weapons, and do work before. 
			Game.Patch(Game.Method(Game.Find("GSGE.Code.Players.PlayerTechManager"), "unlockWeapon"),
				typeof(WeaponRules), prefix: nameof(BeforeUnlock));

			// Every attack (including shield and roll and all skills) goes through this overload. Do work before it fires. 
			Type arsenal = Game.Find("GSGE.Code.Things.Units.WeaponArsenal");
			Type slotType = Game.Find("GSGE.Code.Combat.Weapon+SlotType");
			arsenalWeapon = Game.Method(arsenal, "getEquippedWeapon", new[] { slotType });
			Game.Patch(Game.Method(arsenal, "fireWeapon", new[] { slotType, typeof(bool), typeof(double) }),
				typeof(WeaponRules), prefix: nameof(BeforeFire));
		}

		// Stops the player rolling until Roll has been received. __0 is the weapon slot.
		private static bool BeforeFire(object __instance, object __0, ref object __result)
		{
			try
			{
				// Don't block anything that isn't using the MOVE slot, e.g. using a weapon/skill/shield/tonic. 
				if (__0.ToString() != "MOVE") return true;
				object weapon = arsenalWeapon.Invoke(__instance, new[] { __0 });
				// And don't block anything that isn't Roll, e.g. Jump from Hop_Scotch. 
				if (weapon == null || Game.NameOf(weapon) != "Roll") return true;

				// Enemies use this method too, so only hold back the player.
				object owner = Traverse.Create(__instance).Field("m_owner").GetValue();
				if (!Traverse.Create(owner).Method("isPlayerControlled").GetValue<bool>()) return true;
				
				// Don't block the player from rolling if they've been sent Roll. 
				if (!RollWithheld()) return true;
				__result = null;
				return false;
			}
			catch (Exception ex)
			{
				Log.Write("Roll check FAILED: " + ex);
				return true;
			}
		}

		// True if apdata.json lists Roll as an item and it has not been received.
		private static bool RollWithheld()
		{
			return ApData.Items.Values.Any(item => item.Kind == ItemKind.Roll)
				&& !ApData.Known(ApClient.ReceivedItems()).Any(item => item.Kind == ItemKind.Roll);
		}

		// Two helper methods that run before/after opening an Arsenal, just to confirm we're opening an Arsenal. 
		private static void BeforeArsenal()
		{
			openingArsenal = true;
		}
		private static void AfterArsenal()
		{
			openingArsenal = false;
		}

		// And if we are opening an Arsenal...
		// The Arsenal gives two skills away when opened; returning false prevents that.
		private static bool BeforeUnlock(string __0)
		{
			return !(openingArsenal &&
				(__0 == "Longbow_BouncingShot" || __0 == "Repeater_TwirlShot"));
		}

		// Method (called by the EverySecond loop) that takes away any weapon or skill the player holds without having received it, such as one lent by a Proving Ground. 
		// Removing the unlock flag alone is not enough: a weapon still equipped is saved, and the game unlocks it again when the next map loads it.
		// The handling of then restoring a previous loadout, after removing the borrowed weapon, is instead covered by the Loadout class. 
		public static void TakeBackUnreceived(object unit, long[] received)
		{
			// Find everything we should have. 
			var owned = new HashSet<string>(ApData.Known(received)
				.Where(item => item.IsWeapon)
				.Select(item => item.CodeName));
			
			// Work through the list of everything there is.
			foreach (string name in ApData.WeaponNames())
			{
				// If we have it, all good. 
				if (owned.Contains(name)) continue;
				// If not, but the game also thinks we don't have it, all good. 
				if (!Game.HasFlag("WEAPONS_UNLOCKED", name)) continue;

				// Otherwise (i.e. we don't have it but the game thinks we do), we need to remove it.
				// First de-equip the weapon.
				object held = Game.HeldWeapon(unit, name);
				if (held != null) Game.DropWeapon(unit, held);
				// Dropping it moves it from the loadout to the store, so then empty the store.
				Game.RetrieveWeapon(name);
				// Finally clear the game's unlock flag.
				Game.RemoveFlag("WEAPONS_UNLOCKED", name);
				Log.Write("Took back a weapon that was not received: " + name);
			}
		}
	}
}
