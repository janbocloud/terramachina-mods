using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ModManager.Core
{
	/// <summary>MOD の mod.json。決まりはゲームの ModRuntime.ValidateManifest と同じ</summary>
	public sealed class Manifest
	{
		public const string FileName = "mod.json";
		private static readonly Regex IdRule = new Regex("^[a-z0-9][a-z0-9._-]{0,95}$", RegexOptions.CultureInvariant);

		public string Id { get; private set; } = "";
		public string Version { get; private set; } = "";
		public bool Enabled { get; private set; } = true;
		public List<string> Dependencies { get; private set; } = new List<string>();

		public static bool ValidId(string id) => IdRule.IsMatch(id) && !id.EndsWith("\n", StringComparison.Ordinal);

		public static Manifest Read(string folder)
		{
			string path = Path.Combine(folder, FileName);
			if (!File.Exists(path)) throw new ModException("NoManifest");
			try
			{
				var map = Json.Object(File.ReadAllText(path));
				var result = new Manifest
				{
					Id = map.Text("id"), Version = map.Text("version", "1.0.0"), Enabled = map.Flag("enabled", true), Dependencies = map.Texts("dependencies")
				};
				if ((map.Get("schemaVersion") ?? 1) is not 1) throw new ModException("ManifestSchema");
				if (!ValidId(result.Id) || string.IsNullOrWhiteSpace(result.Version) || result.Version.Length > 64 || result.Dependencies.Any(d => !ValidId(d) || d == result.Id))
				{
					throw new ModException("BadManifest");
				}
				string assembly = map.Text("assembly");
				if ((assembly.Length == 0) != (map.Text("entryType").Length == 0) || (assembly.Length > 0 && !assembly.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)))
				{
					throw new ModException("BadManifest");
				}
				foreach (string file in new[] { assembly, map.Text("data") }.Where(f => f.Length > 0))
				{
					if (!Inside(folder, file)) throw new ModException("MissingFile", file);
				}
				return result;
			}
			catch (Exception error) when (error is FormatException or ArgumentException or NotSupportedException)
			{
				throw new ModException("BadManifest");
			}
		}

		private static bool Inside(string folder, string file)
		{
			string root = Path.GetFullPath(folder).TrimEnd('\\') + "\\";
			string path = Path.GetFullPath(Path.Combine(root, file));
			return !Path.IsPathRooted(file) && path.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(path);
		}

		/// <summary>版の新しさを比べる。数字は数として比べ (1.10 は 1.9 より新しい)、「-beta」などの付いた版は、付かない版より古い</summary>
		public static int Compare(string a, string b)
		{
			string[] x = a.Split(new[] { '+' }, 2)[0].Split(new[] { '-' }, 2), y = b.Split(new[] { '+' }, 2)[0].Split(new[] { '-' }, 2);
			int found = Parts(x[0], y[0]);
			if (found != 0) return found;
			if (x.Length != y.Length) return y.Length - x.Length;
			return x.Length == 1 ? 0 : Parts(x[1], y[1]);
		}

		private static int Parts(string a, string b)
		{
			string[] x = a.TrimStart('v', 'V').Split('.'), y = b.TrimStart('v', 'V').Split('.');
			for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
			{
				string p = i < x.Length ? x[i] : "0", q = i < y.Length ? y[i] : "0";
				int found = long.TryParse(p, out long m) && long.TryParse(q, out long n) ? m.CompareTo(n) : string.CompareOrdinal(p, q);
				if (found != 0) return found;
			}
			return 0;
		}
	}
}
