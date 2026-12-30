using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using GSGE;
using GSGE.Code.GUI;
using HarmonyLib;
using static GSGE.ProgressManager;

namespace BastionAP
{
	// Makes the Tazal Terminals behave like any other level. The following are done in vanilla and need patching out:
	// "No way back" - Confirmation requested before entering the level. 
	// Saving disabled. 
	// No way to return to the Bastion before completion. 
	// Enters a 'final' version of the Bastion on return (which, among other things, disables all buildings). 
	// (Also modifies your loadout and idol ranks, but those changes are undone by code in Loadout.)
	internal static class TazalTerminals
	{
		// The first of its four maps, which is the one on the Skyway.
		private const string FirstMap = "FinalArena01";

		// The game's flag for having finished the story, which changes the Bastion, and the one we have it set instead.
		private const string Complete = "FlagGlobalCompleteFinalZulf01", OurComplete = "AP_CompleteFinalZulf01";

		public static void Apply()
		{
			// Rewrite the map screen's code, so that it does not ask for confirmation.
			Game.Patch(Game.Constructor(typeof(MapLayoutScreen)), typeof(TazalTerminals), transpiler: nameof(NoConfirmation));
			// Edit the level's scripts as the game reads them.
			Game.Patch(Game.Method(typeof(ScriptManager), nameof(ScriptManager.parseScripts)), typeof(TazalTerminals),
				prefix: nameof(BeforeParse));
		}

		// The map screen compares each level's name with the first map's, to decide whether to ask. Compare with nothing instead.
		private static IEnumerable<CodeInstruction> NoConfirmation(IEnumerable<CodeInstruction> instructions)
		{
			List<CodeInstruction> code = instructions.ToList();
			List<CodeInstruction> names = code.Where(i => i.opcode == OpCodes.Ldstr && FirstMap.Equals(i.operand)).ToList();
			// Fail loudly if the game is not as expected.
			if (names.Count != 1) throw new InvalidOperationException("The map screen's final level check was not found.");

			names[0].operand = "";
			return code;
		}

		// Hijack the scripts before they're run, similar to the Bastion scripts. 
		// __0 is the list of script lines about to be parsed.
		private static void BeforeParse(ref List<string> __0)
		{
			try
			{
				// The first map turns saving off until the ending. Its way on to the second map identifies it.
				if (__0.Any(line => line.Contains("LoadMap FinalChase01")))
					__0 = __0.Where(line => !line.Contains("DisableSave")).ToList();

				// The last map sets the flag, and also plays a line when it is set. The Bastion only reads it, so is left alone.
				__0 = __0.Select(line => line
					.Replace("SetGlobalFlagTrue " + Complete, "SetGlobalFlagTrue " + OurComplete)
					.Replace("OnFlagTrue " + Complete, "OnFlagTrue " + OurComplete)).ToList();
			}
			catch (Exception ex)
			{
				Log.Write("Tazal Terminals script changes FAILED: " + ex);
			}
		}

		// Called as each map starts, before its scripts run.
		public static void OnMapBegin(Map map)
		{
			if (!map.getName().StartsWith("Final")) return;

			// The game offers no "Back to the Bastion" on these maps. The setting is private, hence Traverse.
			Traverse.Create(map.Data).Property("CanReturnToHub").SetValue(true);
			ForgetLastVisit();
		}

		// The choice about Zulf is recorded in the save. Clear it, so that each visit offers it afresh.
		private static void ForgetLastVisit()
		{
			ProgressManager.removeFlag(FlagSet.GLOBAL_SCRIPTS, OurComplete);
			foreach (string choice in new[] { "SaveZulf", "KeepFighting" })
			{
				string item = "FinalZulf01_" + choice + "Item";
				ProgressManager.removeFlag(FlagSet.SEEDS_FOUND, item);
				ProgressManager.setCounter(CounterSet.SEEDS, item, 0);
				ProgressManager.removeFlag(FlagSet.CONVERSATIONS_COMPLETE, "Zulf_FinalZulf01_" + choice);
			}
			ProgressManager.removeFlag(FlagSet.GLOBAL_SCRIPTS, "FlagGlobalSaveZulf");
			ProgressManager.removeFlag(FlagSet.GLOBAL_SCRIPTS, "FlagGlobalLeaveZulf");
		}
	}
}
