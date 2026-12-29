using GSGE;
using GSGE.Code.GUI;
using GSGE.Code.GUI.Input;
using Microsoft.Xna.Framework;

namespace BastionAP
{
	// Gameplay options, laid out like the On/Off lines in the game's own Settings screen.
	internal sealed class GameplayOptionsScreen : ApScreen
	{
		// How long the stick has to wait before it can flip the switch again, in seconds.
		private const float RepeatDelay = 0.2f;

		private GUIComponentText label;
		private GUIComponentButton value;
		private float lastToggle;

		public GameplayOptionsScreen(ScreenManager screenManager) : base(screenManager)
		{
		}

		protected override string Heading
		{
			get { return "Gameplay"; }
		}

		protected override void AddContent()
		{
			Vector2 location = getOptionStartLocation();

			// The On or Off, which is the part that can be selected.
			value = new GUIComponentButton(location);
			value.setFont(Fonts.UI_TEXT);
			value.setTextJustification(Justification.LEFT);
			value.setSelectedTexture("GUI\\Text_Highlight_03", GUIComponentButton.SelectionTextureType.UNDERLAY, Vector2.Zero);
			value.setNormalTexture(null);
			value.CustomWidth = 500;
			value.CustomHeight = 30;
			value.OnActivated = Toggle;
			addComponent(value);

			// Its name, to the left.
			label = new GUIComponentText(location - new Vector2(10f, 0f));
			label.setText(GameDataManager.getDisplayName("CasualMode") + ":");
			label.setFont(Fonts.UI_TEXT);
			label.setJustification(Justification.RIGHT);
			label.centerVertically();
			addComponent(label);

			Refresh();
			selectComponent(value);
		}

		private void Toggle()
		{
			NoSweat.Toggle();
			lastToggle = ScreenManager.getElapsedTime();
			Refresh();
		}

		private void Refresh()
		{
			value.setText(GameDataManager.getDisplayName(NoSweat.On ? "On" : "Off"));
			value.setTextColor(NoSweat.On ? new Color(0, 107, 198) : GUIConstants.UNSELECTED_TEXT_COLOR);
		}

		// Controllers can also flip the switch with the stick, and are prompted to "Toggle".
		public override void HandleInput(InputHandler input)
		{
			base.HandleInput(input);

			bool selected = m_selectedComponent == value;
			if (m_confirmButton != null) m_confirmButton.setText(GameDataManager.getDisplayName("Toggle"));

			// The selected line is drawn a little larger and darker.
			float scale = (selected ? 1.2f : 1f) * GUIConstants.getResolutionScale();
			label.setScale(scale);
			value.setScale(scale);
			label.setTextColor(selected ? GUIConstants.SELECTED_TEXT_COLOR : GUIConstants.UNSELECTED_TEXT_COLOR);

			if (selected && System.Math.Abs(input.getLeftStickLocation().X) >= 0.5f &&
				ScreenManager.isTimePast(lastToggle + RepeatDelay))
				Toggle();
		}
	}
}
