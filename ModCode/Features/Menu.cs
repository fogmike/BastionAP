using System;
using System.Collections.Generic;
using System.Reflection;
using GSGE;
using GSGE.Code.GUI;
using Microsoft.Xna.Framework;

namespace BastionAP
{
	// Trims the Story menu down to only the choices we want, and renames them. A new run can only be started while connected.
	internal static class Menu
	{
		// Each button is told apart by the game's own method that it calls when pressed, which works in every language.
		private const string Continue = "pressContinue", NewGame = "pressNewGame";

		private const string ContinueTitle = "Continue AP Run", NewGameTitle = "New AP Run";

		// Shown under New AP Run while it is greyed out.
		private static GUIComponentText connectHint;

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
			// The connection could drop while the "start a new game?" box is open, so check again as the game starts.
			Game.Patch(Game.Method(screen, "pressNewGameConfirmed"), typeof(Menu), prefix: nameof(BeforeNewGame));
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
					string action = Buttons.ActionOf(component);

					// Text, images, and the Back and Confirm prompts aren't one of the menu's own "press..." choices, so are left alone.
					if (action == null || !action.StartsWith("press", StringComparison.Ordinal)) continue;

					if (action == Continue) ((GUIComponentButton)component).setText(ContinueTitle);
					else if (action == NewGame) ((GUIComponentButton)component).setText(NewGameTitle);
					else list.RemoveAt(i);
				}

				GUIComponent newGame = list.Find(c => Buttons.ActionOf(c) == NewGame);
				connectHint = new GUIComponentText(newGame.getLocation() + new Vector2(0f, 66f));
				connectHint.setFont(Fonts.UI_TEXT);
				connectHint.setTextColor(Color.Black);
				connectHint.setJustification(Justification.CENTER);
				connectHint.centerVertically();
				connectHint.setText("Connect to a server before\nstarting a new game.");
				list.Add(connectHint);
			});
		}

		// Returning false stops a new game from starting.
		private static bool BeforeNewGame()
		{
			return ApClient.State == ConnectionState.Connected;
		}

		// The game fills in the side panel by matching the button's text, which no longer matches after renaming, so fill it in ourselves.
		private static void AfterUpdate(StoryStartScreen __instance)
		{
			Log.Guard("Describing the menu choice", () =>
			{
				// Grey out New AP Run unless connected. Checked every frame, as the connection can change.
				bool connected = ApClient.State == ConnectionState.Connected;
				var list = (List<GUIComponent>)components.GetValue(__instance);
				var newGame = (GUIComponentButton)list.Find(c => Buttons.ActionOf(c) == NewGame);
				Buttons.SetEnabled(newGame, connected);
				if (connected) connectHint.hide();
				else connectHint.show();

				var current = (GUIComponent)selected.GetValue(__instance);
				if (current == null) return;

				string action = Buttons.ActionOf(current);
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

	}
}
