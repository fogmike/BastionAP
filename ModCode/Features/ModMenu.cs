using System;
using System.Collections.Generic;
using System.Reflection;
using GSGE;
using GSGE.Code.GUI;
using Microsoft.Xna.Framework;

namespace BastionAP
{
	// Puts "Archipelago Mod" on the main menu and the pause menu.
	internal static class ModMenu
	{
		private const string Title = "Archipelago Mod";

		// The connection details, as last read from disk or typed on the Connection screen.
		public static Settings Settings { get; private set; }

		// The list of everything on a menu screen, which the game keeps private.
		private static FieldInfo components;

		public static void Apply()
		{
			Settings = Settings.Load();
			components = Game.Field(typeof(MenuScreen), "m_components");

			Game.Patch(Game.Method(typeof(GameStartScreen), "createComponents"), typeof(ModMenu), postfix: nameof(AfterMainMenu));
			Game.Patch(Game.Constructor(typeof(PauseMenuScreen)), typeof(ModMenu), postfix: nameof(AfterPauseMenu));
		}

		// Between Story and Help and Options. The game sizes the menu for the screen after this, so positions are the unscaled ones.
		private static void AfterMainMenu(GameStartScreen __instance)
		{
			Log.Guard("Adding to the main menu", () =>
			{
				var list = (List<GUIComponent>)components.GetValue(__instance);
				GUIComponent story = list.Find(c => Buttons.ActionOf(c) == "pressStory");
				GUIComponent options = list.Find(c => Buttons.ActionOf(c) == "pressOptions");
				Vector2 location = options.getLocation();
				float step = location.Y - story.getLocation().Y;

				// Move Help and Options and everything under it down to make room.
				foreach (GUIComponent component in list)
				{
					string action = Buttons.ActionOf(component);
					if (action == "pressOptions" || action == "pressLeaderboards" || action == "pressContact" ||
						action == "pressExit" || action == "pressUnlock")
						component.shiftLocation(new Vector2(0f, step));
				}

				var button = new GUIComponentButton(location);
				MainMenuScreen.setOptionButtonStyle(button);
				button.setText(Title);
				button.OnActivated = () => Open(__instance);
				// Its place in the list sets the order for a controller.
				list.Insert(list.IndexOf(options), button);
			});
		}

		// Just above Help and Options. By now the game has sized the menu for the screen.
		private static void AfterPauseMenu(PauseMenuScreen __instance)
		{
			Log.Guard("Adding to the pause menu", () =>
			{
				var list = (List<GUIComponent>)components.GetValue(__instance);
				GUIComponent options = list.Find(c => Buttons.ActionOf(c) == "pressOptions");
				GUIComponent leaderboards = list.Find(c => Buttons.ActionOf(c) == "pressLeaderboards");
				Vector2 location = options.getLocation();
				float step = leaderboards.getLocation().Y - location.Y;

				foreach (GUIComponent component in list)
				{
					string action = Buttons.ActionOf(component);
					if (action == "pressOptions" || action == "pressLeaderboards" || action == "exit" || action == "buyGame")
						component.shiftLocation(new Vector2(0f, step));
				}

				var button = new GUIComponentButton(location);
				MainMenuScreen.setOptionButtonStyle(button);
				button.setTextColor(new Color(90, 90, 90));      // the pause menu's own text colour
				button.modifyScale(GUIConstants.getResolutionScale());
				button.setText(Title);
				button.OnActivated = () => Open(__instance);
				list.Insert(list.IndexOf(options), button);
			});
		}

		private static void Open(GameScreen from)
		{
			from.ScreenManager.AddScreen(new ModScreen(from.ScreenManager));
		}
	}
}
