using System;
using System.Collections.Generic;
using System.Linq;
using GSGE;
using GSGE.Code.DataStructures;
using GSGE.Code.GUI;
using HarmonyLib;
using static GSGE.ProgressManager;

namespace BastionAP
{
	// Controls which levels the Skyway map offers, and keeps finished ones open.
	internal static class LevelAccess
	{
		public static void Apply()
		{
			// When the game would build its map screen, interfere heavily, to only offer the levels we want. 
			Game.Patch(Game.Constructor(typeof(MapLayoutScreen)), typeof(LevelAccess), prefix: nameof(BeforeMapScreen), finalizer: nameof(AfterMapScreen));
			// When the game would normally send missed pickup items from in-level to the Lost-and-Found, don't do that. (Not needed as we allow level repeats.)
			Game.Patch(Game.Method(typeof(Map), nameof(Map.sendItemsToStore)), typeof(LevelAccess), prefix: nameof(SkipStore));
			// When the game would normally load the title/description of a map node, hijack it to show the correct one - necessary for the Wharf District.
			Game.Patch(Game.Method(typeof(GUIComponentMapNode), nameof(GUIComponentMapNode.getDisplayName)), typeof(LevelAccess), postfix: nameof(UpdateTutorialMapTitle));
			Game.Patch(Game.Method(typeof(GUIComponentMapNode), nameof(GUIComponentMapNode.getDescription)), typeof(LevelAccess), postfix: nameof(UpdateTutorialMapDescription));
		}

		// Missed items stay in their levels, which can be replayed, so none go to the shop. Returning false prevents the game's regular method from firing. 
		private static bool SkipStore()
		{
			return false;
		}

		// Hijack the map screen opening, to only offer the levels we want to.
		// __2 is the constructor's mapLayoutName.
		private static void BeforeMapScreen(string __2, out List<string> __state)
		{
			__state = new List<string>();
			try
			{
				// Enumerate the levels that we've unlocked, based on AP items.
				var unlocked = new HashSet<string>(ApData.Known(ApClient.ReceivedItems())
					.Where(item => item.Kind == ItemKind.Level)
					.Select(item => item.CodeName));

				foreach (MapNodeData node in GameDataManager.getMapLayoutData(__2).m_mapNodes)
				{
					string name = node.m_name;

					// The default map layout only offers the Wharf's last section (i.e. the Wharf itself rather than the Rippling Walls), so override it to point at the first section instead.
					// We then override the title/desc back to the last section in UpdateTutorialMapTitle/Description.
					if (name == "ProtoIntro01b")
					{
						name = "ProtoIntro01";
						node.m_name = name;
					}

					// Stop banked Cores from unlocking levels like they normally do, by requiring an exorbitantly high number.
					Traverse.Create(node).Property("GoalPiecesRequired").SetValue(int.MaxValue);

					// Always unlock the Bastion, and any that should actually be unlocked.
					// Enforce not-unlocked for the rest.
					if (name == Maps.Bastion || unlocked.Contains(name))
						ProgressManager.setFlag(FlagSet.MAPS_UNLOCKED, name);
					else
						ProgressManager.removeFlag(FlagSet.MAPS_UNLOCKED, name);

					// Hide "completed" flags only while the screen is built, so levels can be replayed.
					// These are restored afterwards via the AfterMapScreen call. 
					if (ProgressManager.hasFlag(FlagSet.MAPS_COMPLETE, name))
					{
						ProgressManager.removeFlag(FlagSet.MAPS_COMPLETE, name);
						__state.Add(name);
					}
				}
				Log.Write("Levels unlocked: " + string.Join(", ", unlocked.ToArray()));
			}
			catch (Exception ex)
			{
				Log.Write("Level access FAILED: " + ex);
			}
		}

		// Put the completed level flags back, as the Bastion's scripts depend on them.
		private static void AfterMapScreen(List<string> __state)
		{
			if (__state == null) return;
			foreach (string name in __state)
				ProgressManager.setFlag(FlagSet.MAPS_COMPLETE, name);
		}
		
		// If the level is the tutorial, show the title for The Wharf District instead of The Rippling Walls.
		private static void UpdateTutorialMapTitle(GUIComponentMapNode __instance, ref string __result)
		{
			if (__instance.getMapName() == "ProtoIntro01")
			{
				__result = GameDataManager.getDisplayName("ProtoIntro01b");
			}
		}
		
		// And again for the description.
		private static void UpdateTutorialMapDescription(GUIComponentMapNode __instance, ref string __result)
		{
			if (__instance.getMapName() == "ProtoIntro01")
			{
				__result = GameDataManager.getDescription("ProtoIntro01b");
			}
		}
	}
}
