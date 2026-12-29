using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace BastionAP
{
	// Controls which levels the Skyway map offers, and keeps finished ones open.
	internal static class LevelAccess
	{
		private static MethodInfo getLayout;

		public static void Apply()
		{
			getLayout = Game.Method(Game.Find("GSGE.GameDataManager"), "getMapLayoutData", new[] { typeof(string) });

			// When the game would build its map screen, interfere heavily, to only offer the levels we want. 
			Game.Patch(Game.Constructor(Game.Find("GSGE.Code.GUI.MapLayoutScreen")), typeof(LevelAccess), prefix: nameof(BeforeMapScreen), finalizer: nameof(AfterMapScreen));
			// When the game would normally send missed pickup items from in-level to the Lost-and-Found, don't do that. (Not needed as we allow level repeats.)
			Game.Patch(Game.Method(Game.Find("GSGE.Map"), "sendItemsToStore"), typeof(LevelAccess), prefix: nameof(SkipStore));
		}

		// Missed items stay in their levels, which can be replayed, so none go to the shop. Returning false prevents the game's regular method from firing. 
		private static bool SkipStore()
		{
			return false;
		}

		// Hijack the map screen opening, to only offer the levels we want to.
		// __args[2] is the constructor's mapLayoutName.
		private static void BeforeMapScreen(object[] __args, out List<string> __state)
		{
			__state = new List<string>();
			try
			{
				// Enumerate the levels that we've unlocked, based on AP items.
				var unlocked = new HashSet<string>(ApData.Known(ApClient.ReceivedItems())
					.Where(item => item.Kind == ItemKind.Level)
					.Select(item => item.CodeName));

				object layout = getLayout.Invoke(null, new[] { __args[2] });
				foreach (object node in (IEnumerable)Traverse.Create(layout).Field("m_mapNodes").GetValue())
				{
					string name = (string)Traverse.Create(node).Field("m_name").GetValue();

					// The default map layout only offers the Wharf's last section (i.e. the Wharf itself rather than the Rippling Walls), so override it to point at the first section instead.
					if (name == "ProtoIntro01b")
					{
						name = "ProtoIntro01";
						Traverse.Create(node).Field("m_name").SetValue(name);
					}

					// Stop banked Cores from unlocking levels like they normally do, by requiring an exorbitantly high number.
					Traverse.Create(node).Property("GoalPiecesRequired").SetValue(int.MaxValue);

					// Always unlock the Bastion, and any that should actually be unlocked.
					// Enforce not-unlocked for the rest.
					if (name == Maps.Bastion || unlocked.Contains(name))
						Game.SetFlag("MAPS_UNLOCKED", name);
					else
						Game.RemoveFlag("MAPS_UNLOCKED", name);

					// Hide "completed" flags only while the screen is built, so levels can be replayed.
					// These are restored afterwards via the AfterMapScreen call. 
					if (Game.HasFlag("MAPS_COMPLETE", name))
					{
						Game.RemoveFlag("MAPS_COMPLETE", name);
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
				Game.SetFlag("MAPS_COMPLETE", name);
		}
	}
}
