using System;
using System.Collections.Generic;
using System.Linq;
using Archipelago.MultiClient.Net.Enums;
using GSGE;
using GSGE.Code.GUI;
using GSGE.Code.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BastionAP
{
	// Pop-up messages in the top right corner while a save is being played: items sent, found and received, and a warning
	// for as long as there is no connection.
	//
	// The messages waiting to be shown are kept in the run record (see ApClient), so none are lost by quitting. The ones on
	// screen are the oldest few of those, and each is removed from the record once it has had its time.
	internal static class Notifications
	{
		// ---- How they behave. Times are in seconds. ----
		private const int MostAtOnce = 5;
		private const float Life = 6f, FadeIn = 0.25f, FadeOut = 1f;
		private const float Gap = 0.2f;     // between one appearing and the next; also how often we look for more

		// ---- How they look. Sizes are for a 1920 by 1080 screen, and shrink or grow with it. ----
		private const float Margin = 30f, Padding = 14f, Spacing = 10f, MostWidth = 520f;

		private static readonly Color Panel = new Color(15, 15, 25);
		private const float PanelOpacity = 0.82f;
		private static readonly Color Plain = Color.White;
		private static readonly Color Warning = new Color(255, 190, 70);

		// The usual Archipelago colours for items.
		private static readonly Color Filler = new Color(0x00, 0xEE, 0xEE);
		private static readonly Color Useful = new Color(0x6D, 0x8B, 0xE8);
		private static readonly Color Progression = new Color(0xAF, 0x99, 0xEF);
		private static readonly Color Trap = new Color(0xFA, 0x80, 0x72);

		// Part of a message, in one colour.
		private struct Span
		{
			public readonly string Text;
			public readonly Color Colour;

			public Span(string text, Color colour)
			{
				Text = text;
				Colour = colour;
			}
		}

		private sealed class Toast
		{
			public Span[] Spans;
			public float Age;
		}

		private static readonly List<Toast> Toasts = new List<Toast>();
		private static string shownRun;         // whose messages those are
		private static Span[] warning;          // or null while all is well
		private static float sinceLook = Gap;
		private static Texture2D blank;
		private static bool broken;

		public static void Apply()
		{
			Game.Patch(Game.Method(typeof(App), "Draw"), typeof(Notifications), postfix: nameof(AfterDraw));
		}

		// Runs once the game has drawn a whole frame, so that we draw on top of it. __0 is the game's clock.
		private static void AfterDraw(GameTime __0)
		{
			// Given up after one failure, rather than filling the log sixty times a second.
			if (broken) return;
			try
			{
				if (!Playing()) return;

				Tick((float)__0.ElapsedGameTime.TotalSeconds);
				Draw();
			}
			catch (Exception ex)
			{
				broken = true;
				Log.Write("Notifications FAILED, and are off until the game is restarted: " + ex);
			}
		}

		// True if a save is being played. Menus opened on top of it count, but not the main menu or a loading screen.
		private static bool Playing()
		{
			if (PlayerManager.getFirstPlayerUnit() == null) return false;
			return !App.getScreenManager().GetScreens().Any(screen => screen is GameStartScreen || screen is LoadingScreen);
		}

		// Moves time on: retires old messages and brings in waiting ones.
		private static void Tick(float seconds)
		{
			foreach (Toast toast in Toasts) toast.Age += seconds;

			// They appear in order and last equally long, so the oldest always goes first.
			while (Toasts.Count > 0 && Toasts[0].Age >= Life)
			{
				Toasts.RemoveAt(0);
				ApClient.DismissNotice(shownRun);
			}

			sinceLook += seconds;
			if (sinceLook < Gap) return;
			sinceLook = 0f;

			warning = CurrentWarning();

			string run;
			Notice[] pending = ApClient.PendingNotices(MostAtOnce, out run);
			// A different save has its own messages.
			if (run != shownRun)
			{
				Toasts.Clear();
				shownRun = run;
			}
			if (Toasts.Count < pending.Length) Toasts.Add(new Toast { Spans = Words(pending[Toasts.Count]) });
		}

		private static Span[] CurrentWarning()
		{
			ConnectionState state = ApClient.State;
			if (state == ConnectionState.Connecting) return new[] { new Span("Connecting...", Warning) };

			if (state == ConnectionState.Connected)
			{
				if (!ApClient.SaveIsForAnotherRun) return null;
				return new[]
				{
					new Span("Wrong slot.", Warning),
					new Span(" Nothing is being sent or received for this save.", Plain),
				};
			}

			return new[]
			{
				new Span(ApClient.Problem == ApClient.ConnectionLost ? "Connection lost." : "Not connected.", Warning),
				new Span(" Connect from the Archipelago Mod menu.", Plain),
			};
		}

		private static Span[] Words(Notice notice)
		{
			var item = new Span(notice.Item, ColourFor(notice.Flags));
			switch (notice.Kind)
			{
				case NoticeKind.Sent:
					return new[] { new Span("Sent ", Plain), item, new Span(" to " + notice.Player, Plain) };
				case NoticeKind.Found:
					return new[] { new Span("Found your ", Plain), item };
				default:
					return notice.Player == null
						? new[] { new Span("Received ", Plain), item }
						: new[] { new Span("Received ", Plain), item, new Span(" from " + notice.Player, Plain) };
			}
		}

		private static Color ColourFor(ItemFlags flags)
		{
			if ((flags & ItemFlags.Advancement) != 0) return Progression;
			if ((flags & ItemFlags.NeverExclude) != 0) return Useful;
			if ((flags & ItemFlags.Trap) != 0) return Trap;
			return Filler;
		}

		// ---- Drawing. ----

		private static void Draw()
		{
			if (warning == null && Toasts.Count == 0) return;

			SpriteBatch batch = App.getScreenManager().SpriteBatch;
			if (blank == null || blank.IsDisposed)
			{
				blank = new Texture2D(batch.GraphicsDevice, 1, 1);
				blank.SetData(new[] { Color.White });
			}

			// The game's picture sits in the middle of the window, which may be a different shape.
			Viewport window = batch.GraphicsDevice.Viewport;
			float scale = GUIConstants.getResolutionScale();
			float right = (window.Width + GUIConstants.SCREEN_WIDTH) / 2f - Margin * scale;
			float top = (window.Height - GUIConstants.SCREEN_HEIGHT) / 2f + Margin * scale;

			batch.Begin(SpriteSortMode.Deferred, BlendState.NonPremultiplied);
			try
			{
				// The warning is always at the top.
				if (warning != null) top = DrawPanel(batch, warning, right, top, scale, 1f);

				foreach (Toast toast in Toasts)
				{
					float opacity = MathHelper.Clamp(Math.Min(toast.Age / FadeIn, (Life - toast.Age) / FadeOut), 0f, 1f);
					top = DrawPanel(batch, toast.Spans, right, top, scale, opacity);
				}
			}
			finally
			{
				batch.End();
			}
		}

		// One message on its dark backing, with its right edge at "right". Returns where the next one starts.
		private static float DrawPanel(SpriteBatch batch, Span[] spans, float right, float top, float scale, float opacity)
		{
			SpriteFont font = AssetManager.getFont(Fonts.UI_TEXT);
			List<List<Span>> lines = Wrap(spans, font, MostWidth);

			float textWidth = lines.Max(line => line.Sum(span => font.MeasureString(span.Text).X));
			float width = (textWidth + 2 * Padding) * scale;
			float height = (lines.Count * font.LineSpacing + 2 * Padding) * scale;
			float left = right - width;

			batch.Draw(blank, new Rectangle((int)left, (int)top, (int)width, (int)height), Fade(Panel, opacity * PanelOpacity));

			var position = new Vector2(left + Padding * scale, top + Padding * scale);
			foreach (List<Span> line in lines)
			{
				float x = position.X;
				foreach (Span span in line)
				{
					batch.DrawString(font, span.Text, new Vector2(x, position.Y), Fade(span.Colour, opacity),
						0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
					x += font.MeasureString(span.Text).X * scale;
				}
				position.Y += font.LineSpacing * scale;
			}
			return top + height + Spacing * scale;
		}

		private static Color Fade(Color colour, float opacity)
		{
			return new Color(colour.R, colour.G, colour.B, (int)(255 * opacity));
		}

		// Breaks a message into lines no wider than "most", keeping each word's colour.
		private static List<List<Span>> Wrap(Span[] spans, SpriteFont font, float most)
		{
			var lines = new List<List<Span>> { new List<Span>() };
			float used = 0f;
			foreach (Span span in spans)
			{
				// Item and player names from other games may use characters this font lacks.
				string[] words = ConnectionScreen.Printable(span.Text, Fonts.UI_TEXT).Split(' ');
				for (int i = 0; i < words.Length; i++)
				{
					// Put back the spaces that splitting took out.
					string word = i < words.Length - 1 ? words[i] + " " : words[i];
					if (word.Length == 0) continue;

					float width = font.MeasureString(word).X;
					if (used + width > most && used > 0f)
					{
						lines.Add(new List<Span>());
						used = 0f;
					}
					lines[lines.Count - 1].Add(new Span(word, span.Colour));
					used += width;
				}
			}
			return lines;
		}
	}
}
