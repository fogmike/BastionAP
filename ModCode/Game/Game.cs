using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace BastionAP
{
	// The shared way into Bastion's code. The mod is compiled without Bastion.exe, so the game's classes and methods are found by name while it runs. 
	// Anything used by more than one feature is found here, once, at startup.
	// Anything needed by only one feature is instead found/patched in that feature's class.
	//
	// Harmony is the library that "patches" a game method, running our code before (prefix) or after (postfix, finalizer) the game's own method fires.
	internal static class Game
	{
		private static Assembly assembly;
		private static readonly Harmony Patcher = new Harmony("bastion.archipelago");

		private static Type flagSet, counterSet, slotType;
		private static FieldInfo flagSets;
		// Methods from GSGE.ProgressManager
		private static MethodInfo hasFlag, removeFlag, getCounter, setCounter, clearCounters;
		// Methods from GSGE.Code.Players.PlayerManager
		private static MethodInfo getPlayer;
		// Methods from GSGE.Code.Players.PlayerTechManager
		private static MethodInfo retrieveWeapon;
		// Methods from GSGE.Code.Things.Unit
		private static MethodInfo pickUpWeapon, pickUpWeaponLoot, dropWeapon, swapWeapon, getWeapon, getEquippedWeapon, getDefaultWeapon;

		// getName, remembered for each kind of thing it has been asked of.
		private static readonly Dictionary<Type, MethodInfo> NameMethods = new Dictionary<Type, MethodInfo>();

		// Features patch these, so they need the methods themselves to be public. 
		public static MethodInfo SetFlagMethod { get; private set; }
		public static MethodInfo ChangeCounterMethod { get; private set; }
		public static MethodInfo PickUpSchematicMethod { get; private set; }

		// Grab various of the game's own data/classes/methods/etc. and store it in a way that our own code can use or patch. 
		// This method should be called before anything else in this class.
		public static void Load(Assembly game)
		{
			assembly = game;

			Type progress = Find("GSGE.ProgressManager");
			flagSet = AccessTools.Inner(progress, "FlagSet");
			counterSet = AccessTools.Inner(progress, "CounterSet");
			flagSets = Field(progress, "m_flagSets");

			Type[] flag = { flagSet, typeof(string) };
			Type[] counter = { counterSet, typeof(string) };
			Type[] counterAndNumber = { counterSet, typeof(string), typeof(int) };
			hasFlag = Method(progress, "hasFlag", flag);
			SetFlagMethod = Method(progress, "setFlag", flag);
			removeFlag = Method(progress, "removeFlag", flag);
			getCounter = Method(progress, "getCounterValue", counter);
			setCounter = Method(progress, "setCounter", counterAndNumber);
			ChangeCounterMethod = Method(progress, "changeCounter", counterAndNumber);
			clearCounters = Method(progress, "clearCounterSet");

			getPlayer = Method(Find("GSGE.Code.Players.PlayerManager"), "getFirstPlayerUnit");

			Type tech = Find("GSGE.Code.Players.PlayerTechManager");
			PickUpSchematicMethod = Method(tech, "pickupSchematic");
			retrieveWeapon = Method(tech, "retrieveWeapon");

			Type unit = Find("GSGE.Code.Things.Unit");
			Type weapon = Find("GSGE.Code.Combat.Weapon");
			slotType = Find("GSGE.Code.Combat.Weapon+SlotType");
			pickUpWeapon = Method(unit, "pickupWeapon", new[] { typeof(string) });
			pickUpWeaponLoot = Method(unit, "pickupWeaponLoot", new[] { typeof(string) });
			dropWeapon = Method(unit, "dropWeapon", new[] { weapon });
			swapWeapon = Method(unit, "swapWeapon", new[] { slotType, typeof(string) });
			getWeapon = Method(unit, "getWeapon", new[] { typeof(string) });
			getEquippedWeapon = Method(unit, "getEquippedWeapon", new[] { slotType });
			getDefaultWeapon = Method(unit, "getDefaultWeapon", new[] { slotType });
		}

		// ---- The next few functions are about finding things. Making these wrapper methods allows them to fail loudly, stopping a launch, usually with a semi-useful error name. ----
		
		public static Type Find(string typeName)
		{
			return assembly.GetType(typeName, true);
		}

		// Give the parameter types when the game has several methods of the same name.
		public static MethodInfo Method(Type type, string name, Type[] parameters = null)
		{
			MethodInfo method = AccessTools.Method(type, name, parameters);
			if (method == null) throw new MissingMethodException(type.FullName, name);
			return method;
		}

		public static FieldInfo Field(Type type, string name)
		{
			FieldInfo field = AccessTools.Field(type, name);
			if (field == null) throw new MissingFieldException(type.FullName, name);
			return field;
		}

		public static PropertyInfo Property(Type type, string name)
		{
			PropertyInfo property = AccessTools.Property(type, name);
			if (property == null) throw new MissingMemberException(type.FullName, name);
			return property;
		}

		// The code that runs when one of these is created, such as when a screen opens.
		public static ConstructorInfo Constructor(Type type)
		{
			return AccessTools.GetDeclaredConstructors(type).Single(c => !c.IsStatic);
		}

		// Runs our methods around a game method via Harmony. Each is named, and lives in "owner".
		// Prefix code runs before the base game method. If it returns false, the game code is not run. 
		// Postfix code runs after, if the base game method itself ran fine, or if the prefix returns false.  
		// Finalizer code runs after everything else, regardless of the prefix or base game method's return values or success. 
		public static void Patch(MethodBase target, Type owner,
			string prefix = null, string postfix = null, string finalizer = null)
		{
			Patcher.Patch(target,
				prefix: prefix == null ? null : new HarmonyMethod(owner, prefix),
				postfix: postfix == null ? null : new HarmonyMethod(owner, postfix),
				finalizer: finalizer == null ? null : new HarmonyMethod(owner, finalizer));
		}

		// ---- These functions access or modify the game's FlagSets. A FlagSet is a list of names that are either present or not, where the presence or lack of indicates true/false. ----

		public static bool HasFlag(string set, string name)
		{
			return (bool)hasFlag.Invoke(null, new[] { Enum.Parse(flagSet, set), name });
		}

		public static void SetFlag(string set, string name)
		{
			SetFlagMethod.Invoke(null, new[] { Enum.Parse(flagSet, set), name });
		}

		public static void RemoveFlag(string set, string name)
		{
			removeFlag.Invoke(null, new[] { Enum.Parse(flagSet, set), name });
		}

		// The game's own list for a set, or null if it has none yet. Changing it changes the game without any of its scripts reacting.
		public static HashSet<string> Flags(string set)
		{
			var all = (IDictionary)flagSets.GetValue(null);
			object key = Enum.Parse(flagSet, set);
			return all.Contains(key) ? (HashSet<string>)all[key] : null;
		}

		// ---- These functions access or modify the game's CounterSets. CounterSets are like FlagSets but instead of just being present or otherwise, additionally have a number associated with them. ----

		public static int Counter(string set, string name)
		{
			return (int)getCounter.Invoke(null, new[] { Enum.Parse(counterSet, set), name });
		}

		public static void SetCounter(string set, string name, int value)
		{
			setCounter.Invoke(null, new[] { Enum.Parse(counterSet, set), name, (object)value });
		}

		public static void ChangeCounter(string set, string name, int amount)
		{
			ChangeCounterMethod.Invoke(null, new[] { Enum.Parse(counterSet, set), name, (object)amount });
		}

		public static void ClearCounters(string set)
		{
			clearCounters.Invoke(null, new[] { Enum.Parse(counterSet, set) });
		}

		// The mod's own numbers, which are stored in the game's save.
		public static int GetModCounter(string name)
		{
			return Counter("GENERAL", name);
		}

		public static void SetModCounter(string name, int value)
		{
			int change = value - GetModCounter(name);
			if (change != 0) ChangeCounter("GENERAL", name, change);
		}

		// ---- The following functions relate to the player and weapons. The game term "slot" could refer to one of PRIMARY, SECONDARY, MOVE and so on. ----

		// Null when no one is being controlled, such as on the title screen.
		public static object Player()
		{
			return getPlayer.Invoke(null, null);
		}

		// The game's internal name for a map, pickup or weapon.
		public static string NameOf(object thing)
		{
			Type type = thing.GetType();
			MethodInfo getName;
			if (!NameMethods.TryGetValue(type, out getName))
				NameMethods[type] = getName = Method(type, "getName", Type.EmptyTypes);
			return (string)getName.Invoke(thing, null);
		}

		public static object Slot(string slot)
		{
			return Enum.Parse(slotType, slot);
		}

		public static object EquippedWeapon(object unit, string slot)
		{
			return getEquippedWeapon.Invoke(unit, new[] { Slot(slot) });
		}

		// The weapon the player chose for a slot.
		public static object DefaultWeapon(object unit, string slot)
		{
			return getDefaultWeapon.Invoke(unit, new[] { Slot(slot) });
		}

		public static object HeldWeapon(object unit, string name)
		{
			return getWeapon.Invoke(unit, new object[] { name });
		}

		public static void PickUpWeapon(object unit, string name)
		{
			pickUpWeapon.Invoke(unit, new object[] { name });
		}

		// As PickUpWeapon, but the way a weapon found in a level is picked up.
		public static void PickUpWeaponLoot(object unit, string name)
		{
			pickUpWeaponLoot.Invoke(unit, new object[] { name });
		}

		public static void DropWeapon(object unit, object weapon)
		{
			dropWeapon.Invoke(unit, new[] { weapon });
		}

		public static void EquipWeapon(object unit, string slot, string name)
		{
			swapWeapon.Invoke(unit, new[] { Slot(slot), name });
		}

		// Takes a weapon out of the player's store.
		public static void RetrieveWeapon(string name)
		{
			retrieveWeapon.Invoke(null, new object[] { name });
		}

		// Upgrade Components, mementos and building plans.
		public static void PickUpSchematic(string name)
		{
			PickUpSchematicMethod.Invoke(null, new object[] { name });
		}
	}
}
