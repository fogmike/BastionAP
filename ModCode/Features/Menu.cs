using System;
using System.Collections.Generic;
using System.Reflection;
using GSGE;
using GSGE.Code.GUI;
using Microsoft.Xna.Framework;

namespace BastionAP
{
	// Trims the Story menu down to only the choices we want, and renames them.
	//
	// A new run can only be started while connected. Continuing tries to connect first, and carries on offline if that fails. 
	// If already connected to a different run from the save's, the save cannot be continued.
	internal static class Menu
	{
		// Each button is told apart by the game's own method that it calls when pressed, which works in every language.
		private const string Continue = "pressContinue", NewGame = "pressNewGame";

		private const string ContinueTitle = "Continue AP Run", NewGameTitle = "New AP Run";

		// Shown under New AP Run, to explain a greyed out choice or a wait.
		private static GUIComponentText hint;

		private const string ConnectFirst = "Connect to a server before\nstarting a new game.";
		private const string Connecting = "Connecting...";
		private const string WrongRun = "Your saved game belongs to a\ndifferent slot. Either start a\n" +
			"New AP Run with this slot, or\nconnect to the correct slot to\nContinue AP Run.";

		// The menu waiting to continue once the connection attempt ends, or null.
		private static StoryStartScreen waiting;

		// Set while we press Continue ourselves, after waiting.
		private static bool goAhead;

		// The game's method behind its Continue button.
		private static MethodInfo pressContinue;

		// The parts of the menu that the game keeps private.
		private static FieldInfo components, selected, name, description;

		public static void Apply()
		{
			Type screen = typeof(StoryStartScreen);
			components = Game.Field(screen, "m_components");
			selected = Game.Field(screen, "m_selectedComponent");
			name = Game.Field(screen, "m_name");
			description = Game.Field(screen, "m_description");
			pressContinue = Game.Method(screen, Continue);

			// After building the menu, modify some of its components.
			Game.Patch(Game.Method(screen, "createComponents"), typeof(Menu), postfix: nameof(AfterCreateComponents));
			Game.Patch(Game.Method(screen, nameof(StoryStartScreen.Update)), typeof(Menu), postfix: nameof(AfterUpdate));
			Game.Patch(pressContinue, typeof(Menu), prefix: nameof(BeforeContinue));
			// The connection could drop while the "start a new game?" box is open, so check again as the game starts.
			Game.Patch(Game.Method(screen, "pressNewGameConfirmed"), typeof(Menu), prefix: nameof(BeforeNewGame));
		}

		// Because this is a Harmony postfix, the game has already built the whole menu. __instance is that menu.
		private static void AfterCreateComponents(StoryStartScreen __instance)
		{
			waiting = null;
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
				hint = new GUIComponentText(newGame.getLocation());
				hint.setFont(Fonts.UI_TEXT);
				hint.setTextColor(Color.Black);
				hint.setJustification(Justification.CENTER);
				// Placed by its top edge, so that longer messages grow downwards, away from the button.
				hint.shiftLocation(new Vector2(0f, 66f - hint.m_font.LineSpacing));
				list.Add(hint);
			});
		}

		// Runs when Continue AP Run is pressed. Returning false stops the save from loading, for now or for good.
		private static bool BeforeContinue(StoryStartScreen __instance)
		{
			if (goAhead || __instance.IsExiting) return true;

			bool carryOn = true;
			Log.Guard("Connecting before continuing", () =>
			{
				if (ApClient.State == ConnectionState.Connected)
				{
					carryOn = !ApClient.SaveIsForAnotherRun;
					return;
				}

				// With no slot name entered there is nothing to try.
				if (ApClient.State == ConnectionState.Disconnected)
				{
					if (ModMenu.Settings.Slot.Length == 0) return;
					ApClient.Connect(ModMenu.Settings);
				}

				// Wait for the result, which AfterUpdate acts on.
				waiting = __instance;
				carryOn = false;
			});
			return carryOn;
		}

		// Once the attempt has ended, continues the save, unless it turned out to belong to another run.
		private static void FinishWaiting(StoryStartScreen menu)
		{
			if (waiting != menu || ApClient.State == ConnectionState.Connecting) return;

			waiting = null;
			if (ApClient.SaveIsForAnotherRun) return;

			goAhead = true;
			try
			{
				pressContinue.Invoke(menu, null);
			}
			finally
			{
				goAhead = false;
			}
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
				FinishWaiting(__instance);

				// Grey out what cannot be chosen. Checked every frame, as the connection can change.
				ConnectionState state = ApClient.State;
				bool connected = state == ConnectionState.Connected;
				bool wrongRun = ApClient.SaveIsForAnotherRun;
				var list = (List<GUIComponent>)components.GetValue(__instance);
				var newGame = (GUIComponentButton)list.Find(c => Buttons.ActionOf(c) == NewGame);
				Buttons.SetEnabled(newGame, connected);
				// There is no Continue button when there is no save.
				var resume = (GUIComponentButton)list.Find(c => Buttons.ActionOf(c) == Continue);
				if (resume != null) Buttons.SetEnabled(resume, !wrongRun);

				hint.setText(state == ConnectionState.Connecting ? Connecting : wrongRun ? WrongRun : ConnectFirst);
				if (connected && !wrongRun) hint.hide();
				else hint.show();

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
