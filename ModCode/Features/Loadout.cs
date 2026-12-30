using System.Collections.Generic;
using System.Linq;
using GSGE;
using GSGE.Code.Combat;
using GSGE.Code.Players;
using GSGE.Code.Things;
using static GSGE.ProgressManager;

namespace BastionAP
{
	// Puts the player's own loadout back after a level which lends weapons: the Proving Grounds, and the Tazal Terminals (Battering Ram and Jump).
	// The loadout is remembered in the game's save, as one counter per weapon or skill holding the slot it is in, so it survives closing the game partway through.
	internal static class Loadout
	{
		private const string Pending = "AP_Loadout_Restore", Saved = "AP_Loadout_Saved";

		// The upgrade behind Hop-Scotch, and also the name of the jump it equips. The Tazal Terminals lends it.
		private const string Jump = "Jump";

		// The Battering Ram's attacks and shield, from the Tazal Terminals. These are never the player's to keep.
		private static readonly string[] RamWeapons =
		{
			"RamSwipe", "RamPound", "Ram_Earthquake", "RamShieldBash", "RamShieldHold",
		};

		// Also noted here, as quitting or dying puts the save back to how it was when the map started, losing the Pending counter.
		private static bool lent;

		// The weapons (including the shield) and the skills are remembered. The move slot is handled separately, as Roll is given again by Items.
		private static readonly Weapon.SlotType[] Slots =
		{
			Weapon.SlotType.PRIMARY, Weapon.SlotType.SECONDARY, Weapon.SlotType.SPECIAL, Weapon.SlotType.DEFENSE,
		};

		// Helper method to construct the unique counter name based on the weapon/skill name.
		private static string CounterName(string name)
		{
			return "AP_Loadout_" + name;
		}

		private static string RankName(string upgrade)
		{
			return "AP_Rank_" + upgrade;
		}

		// The upgrades whose ranks the Tazal Terminals changes: the jump, and every Idol.
		private static IEnumerable<string> LentUpgrades()
		{
			return new[] { Jump }.Concat(GameDataManager.getUnitData("1_BaseAttacker").Upgrades.Select(upgrade => upgrade.m_name));
		}

		// True on a map which lends a loadout. The four maps of the Tazal Terminals all start with "Final".
		public static bool Lends(string map)
		{
			return map.StartsWith("Challenge") || map.StartsWith("Final");
		}

		public static void OnMapBegin(string map)
		{
			// From entering one of these maps until the restore, what the player holds is not their own choice.
			if (!Lends(map)) return;

			lent = true;
			Game.SetModCounter(Pending, 1);
		}

		// Method to give back the loadout from a saved copy. Call outside Proving Grounds to restore the original loadout. Returns false while weapons are still loading.
		public static bool Restore(PlayerUnit unit)
		{
			// If we don't need to restore anything, or never remembered anything to restore, just call it done.
			if ((!lent && Game.GetModCounter(Pending) == 0) || Game.GetModCounter(Saved) == 0)
			{
				lent = false;
				Game.SetModCounter(Pending, 0);
				return true;
			}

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

			// Ranks go back first, as they decide whether the jump stays.
			bool ranksChanged = RestoreRanks();
			foreach (string name in RamWeapons) Discard(unit, name);
			// With Hop-Scotch not chosen, the jump goes too. Items then gives Roll back to the empty slot, if it has been received.
			if (ProgressManager.getCounterValue(CounterSet.UPGRADE_RANKS, Jump) <= 0) Discard(unit, Jump);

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

			// Make the Kid's upgrades match the restored ranks.
			if (ranksChanged) unit.getPlayer().rebuildUpgrades();

			// Note that we no longer need to restore anything. 
			lent = false;
			Game.SetModCounter(Pending, 0);
			Log.Write("Restored the loadout: " + string.Join(", ", wanted.Where(name => name != null)));
			return true;
		}

		// Takes a lent weapon away entirely, whether it is equipped or stored.
		private static void Discard(PlayerUnit unit, string name)
		{
			Weapon held = unit.getWeapon(name);
			if (held != null) unit.dropWeapon(held);
			// Dropping it only moves it to the store, so then empty the store.
			PlayerTechManager.retrieveWeapon(name);
			ProgressManager.removeFlag(FlagSet.WEAPONS_UNLOCKED, name);
		}

		// Puts back any upgrade ranks which changed. Returns true if any had. Counters hold the rank plus one, so that 0 means not remembered.
		private static bool RestoreRanks()
		{
			bool changed = false;
			foreach (string name in LentUpgrades())
			{
				int rank = Game.GetModCounter(RankName(name)) - 1;
				if (rank < 0 || ProgressManager.getCounterValue(CounterSet.UPGRADE_RANKS, name) == rank) continue;

				ProgressManager.setCounter(CounterSet.UPGRADE_RANKS, name, rank);
				changed = true;
			}
			return changed;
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
			foreach (string name in LentUpgrades())
				Game.SetModCounter(RankName(name), ProgressManager.getCounterValue(CounterSet.UPGRADE_RANKS, name) + 1);
			Game.SetModCounter(Saved, 1);
		}
	}
}
