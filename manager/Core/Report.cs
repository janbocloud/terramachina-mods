using System;
using System.Collections.Generic;
using System.Linq;

namespace ModManager.Core
{
	/// <summary>GitHub の Issues に書く、バグ報告の下書き</summary>
	public static class Report
	{
		// GitHub が受け付ける URL の長さ (約 8,000 文字) に収める
		private const int MaxUrl = 7000;

		public delegate string Words(string key, params object[] args);

		/// <summary>環境の欄。フォルダの場所や利用者名は入れない</summary>
		public static List<string> Lines(string manager, IEnumerable<InstalledMod> mods, Words words)
		{
			var lines = new List<string> { words("ReportManager", manager) };
			lines.AddRange(mods.Select(m => words("ReportMod", m.Id.Length > 0 ? m.Id : "?", m.Version, words(m.Problem != null ? "BadgeBroken" : m.Active ? "On" : "Off"))));
			return lines;
		}

		public static string Url(string page, string target, string manager, IEnumerable<InstalledMod> mods, Words words)
		{
			List<string> lines = Lines(manager, mods, words);
			for (int keep = lines.Count; ; keep--)
			{
				IEnumerable<string> shown = lines.Take(keep);
				if (keep < lines.Count) shown = shown.Concat(new[] { words("ReportMore", lines.Count - keep) });
				string url = page + "/issues/new?title=" + Uri.EscapeDataString("[" + target + "] ") + "&body=" + Uri.EscapeDataString(words("ReportBody") + string.Concat(shown.Select(l => "- " + l + "\n")));
				if (url.Length <= MaxUrl || keep <= 1) return url;
			}
		}
	}
}
