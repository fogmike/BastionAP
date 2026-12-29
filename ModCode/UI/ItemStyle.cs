using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Archipelago.MultiClient.Net.Enums;
using GSGE;
using GSGE.Code.Helpers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
// Windows' own imaging. Given a short name because it has its own Point, Rectangle and Color.
using Drawing = System.Drawing;

namespace BastionAP
{
	// How an item looks, depending on its classification: its colour, and its icon.
	internal static class ItemStyle
	{
		public enum Class { Progression, Useful, Trap, Filler }

		// The usual Archipelago colours for items, in the order of Class.
		private static readonly Color[] Colours =
		{
			new Color(0xAF, 0x99, 0xEF), new Color(0x6D, 0x8B, 0xE8), new Color(0xFA, 0x80, 0x72), new Color(0x00, 0xEE, 0xEE),
		};

		// Loaded when first wanted. A null means the file could not be used.
		private static readonly Dictionary<Class, TextureHandle?> Icons = new Dictionary<Class, TextureHandle?>();

		// An item with more than one classification counts as the first of these that applies.
		public static Class ClassOf(ItemFlags flags)
		{
			if ((flags & ItemFlags.Advancement) != 0) return Class.Progression;
			if ((flags & ItemFlags.NeverExclude) != 0) return Class.Useful;
			if ((flags & ItemFlags.Trap) != 0) return Class.Trap;
			return Class.Filler;
		}

		public static Color Colour(ItemFlags flags)
		{
			return Colours[(int)ClassOf(flags)];
		}

		// Our own icon, from ap_progression.png and so on in the mod's folder. Null if it is missing or unreadable.
		public static TextureHandle? Icon(ItemFlags flags)
		{
			Class kind = ClassOf(flags);
			TextureHandle? icon;
			if (Icons.TryGetValue(kind, out icon)) return icon;

			string path = Path.Combine(Paths.ModFolder, "ap_" + kind.ToString().ToLowerInvariant() + ".png");
			try
			{
				int width, height;
				byte[] pixels = ReadPicture(path, out width, out height);
				var texture = new Texture2D(App.getScreenManager().SpriteBatch.GraphicsDevice, width, height);
				texture.SetData(pixels);
				// The game expects to be told where in a larger sheet a picture is. Ours is the whole of its own.
				var whole = new Rectangle(0, 0, width, height);
				icon = new TextureHandle(texture, new AtlasMap(whole, Point.Zero, new Point(width, height), Vector2.One));
			}
			catch (Exception ex)
			{
				Log.Write("Could not load the icon " + path + ": " + ex.Message);
				icon = null;
			}
			Icons[kind] = icon;
			return icon;
		}

		// A PNG's pixels as a texture wants them: row by row, each pixel red, green, blue, then opacity.
		// We can't use FNA's own loader, which needs a library that Bastion doesn't come with.
		// The game draws with "non-premultiplied" transparency, which is what a PNG holds, so nothing else needs converting.
		private static byte[] ReadPicture(string path, out int width, out int height)
		{
			using (var picture = new Drawing.Bitmap(path))
			{
				width = picture.Width;
				height = picture.Height;
				var pixels = new byte[width * height * 4];

				Drawing.Imaging.BitmapData data = picture.LockBits(new Drawing.Rectangle(0, 0, width, height),
					Drawing.Imaging.ImageLockMode.ReadOnly, Drawing.Imaging.PixelFormat.Format32bppArgb);
				try
				{
					for (int row = 0; row < height; row++)
						Marshal.Copy(IntPtr.Add(data.Scan0, row * data.Stride), pixels, row * width * 4, width * 4);
				}
				finally
				{
					picture.UnlockBits(data);
				}

				// Windows hands these over with blue before red, so swap them.
				for (int i = 0; i < pixels.Length; i += 4)
				{
					byte blue = pixels[i];
					pixels[i] = pixels[i + 2];
					pixels[i + 2] = blue;
				}
				return pixels;
			}
		}
	}
}
