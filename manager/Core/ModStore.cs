using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ModManager.Core
{
	/// <summary>入っている MOD (1 フォルダ = 1 つ)</summary>
	public sealed class InstalledMod
	{
		public string Path = "", Id = "", Version = "";
		public bool Active; // mods にある (mods-disabled ではない)
		public bool ManifestEnabled = true; // mod.json の enabled
		public List<string> Dependencies = new List<string>();
		public Dictionary<string, string> Name = new Dictionary<string, string>(), Description = new Dictionary<string, string>(); // info.json にあるとき
		public ModException? Problem; // 読めない理由
		public string Folder => System.IO.Path.GetFileName(Path);
	}

	/// <summary>
	/// MOD のフォルダの操作。無効にした MOD は、mods のとなりの mods-disabled に移す
	/// (mod.json の enabled を書き換えると中身が変わり、マルチプレイで同じ MOD と見なされなくなるため)。
	/// 展開や入れ替えは、となりの mods-work で行う。ゲームは mods しか見ないので、途中のものを読まれない
	/// </summary>
	public sealed class ModStore
	{
		private const string RestoreFile = "restore.txt";
		private readonly Action<string> recycle;
		private readonly Func<bool> gameRunning;

		public ModStore(string mods, Func<bool> gameRunning, Action<string> recycle)
		{
			Mods = System.IO.Path.GetFullPath(mods).TrimEnd('\\');
			string parent = System.IO.Path.GetDirectoryName(Mods) ?? throw new ArgumentException("mods");
			string name = System.IO.Path.GetFileName(Mods);
			Disabled = System.IO.Path.Combine(parent, name + "-disabled");
			Work = System.IO.Path.Combine(parent, name + "-work");
			this.gameRunning = gameRunning;
			this.recycle = recycle;
		}

		public string Mods { get; }
		public string Disabled { get; }
		public string Work { get; }

		/// <summary>Windows で使えるフォルダ・ファイルの名前か (「..」や CON などを除く)</summary>
		public static bool ValidFolder(string name)
			=> name.Length > 0 && name.Length <= 120 && name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) < 0 && !name.EndsWith(".", StringComparison.Ordinal)
				&& name.Trim() == name && !Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\..*)?$", RegexOptions.IgnoreCase);

		public List<InstalledMod> List()
			=> new[] { (Mods, true), (Disabled, false) }.Where(r => Directory.Exists(r.Item1)).SelectMany(r => Directory.GetDirectories(r.Item1).Select(d => Read(d, r.Item2)))
				.OrderBy(m => m.Id.Length > 0 ? m.Id : m.Folder, StringComparer.OrdinalIgnoreCase).ThenByDescending(m => m.Active).ToList();

		private static InstalledMod Read(string folder, bool active)
		{
			var mod = new InstalledMod { Path = folder, Active = active };
			try
			{
				Manifest manifest = Manifest.Read(folder);
				mod.Id = manifest.Id;
				mod.Version = manifest.Version;
				mod.ManifestEnabled = manifest.Enabled;
				mod.Dependencies = manifest.Dependencies;
				(mod.Name, mod.Description) = Info(folder);
			}
			catch (ModException error)
			{
				mod.Problem = error;
			}
			catch (Exception error) when (error is IOException or UnauthorizedAccessException)
			{
				mod.Problem = new ModException("FileError", error.Message);
			}
			return mod;
		}

		/// <summary>MOD の名前と説明 (info.json)。無くても、読めなくても、MOD は使える</summary>
		private static (Dictionary<string, string>, Dictionary<string, string>) Info(string folder)
		{
			try
			{
				string path = System.IO.Path.Combine(folder, "info.json");
				if (File.Exists(path))
				{
					var map = Json.Object(File.ReadAllText(path));
					return (map.Languages("name"), map.Languages("description"));
				}
			}
			catch (Exception error) when (error is FormatException or IOException or UnauthorizedAccessException)
			{
			}
			return (new Dictionary<string, string>(), new Dictionary<string, string>());
		}

		/// <summary>前の入れ替えが途中で終わっていたら、元の MOD を戻してから、作業用のフォルダを消す</summary>
		public void Recover()
		{
			if (!Directory.Exists(Work) || gameRunning()) return;
			foreach (string job in Directory.GetDirectories(Work))
			{
				string note = System.IO.Path.Combine(job, RestoreFile), old = System.IO.Path.Combine(job, "old");
				if (File.Exists(note) && Directory.Exists(old))
				{
					string target = System.IO.Path.GetFullPath(File.ReadAllText(note).Trim());
					string? parent = System.IO.Path.GetDirectoryName(target);
					if (!Same(parent, Mods) && !Same(parent, Disabled)) continue;
					if (!Directory.Exists(target)) Directory.Move(old, target);
				}
				Clean(job);
			}
			if (!Directory.EnumerateFileSystemEntries(Work).Any()) Directory.Delete(Work);
		}

		/// <summary>zip を調べて、作業用のフォルダに展開する。入れるのは Install、やめるときは Dispose</summary>
		public Staged Stage(string zip, string? folder = null)
		{
			string job = System.IO.Path.Combine(Work, Guid.NewGuid().ToString("N"));
			try
			{
				string root = ModZip.Extract(zip, System.IO.Path.Combine(job, "new"));
				Manifest manifest = Manifest.Read(root);
				string inside = System.IO.Path.GetFileName(root);
				return new Staged(this, job, root, manifest, folder ?? (inside == "new" ? manifest.Id : inside));
			}
			catch
			{
				Drop(job);
				throw;
			}
		}

		public sealed class Staged : IDisposable
		{
			private readonly ModStore store;
			internal readonly string Job, Root, Folder;

			internal Staged(ModStore store, string job, string root, Manifest manifest, string folder)
			{
				this.store = store;
				Job = job;
				Root = root;
				Manifest = manifest;
				Folder = folder;
			}

			public Manifest Manifest { get; }

			public void Dispose() => store.Drop(Job);
		}

		/// <summary>入れる。同じ ID の MOD があれば入れ替え、無効のままなら無効のほうに入れる。失敗したら元に戻す</summary>
		public void Install(Staged staged)
		{
			Guard();
			List<InstalledMod> same = List().Where(m => m.Id == staged.Manifest.Id).ToList();
			if (same.Count > 1) throw new ModException("Duplicate", staged.Manifest.Id);
			string target = same.Count == 1 ? same[0].Path : Free(Mods, staged.Folder, staged.Manifest.Id);
			Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
			string old = System.IO.Path.Combine(staged.Job, "old");
			if (same.Count == 1)
			{
				File.WriteAllText(System.IO.Path.Combine(staged.Job, RestoreFile), target);
				Move(target, old);
			}
			try
			{
				Move(staged.Root, target);
			}
			catch
			{
				if (Directory.Exists(old) && !Directory.Exists(target)) Directory.Move(old, target);
				throw;
			}
		}

		public void SetActive(InstalledMod mod, bool active)
		{
			Guard();
			if (mod.Active == active) return;
			string root = active ? Mods : Disabled;
			if (active && List().Any(m => m.Active && m.Id == mod.Id)) throw new ModException("Duplicate", mod.Id);
			Directory.CreateDirectory(root);
			Move(mod.Path, Free(root, mod.Folder, mod.Id));
		}

		/// <summary>ごみ箱へ移す</summary>
		public void Remove(InstalledMod mod)
		{
			Guard();
			string? parent = System.IO.Path.GetDirectoryName(mod.Path);
			if (!Same(parent, Mods) && !Same(parent, Disabled)) throw new ModException("FileError", mod.Path);
			try
			{
				recycle(mod.Path);
			}
			catch (Exception error) when (error is IOException or UnauthorizedAccessException or OperationCanceledException)
			{
				throw new ModException("FileError", error.Message);
			}
		}

		private void Guard()
		{
			if (gameRunning()) throw new ModException("GameRunning");
		}

		// 空いているフォルダの名前。別の MOD が使っているときは ID にする
		private static string Free(string root, string folder, string id)
		{
			foreach (string name in new[] { folder, id }.Concat(Enumerable.Range(2, 98).Select(n => id + "-" + n)))
			{
				string path = System.IO.Path.Combine(root, name);
				if (ValidFolder(name) && !Directory.Exists(path) && !File.Exists(path)) return path;
			}
			throw new ModException("FileError", folder);
		}

		private static void Move(string from, string to)
		{
			try
			{
				Directory.Move(from, to);
			}
			catch (Exception error) when (error is IOException or UnauthorizedAccessException)
			{
				throw new ModException("FileError", error.Message);
			}
		}

		// 元の MOD が戻っていないうちは、控えを消さない (次の Recover で戻す)
		private void Drop(string job)
		{
			try
			{
				string note = System.IO.Path.Combine(job, RestoreFile);
				if (File.Exists(note) && !Directory.Exists(File.ReadAllText(note).Trim())) return;
				Clean(job);
				if (Directory.Exists(Work) && !Directory.EnumerateFileSystemEntries(Work).Any()) Directory.Delete(Work);
			}
			catch (Exception error) when (error is IOException or UnauthorizedAccessException)
			{
				// 使用中で消せなくても、入れ替えは済んでいる。次に起動したときに消す
			}
		}

		private static void Clean(string job)
		{
			if (Directory.Exists(job)) Directory.Delete(job, true);
		}

		private static bool Same(string? a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
	}
}
