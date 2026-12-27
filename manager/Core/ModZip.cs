using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace ModManager.Core
{
	/// <summary>MOD の zip を、決めたフォルダの中だけに展開する</summary>
	public static class ModZip
	{
		public const int MaxFiles = 5000;
		public const long MaxBytes = 512L * 1024 * 1024;

		/// <summary>展開して、mod.json のあるフォルダを返す。mod.json は、zip のすぐ下か、1 つ下のフォルダにあること</summary>
		public static string Extract(string zip, string target)
		{
			try
			{
				using (ZipArchive archive = ZipFile.OpenRead(zip)) ExtractAll(archive, target);
			}
			catch (Exception error) when (error is InvalidDataException or NotSupportedException or ArgumentException)
			{
				throw new ModException("BadZip");
			}
			var found = new[] { target }.Concat(Directory.GetDirectories(target)).Where(d => File.Exists(Path.Combine(d, Manifest.FileName))).ToList();
			if (found.Count == 0) throw new ModException("NoManifest");
			// zip のすぐ下に mod.json があれば、下のフォルダはその MOD の中身
			if (found[0] != target && found.Count > 1) throw new ModException("ManyMods");
			return found[0];
		}

		private static void ExtractAll(ZipArchive archive, string target)
		{
			Directory.CreateDirectory(target);
			string root = Path.GetFullPath(target).TrimEnd('\\') + "\\";
			var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			long total = 0;
			if (archive.Entries.Count > MaxFiles) throw new ModException("LargeZip");
			foreach (ZipArchiveEntry entry in archive.Entries)
			{
				string name = entry.FullName.Replace('/', '\\');
				bool folder = name.EndsWith("\\", StringComparison.Ordinal);
				string[] parts = name.TrimEnd('\\').Split('\\');
				if (!parts.All(ModStore.ValidFolder)) throw new ModException("UnsafeZip", Shorten(entry.FullName));
				string path = Path.GetFullPath(Path.Combine(root, string.Join("\\", parts)));
				if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new ModException("UnsafeZip", Shorten(entry.FullName));
				if (folder)
				{
					Directory.CreateDirectory(path);
					continue;
				}
				if (!seen.Add(path)) throw new ModException("BadZip");
				Directory.CreateDirectory(Path.GetDirectoryName(path)!);
				using Stream input = entry.Open();
				using var output = new FileStream(path, FileMode.CreateNew);
				byte[] buffer = new byte[81920];
				// 書いてある大きさは信用せず、実際に展開した量で数える
				for (int read; (read = input.Read(buffer, 0, buffer.Length)) > 0;)
				{
					if ((total += read) > MaxBytes) throw new ModException("LargeZip");
					output.Write(buffer, 0, read);
				}
			}
		}

		private static string Shorten(string text) => text.Length > 60 ? text.Substring(0, 60) + "…" : text;
	}
}
