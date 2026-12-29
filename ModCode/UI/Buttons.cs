using GSGE;
using GSGE.Code.GUI;
using Microsoft.Xna.Framework;

namespace BastionAP
{
	// Small jobs on the game's buttons that several of our menus share.
	internal static class Buttons
	{
		// The game's own "can't press this" grey, half transparent.
		private static readonly Color Greyed = new Color(0.1f, 0.1f, 0.1f, 0.5f);

		// A greyed button can't be selected or pressed.
		public static void SetEnabled(GUIComponentButton button, bool enabled)
		{
			if (enabled) button.enable();
			else button.disable();
			button.setTextColor(enabled ? GUIConstants.UNSELECTED_TEXT_COLOR : Greyed);
		}

		// The name of the method run when this is pressed, or null if pressing it does nothing.
		// The game's menu buttons are told apart this way, which works in every language.
		public static string ActionOf(GUIComponent component)
		{
			return component.OnActivated == null ? null : component.OnActivated.Method.Name;
		}
	}
}
