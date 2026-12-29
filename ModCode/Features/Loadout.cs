using System.Collections.Generic;
using System.Linq;
using GSGE.Code.Combat;
using GSGE.Code.Things;

namespace BastionAP
{
	// Puts the player's own loadout back after a Proving Ground, which lends weapons.
	// The loadout is remembered in the game's save, as one counter per weapon or skill holding the slot it is in, so it survives closing the game partway through.
	internal static class Loadout
	{
		private const string Pending = "AP_Loadout_Restore";
		// We only need to restore the weapons (including the shield) and the skills, as the other slots (MOVE/CONSUMABLE) are not affected.
		private static readonly Weapon.SlotType[] Slots =
		{
			Weapon.SlotType.PRIMARY, Weapon.SlotType.SECONDARY, Weapon.SlotType.SPECIAL, Weapon.SlotType.DEFENSE,
		};

		// Helper method to construct the unique counter name based on the weapon/skill name.
		private static string CounterName(string name)
		{
			return "AP_Loadout_" + name;
		}

		public static void OnMapBegin(string map)
		{
			// When entering a Proving Grounds map, from map load until the restore, what the player holds is not their own choice.
			if (map.StartsWith("Challenge")) Game.SetModCounter(Pending, 1);
		}

		// Method to give back the loadout from a saved copy. Call outside Proving Grounds to restore the original loadout. Returns false while weapons are still loading.
		public static bool Restore(PlayerUnit unit)
		{
			// If we don't need to restore anything, just call it done.
			if (Game.GetModCounter(Pending) == 0) return true;

			var wanted = new string[Slots.Length];
			// Identify which weapons have non-zero Counters associated with the saved loadout, and from them retrieve which slot each belongs in.
			foreach (string name in ApData.WeaponNames())
			{
				int slot = Game.GetModCounter(CounterName(name)) - 1;
				if (slot >= 0 && slot < wanted.Length) wanted[slot] = name;
			}

			// Animations must be in memory before a weapon is equipped. If not, exit, and the method will be reattempted later.
			foreach (string name in wanted)
				if (name != null && !Packages.Ready(name)) return false;

			// Take off everything that differs first, then put the remembered weapons on.
			// Done this way instead of just the second loop, so that slots that were previously empty return to empty. 
			for (int i = 0; i < Slots.Length; i++)
			{
				Weapon held = unit.getDefaultWeapon(Slots[i]);
				if (held != null && held.getName() != wanted[i]) unit.dropWeapon(held);
			}
			for (int i = 0; i < Slots.Length; i++)
			{
				Weapon held = unit.getDefaultWeapon(Slots[i]);
				if (wanted[i] == null || (held != null && held.getName() == wanted[i])) continue;
				unit.swapWeapon(Slots[i], wanted[i]);
			}

			// Update the counter that we no longer need to restore anything. 
			Game.SetModCounter(Pending, 0);
			Log.Write("Restored the loadout: " + string.Join(", ", wanted.Where(name => name != null)));
			return true;
		}

		// Method to save a loadout that we currently have. 
		public static void Remember(PlayerUnit unit)
		{
			// Construct a dictionary of what's equipped and where.
			var equipped = new Dictionary<string, int>();
			for (int i = 0; i < Slots.Length; i++)
			{
				Weapon held = unit.getDefaultWeapon(Slots[i]);
				if (held != null) equipped[held.getName()] = i + 1;
			}

			// Update the game's saved data counters to include the loadout information. This includes overwriting previous counters to be 0 (i.e. unequipped) for all equipment that exists but is not currently equipped.
			foreach (string name in ApData.WeaponNames())
			{
				int value;
				equipped.TryGetValue(name, out value);
				Game.SetModCounter(CounterName(name), value);
			}
		}
	}
}
