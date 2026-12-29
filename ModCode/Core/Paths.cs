using System;
using System.IO;

namespace BastionAP
{
	// Where things are on disk.
	internal static class Paths
	{
		// The Bastion install folder, where BastionAP.exe sits next to Bastion.exe.
		public static readonly string GameFolder = AppDomain.CurrentDomain.BaseDirectory;

		// Everything else belonging to the mod is kept in here.
		public static readonly string ModFolder = Path.Combine(GameFolder, "BastionAP");
	}
}
