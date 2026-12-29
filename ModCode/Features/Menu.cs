using System;
using System.Collections;
using System.Reflection;

namespace BastionAP
{
	// Trims the Story menu down to only the choices we want, and renames them.
	internal static class Menu
	{
		// Each button is told apart by the game's own method that it calls when pressed, which works in every language.
		private const string Continue = "pressContinue", NewGame = "pressNewGame";

		private const string ContinueTitle = "Continue Archipelago Run", NewGameTitle = "New Archipelago Run";

		private static MethodInfo getDescription;

		public static void Apply()
		{
			Type screen = Game.Find("GSGE.Code.GUI.StoryStartScreen");
			getDescription = Game.Method(Game.Find("GSGE.GameDataManager"), "getDescription", new[] { typeof(string) });
			
			// After building the menu, modify some of its components.
			Game.Patch(Game.Method(screen, "createComponents"), typeof(Menu), postfix: nameof(AfterCreateComponents));
			Game.Patch(Game.Method(screen, "Update"), typeof(Menu), postfix: nameof(AfterUpdate));
		}

		// Because this is a Harmony postfix, the game has already built the whole menu. __instance is that menu.
		private static void AfterCreateComponents(object __instance)
		{
			Log.Guard("Trimming the menu", () =>
			{
				var components = (IList)Get(__instance, "m_components");

				// Find components to remove from the menu entirely. 
				// Count backwards through the list, so that removing one doesn't shift those we haven't looked at yet.
				for (int i = components.Count - 1; i >= 0; i--)
				{
					object component = components[i];
					string action = ActionOf(component);

					// Text, images, and the Back and Confirm prompts aren't one of the menu's own "press..." choices, so are left alone.
					if (action == null || !action.StartsWith("press", StringComparison.Ordinal)) continue;

					if (action == Continue) SetText(component, ContinueTitle);
					else if (action == NewGame) SetText(component, NewGameTitle);
					else components.RemoveAt(i);
				}
			});
		}

		// The game fills in the side panel by matching the button's text, which no longer matches after renaming, so fill it in ourselves.
		private static void AfterUpdate(object __instance)
		{
			Log.Guard("Describing the menu choice", () =>
			{
				object selected = Get(__instance, "m_selectedComponent");
				if (selected == null) return;

				string action = ActionOf(selected);
				if (action == Continue) Describe(__instance, ContinueTitle, "Continue");
				else if (action == NewGame) Describe(__instance, NewGameTitle, "New Game");
			});
		}

		// "textId" is the game's own name for the entry, used to look up its description.
		private static void Describe(object menu, string title, string textId)
		{
			SetText(Get(menu, "m_name"), title);
			SetText(Get(menu, "m_description"), (string)getDescription.Invoke(null, new object[] { textId }));
		}

		// The name of the method run when this is pressed, or null if pressing it does nothing.
		private static string ActionOf(object component)
		{
			var action = (Delegate)Game.Property(component.GetType(), "OnActivated").GetValue(component, null);
			return action == null ? null : action.Method.Name;
		}

		private static object Get(object target, string field)
		{
			return Game.Field(target.GetType(), field).GetValue(target);
		}

		private static void SetText(object component, string text)
		{
			Game.Method(component.GetType(), "setText", new[] { typeof(string) }).Invoke(component, new object[] { text });
		}
	}
}
