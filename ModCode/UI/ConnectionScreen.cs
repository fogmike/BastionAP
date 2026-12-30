using System;
using System.Linq;
using GSGE;
using GSGE.Code.GUI;
using GSGE.Code.GUI.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using SDL2;

namespace BastionAP
{
	// Sets the connection details, and connects or disconnects.
	internal sealed class ConnectionScreen : ApScreen
	{
		// One line of the form: a button that, once pressed, takes typing.
		private sealed class Field
		{
			public string Label;
			public Func<string> Read;
			public Action<string> Write;
			public bool Hidden;          // shown as stars
			public bool DigitsOnly;
			public GUIComponentButton Button;
		}

		private const int MaxLength = 100;       // the most that can be typed
		private const int MaxShown = 28;         // the most of a value shown on its line
		private const char Backspace = '\b', Paste = (char)22;   // how FNA reports these keys

		// These are filled in by AddContent, which runs during construction.
		private Field[] fields;
		private GUIComponentButton connectButton;
		private GUIComponentTextWithSymbols status;

		private Field editing;
		private string beforeEditing;

		public ConnectionScreen(ScreenManager screenManager) : base(screenManager)
		{
		}

		protected override string Heading
		{
			get { return "Connection"; }
		}

		private static Settings Saved
		{
			get { return ModMenu.Settings; }
		}

		protected override void AddContent()
		{
			fields = new[]
			{
				new Field { Label = "Host", Read = () => Saved.Host, Write = v => Saved.Host = v },
				new Field { Label = "Port", Read = () => Saved.Port, Write = v => Saved.Port = v, DigitsOnly = true },
				new Field { Label = "Slot Name", Read = () => Saved.Slot, Write = v => Saved.Slot = v },
				new Field { Label = "Password", Read = () => Saved.Password, Write = v => Saved.Password = v, Hidden = true },
			};

			Vector2 location = getOptionStartLocation();
			foreach (Field field in fields)
			{
				Field current = field;   // so that each button remembers its own field
				field.Button = createOptionButton(field.Label, location, () => StartEditing(current));
				location.Y += OPTION_BUTTON_SPACING;
			}

			location.Y += OPTION_BUTTON_SPACING / 2;
			connectButton = createOptionButton("Connect", location, PressConnect);
			location.Y += OPTION_BUTTON_SPACING + 24f;

			status = new GUIComponentTextWithSymbols(location);
			status.setFont(Fonts.UI_TEXT);
			status.setTextColor(Color.Black);
			status.setJustification(Justification.CENTER);
			status.MaxWidth = 560f;   // the game scales this to the screen size itself
			addComponent(status);

			Refresh();
			selectComponent(ApClient.State == ConnectionState.Disconnected ? fields[0].Button : connectButton);
		}

		private void PressConnect()
		{
			if (ApClient.State == ConnectionState.Connected)
			{
				ApClient.Disconnect();
				return;
			}
			Saved.Save();
			ApClient.Connect(Saved);
		}

		public override void Update(GameTime gameTime, bool otherScreenHasFocus, bool coveredByOtherScreen)
		{
			base.Update(gameTime, otherScreenHasFocus, coveredByOtherScreen);
			Log.Guard("Updating the Connection screen", Refresh);
		}

		// Brings every line up to date, as the connection can change at any moment.
		private void Refresh()
		{
			ConnectionState state = ApClient.State;

			foreach (Field field in fields)
			{
				string value = field.Read();
				if (field.Hidden) value = new string('*', value.Length);
				// Show the end of a long value, which is where the typing happens.
				if (value.Length > MaxShown) value = "..." + value.Substring(value.Length - MaxShown);
				if (field == editing) value += "_";

				field.Button.setText(Printable(field.Label + ": " + value, Fonts.SUBTITLES));
				// The details are locked while they are in use.
				Buttons.SetEnabled(field.Button, state == ConnectionState.Disconnected);
			}

			connectButton.setText(state == ConnectionState.Connected ? "Disconnect"
				: state == ConnectionState.Connecting ? "Connecting..."
				: "Connect");
			Buttons.SetEnabled(connectButton, state != ConnectionState.Connecting);

			// The game's text box only starts a new line at a backslash followed by "n", not at a real line break.
			// Given a real one, it loses count of its lines and draws them over each other.
			status.setText(string.Join(@"\n", StatusText(state).Split('\n').Select(line => Printable(line, Fonts.UI_TEXT))));
		}

		private static string StatusText(ConnectionState state)
		{
			if (state == ConnectionState.Connecting) return "Connecting...";

			if (state == ConnectionState.Connected)
			{
				string text = "Connected to " + ApClient.LiveRun;
				if (ApClient.SaveIsForAnotherRun)
					text += "\nThe loaded save belongs to a different run. Disconnect and connect to the right one, or start a New AP Run.";
				return text;
			}

			string problem = ApClient.Problem;
			if (problem == null) return "Not connected";
			problem = problem.Replace("\r", "").Replace('\n', ' ');
			if (problem.Length > 220) problem = problem.Substring(0, 220) + "...";
			return "Not connected\n" + problem;
		}

		// The game crashes on drawing a character its font lacks, so swap those for "?".
		internal static string Printable(string text, string fontName)
		{
			var known = AssetManager.getFont(fontName).Characters;
			return new string(text.Select(c => c == '\n' || known.Contains(c) ? c : '?').ToArray());
		}

		// ---- Typing. ----

		private void StartEditing(Field field)
		{
			StopEditing(true);
			editing = field;
			beforeEditing = field.Read();
			field.Button.forceSelected();
			TextInputEXT.TextInput += OnTyped;
			TextInputEXT.StartTextInput();
		}

		// "keep" is false to put back what was there before.
		private void StopEditing(bool keep)
		{
			if (editing == null) return;

			TextInputEXT.TextInput -= OnTyped;
			editing.Button.unforceSelected();
			if (!keep) editing.Write(beforeEditing);
			else if (!editing.Hidden) editing.Write(editing.Read().Trim());
			editing = null;
		}

		// Called by FNA once for each character typed.
		private void OnTyped(char typed)
		{
			if (editing == null) return;
			string value = editing.Read();

			if (typed == Backspace)
			{
				if (value.Length > 0) value = value.Substring(0, value.Length - 1);
			}
			else
			{
				string added = typed == Paste ? SDL.SDL_GetClipboardText() ?? "" : typed.ToString();
				bool digits = editing.DigitsOnly;
				value += new string(added.Where(c => !char.IsControl(c) && (!digits || char.IsDigit(c))).ToArray());
			}

			editing.Write(value.Length > MaxLength ? value.Substring(0, MaxLength) : value);
		}

		// While typing, keys belong to the field rather than the menu.
		public override void HandleInput(InputHandler input)
		{
			if (editing != null)
			{
				if (input.wasKeyPressed(Keys.Escape))
				{
					StopEditing(false);
					return;
				}
				if (input.wasKeyPressed(Keys.Enter) || input.wasKeyPressed(Keys.Tab))
				{
					StopEditing(true);
					return;
				}
				// A click or a controller press finishes the typing, then does its usual job.
				if (!input.wasSelectPressed() && !input.wasCancelPressed()) return;
				StopEditing(true);
			}
			base.HandleInput(input);
		}

		// Leaving the screen keeps what was typed.
		protected override void onExit()
		{
			StopEditing(true);
			Saved.Save();
			base.onExit();
		}
	}
}
