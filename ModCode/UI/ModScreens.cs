using GSGE;
using GSGE.Code.GUI;
using Microsoft.Xna.Framework;

namespace BastionAP
{
	// The "Archipelago Mod" menu, reached from the main menu and the pause menu.
	internal sealed class ModScreen : ApScreen
	{
		public ModScreen(ScreenManager screenManager) : base(screenManager)
		{
		}

		protected override string Heading
		{
			get { return "Archipelago Mod"; }
		}

		protected override void AddContent()
		{
			Vector2 location = getOptionStartLocation();
			GUIComponentButton first = createOptionButton("Connection", location,
				() => ScreenManager.AddScreen(new ConnectionScreen(ScreenManager)));
			selectComponent(first);
			location.Y += OPTION_BUTTON_SPACING;
			createOptionButton("Archipelago", location,
				() => ScreenManager.AddScreen(new ArchipelagoScreen(ScreenManager)));
			location.Y += OPTION_BUTTON_SPACING;
			createOptionButton("Gameplay", location,
				() => ScreenManager.AddScreen(new GameplayOptionsScreen(ScreenManager)));
		}
	}

	// Nothing in here yet.
	internal sealed class ArchipelagoScreen : ApScreen
	{
		public ArchipelagoScreen(ScreenManager screenManager) : base(screenManager)
		{
		}

		protected override string Heading
		{
			get { return "Archipelago"; }
		}
	}

	// Nothing in here yet.
	internal sealed class GameplayOptionsScreen : ApScreen
	{
		public GameplayOptionsScreen(ScreenManager screenManager) : base(screenManager)
		{
		}

		protected override string Heading
		{
			get { return "Gameplay"; }
		}
	}
}
