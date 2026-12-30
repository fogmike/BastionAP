using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using static GSGE.ProgressManager;

namespace BastionAP
{
	// Shared helpers for working with Bastion's code. The mod is compiled against Bastion.exe, so anything the game makes public is used directly.
	// These helpers cover the rest: patching, reaching things the game keeps private, and the few jobs several features share.
	//
	// Harmony is the library that "patches" a game method, running our code before (prefix) or after (postfix, finalizer) the game's own method fires.
	internal static class Game
	{
		private static readonly Harmony Patcher = new Harmony("bastion.archipelago");

		// The game keeps its flag lists private.
		private static FieldInfo flagSets;

		// This method should be called before anything else in this class.
		public static void Load()
		{
			flagSets = Field(typeof(GSGE.ProgressManager), "m_flagSets");
		}

		// ---- The next few functions are about finding private things. Making these wrapper methods allows them to fail loudly, stopping a launch, usually with a semi-useful error name. ----

		// For methods the game keeps private, which nameof can't reach. Give the parameter types when there are several methods of the same name.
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

		// The code that runs when one of these is created, such as when a screen opens.
		public static ConstructorInfo Constructor(Type type)
		{
			return AccessTools.GetDeclaredConstructors(type).Single(c => !c.IsStatic);
		}

		// Runs our methods around a game method via Harmony. Each is named, and lives in "owner".
		// Prefix code runs before the base game method. If it returns false, the game code is not run. 
		// Postfix code runs after, if the base game method itself ran fine, or if the prefix returns false.  
		// Finalizer code runs after everything else, regardless of the prefix or base game method's return values or success. 
		// A transpiler runs once, at launch, and rewrites the game method's own instructions.
		public static void Patch(MethodBase target, Type owner,
			string prefix = null, string postfix = null, string finalizer = null, string transpiler = null)
		{
			Patcher.Patch(target,
				prefix: prefix == null ? null : new HarmonyMethod(owner, prefix),
				postfix: postfix == null ? null : new HarmonyMethod(owner, postfix),
				finalizer: finalizer == null ? null : new HarmonyMethod(owner, finalizer),
				transpiler: transpiler == null ? null : new HarmonyMethod(owner, transpiler));
		}

		// The game's own list for a set, or null if it has none yet. A FlagSet is a list of names that are either present or not.
		// Changing this list changes the game without any of its scripts reacting.
		public static HashSet<string> Flags(FlagSet set)
		{
			var all = (Dictionary<FlagSet, HashSet<string>>)flagSets.GetValue(null);
			HashSet<string> flags;
			return all.TryGetValue(set, out flags) ? flags : null;
		}

		// The mod's own numbers, which are stored in the game's save.
		public static int GetModCounter(string name)
		{
			return GSGE.ProgressManager.getCounterValue(CounterSet.GENERAL, name);
		}

		public static void SetModCounter(string name, int value)
		{
			int change = value - GetModCounter(name);
			if (change != 0) GSGE.ProgressManager.changeCounter(CounterSet.GENERAL, name, change);
		}
	}
}
