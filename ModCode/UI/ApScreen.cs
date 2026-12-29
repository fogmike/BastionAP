using GSGE;
using GSGE.Code.GUI;
using Microsoft.Xna.Framework;

namespace BastionAP
{
	// The frame shared by our own menu screens: a title and a Back button, in the style of the game's Help and Options.
	//
	// The game's MainMenuScreen calls createComponents while it is still being constructed, so anything a screen needs in
	// AddContent must not be set up in that screen's constructor.
	internal abstract class ApScreen : MainMenuScreen
	{
		protected ApScreen(ScreenManager screenManager) : base(screenManager)
		{
		}

		protected abstract string Heading { get; }

		// Each screen adds its own buttons and text here.
		protected virtual void AddContent()
		{
		}

		protected sealed override void createComponents()
		{
			m_titleText = createTitleText(this);
			m_titleText.setLocation(new Vector2(960f, 172f));
			m_titleText.setText(Heading);
			AddContent();
			setupControls();
		}

		// The Back prompt (and Confirm, for controllers). Rebuilt if the player switches between mouse and controller.
		protected override void setupControls()
		{
			base.setupControls();
			m_cancelButton = createCancelButton(this);
			m_cancelButton.setText(GameDataManager.getDisplayName("Shell_Back"));
			m_cancelButton.setPressSound("MenuBack");
			m_cancelButton.OnActivated = ExitScreen;
			if (!ConfigOptions.UseMouse) m_confirmButton = createConfirmButton(this);
		}

		public override void onControlSchemeChanged()
		{
			base.onControlSchemeChanged();
			setupControls();
			scaleForResolution(m_cancelButton);
			scaleForResolution(m_confirmButton);
			scaleForResolution(m_xButton);
			scaleForResolution(m_yButton);
		}
	}
}
