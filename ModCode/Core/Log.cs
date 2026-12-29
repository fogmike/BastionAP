using System;
using System.Collections.Generic;
using System.IO;

namespace BastionAP
{
	// Class to handle writing various info/warnings/errors to a single log file, with a lock to avoid multi-threaded contention.
	internal static class Log
	{
		private static readonly object Gate = new object();
		private static readonly string LogPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "BastionAP.log");

		// The last error from each guarded task, so a repeating one is written once.
		private static readonly Dictionary<string, string> Failures = new Dictionary<string, string>();

		// Runs a task called from the game, logging any error instead of letting it reach the game. 
		// Use when we don't want to crash the game if some of our own code fails. 
		// Call only from the game thread not the network thread, as it isn't currently thread-safe.
		public static void Guard(string what, Action task)
		{
			try
			{
				task();
			}
			catch (Exception ex)
			{
				string failure = ex.ToString(), last;
				if (Failures.TryGetValue(what, out last) && last == failure) return;
				Failures[what] = failure;
				Write(what + " FAILED: " + failure);
			}
		}

		// Helper method to wipe the log.
		public static void Clear()
		{
			File.WriteAllText(LogPath, "");
		}

		// Called from both the game thread and network threads, hence the lock.
		public static void Write(string message)
		{
			string line = DateTime.Now.ToString("HH:mm:ss.fff") + " " + message;
			lock (Gate)
			{
				Console.WriteLine(line);
				File.AppendAllText(LogPath, line + Environment.NewLine);
			}
		}
	}
}
