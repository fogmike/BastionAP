using System;
using System.Collections.Generic;
using System.Reflection;
using GSGE;
using GSGE.Code.GUI;

namespace BastionAP
{
	// Trims the Story menu down to only the choices we want, and renames them.
	internal static class Menu
	{
		// Each button is told apart by the game's own method that it calls when pressed, which works in every language.
		private const string Continue = "pressContinue", NewGame = "pressNewGame";

		private const string ContinueTitle = "Continue AP Run", NewGameTitle = "New AP Run";

		// The parts of the menu that the game keeps private.
		private static FieldInfo components, selected, name, description;

		public static void Apply()
		{
			Type screen = typeof(StoryStartScreen);
			components = Game.Field(screen, "m_components");
			selected = Game.Field(screen, "m_selectedComponent");
			name = Game.Field(screen, "m_name");
			description = Game.Field(screen, "m_description");
			
			// After building the menu, modify some of its components.
			Game.Patch(Game.Method(screen, "createComponents"), typeof(Menu), postfix: nameof(AfterCreateComponents));
			Game.Patch(Game.Method(screen, nameof(StoryStartScreen.Update)), typeof(Menu), postfix: nameof(AfterUpdate));
		}

		// Because this is a Harmony postfix, the game has already built the whole menu. __instance is that menu.
		private static void AfterCreateComponents(StoryStartScreen __instance)
		{
			Log.Guard("Trimming the menu", () =>
			{
				var list = (List<GUIComponent>)components.GetValue(__instance);

				// Find components to remove from the menu entirely. 
				// Count backwards through the list, so that removing one doesn't shift those we haven't looked at yet.
				for (int i = list.Count - 1; i >= 0; i--)
				{
					GUIComponent component = list[i];
					string action = ActionOf(component);

					// Text, images, and the Back and Confirm prompts aren't one of the menu's own "press..." choices, so are left alone.
					if (action == null || !action.StartsWith("press", StringComparison.Ordinal)) continue;

					if (action == Continue) ((GUIComponentButton)component).setText(ContinueTitle);
					else if (action == NewGame) ((GUIComponentButton)component).setText(NewGameTitle);
					else list.RemoveAt(i);
				}
			});
		}

		// The game fills in the side panel by matching the button's text, which no longer matches after renaming, so fill it in ourselves.
		private static void AfterUpdate(StoryStartScreen __instance)
		{
			Log.Guard("Describing the menu choice", () =>
			{
				var current = (GUIComponent)selected.GetValue(__instance);
				if (current == null) return;

				string action = ActionOf(current);
				if (action == Continue) Describe(__instance, ContinueTitle, "Continue");
				else if (action == NewGame) Describe(__instance, NewGameTitle, "New Game");
			});
		}

		// "textId" is the game's own name for the entry, used to look up its description.
		private static void Describe(StoryStartScreen menu, string title, string textId)
		{
			((GUIComponentText)name.GetValue(menu)).setText(title);
			((GUIComponentTextBox)description.GetValue(menu)).setText(GameDataManager.getDescription(textId));
		}

		// The name of the method run when this is pressed, or null if pressing it does nothing.
		private static string ActionOf(GUIComponent component)
		{
			Action action = component.OnActivated;
			return action == null ? null : action.Method.Name;
		}
	}
}
