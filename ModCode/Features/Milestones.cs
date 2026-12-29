using System;
using System.Collections.Generic;
using GSGE;
using static GSGE.ProgressManager;

namespace BastionAP
{
	// We define "Milestones" as a loose name for "Locations earned by something that the save records", such as a building being upgraded.
	// They are checked against the save every second, so none are missed.
	internal static class Milestones
	{
		// When called (mainly by Mod.EverySecond), enumerate various save information based on the location info compiled from apdata.json, and pass to SendEarned. Note that what's passed here is 'all possible matching locations' and 'the condition for telling if they've been earned'. 
		public static void Update()
		{
			// Locations with Category:Flag, such as the breakable prizes in Bullhead Court. Looks for the location's code_name Flag in the save's bank of script flags fired. 
			SendEarned(ApData.FlagLocations, "Script flag",
				flag => ProgressManager.hasFlag(FlagSet.GLOBAL_SCRIPTS, flag));
			// Locations with Category:Conversation, such as the starting locations from Rucks. Looks for the location's code_name Conversation in the save's bank of conversations heard. 
			SendEarned(ApData.ConversationLocations, "Topic heard",
				topic => ProgressManager.hasFlag(FlagSet.CONVERSATIONS_COMPLETE, topic));
			// Locations with Category:Cores, such as the bonus locations from handing in 7 cores. Compares against the count from the location's code_name. Pulls from the Monument counter which tracks cores separately to shards, instead of the original combined counter the game provides.
			SendEarned(ApData.CoreLocations, "Cores banked",
				cores => Monument.CoresBanked() >= cores);
			// Locations with Category:Upgrade, such as the locations for upgrading the Distillery to the True Distillery. Looks for the location's code_name as a building name in the save's info about built buildings. 
			// Rank 1 is built and rank 2 is upgraded.
			SendEarned(ApData.UpgradeLocations, "Building upgraded",
				building => ProgressManager.getCounterValue(CounterSet.STRUCTURE_RANKS, building) >= 2);
		}

		// Evaluate a passed list of locations to check and the evaluation condition for them, verify against already-completed locations, and send the ones that need sending. 
		// T is whatever type is applicable to that kind of location: a string name for most, a number for Cores.
		private static void SendEarned<T>(Dictionary<long, T> locations, string what, Func<T, bool> earned)
		{
			foreach (KeyValuePair<long, T> location in locations)
			{
				if (!earned(location.Value) || ApClient.IsLocationDone(location.Key)) continue;

				Log.Write(what + ": " + location.Value + ", sending location (ID: " + location.Key + ")");
				ApClient.SendLocation(location.Key);
			}
		}
	}
}
