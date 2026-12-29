using System;
using System.Reflection;
using HarmonyLib;

namespace BastionAP
{
	// Reports the goal to AP once either ending has been chosen.
	internal static class Goal
	{
		private static object creditsSeen;

		// Rucks' and Zia's arguments for each ending, on the final map.
		// These will be used later as a list of topics to enforce-unlock.
		private static readonly string[] EndingTopics =
		{
			"Narrator_End01_Restore", "Narrator_End01_Liftoff",
			"Zia_End01_Restore", "Zia_End01_Liftoff",
		};

		public static void Apply()
		{
			// After running the game's code about whether or not certain conversations are available, run our own extra bit of code to enforce certain endgame conversations regardless of if the game would have had them available. 
			Game.Patch(Game.Method(Game.Find("GSGE.Code.Things.Interact"), "isAvailable"), typeof(Goal),
				postfix: nameof(AfterIsAvailable));

			// The game calls this from the conversation that ends the story.
			Game.Patch(Game.Method(Game.Find("GSGE.Code.Players.ProgressHelper"), "unlockNewGamePlus"),
				typeof(Goal), postfix: nameof(AfterEnding));

			// A second catch, in case the first is missed: the end credits running.
			// Only the credits screen's own Update, not one it inherits. Otherwise it would apply to the main-menu-accessible credits screen too, allowing for a very easy goal!
			MethodInfo credits = AccessTools.DeclaredMethod(Game.Find("GSGE.Code.GUI.EndCreditsScreen"), "Update");
			if (credits == null) throw new MissingMethodException("EndCreditsScreen", "Update");
			Game.Patch(credits, typeof(Goal), postfix: nameof(AfterCredits));
		}

		// The game locks the two endings, and the topics about them, behind mementos that are Archipelago items here. 
		// However we want to unlock the conversations regardless - reaching the final map is enough for us. 
		// __0 is the conversation.
		private static void AfterIsAvailable(object __instance, object __0, ref bool __result)
		{
			if (__result) return;
			try
			{
				Traverse conversation = Traverse.Create(__0);
				string name = conversation.Field("m_name").GetValue<string>()
					?? conversation.Property("m_name").GetValue<string>();

				object data = Traverse.Create(__instance).Property("Data").GetValue();
				bool endingChoice = Traverse.Create(data).Property("UseChoiceScreen").GetValue<bool>();
				if (!endingChoice && Array.IndexOf(EndingTopics, name) < 0) return;

				__result = true;
			}
			catch (Exception ex)
			{
				Log.Write("Allowing the choice FAILED: " + ex);
			}
		}

		// If an ending is chosen, record that we reached the goal. 
		private static void AfterEnding()
		{
			Reach("ending chosen");
		}

		// Fallback: If the end credits roll, record that we reached the goal.
		// Runs every frame, so use the creditsSeen field to ensure we only act once for each credits screen.
		private static void AfterCredits(object __instance)
		{
			if (__instance == creditsSeen) return;
			creditsSeen = __instance;
			Reach("end credits");
		}
		
		// Method to log how we got to goal, and then call the ApClient method that sends the goal status to AP.
		private static void Reach(string how)
		{
			try
			{
				Log.Write("Goal: " + how + ".");
				ApClient.ReachGoal();
			}
			catch (Exception ex)
			{
				Log.Write("Recording the goal FAILED: " + ex);
			}
		}
	}
}
