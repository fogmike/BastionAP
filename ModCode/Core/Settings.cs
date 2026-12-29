using System;
using System.IO;

namespace BastionAP
{
	// The mod's own settings, kept in BastionAP.cfg as "name=value" lines. They are set from the Archipelago Mod menus.
	internal sealed class Settings
	{
		public string Host = "localhost";
		public string Port = "38281";
		public string Slot = "";
		public string Password = "";
		public bool NoSweat;

		private static string FilePath
		{
			get { return Path.Combine(Paths.ModFolder, "BastionAP.cfg"); }
		}

		// A separate copy, so that editing one does not change the other.
		public Settings Copy()
		{
			return (Settings)MemberwiseClone();
		}

		// The saved settings, or the defaults for anything not saved yet.
		public static Settings Load()
		{
			var settings = new Settings();
			try
			{
				if (!File.Exists(FilePath)) return settings;

				foreach (string line in File.ReadAllLines(FilePath))
				{
					int split = line.IndexOf('=');
					if (split <= 0) continue;

					string value = line.Substring(split + 1);
					switch (line.Substring(0, split).Trim().ToLowerInvariant())
					{
						case "host": settings.Host = value.Trim(); break;
						case "port": settings.Port = value.Trim(); break;
						case "slot": settings.Slot = value.Trim(); break;
						case "password": settings.Password = value; break;
						case "nosweat": settings.NoSweat = value.Trim().Equals("true", StringComparison.OrdinalIgnoreCase); break;
					}
				}
			}
			catch (Exception ex)
			{
				Log.Write("Reading BastionAP.cfg FAILED: " + ex);
			}
			return settings;
		}

		public void Save()
		{
			try
			{
				File.WriteAllLines(FilePath, new[]
				{
					"host=" + Host, "port=" + Port, "slot=" + Slot, "password=" + Password,
					"nosweat=" + (NoSweat ? "true" : "false")
				});
			}
			catch (Exception ex)
			{
				Log.Write("Writing BastionAP.cfg FAILED: " + ex);
			}
		}
	}
}
