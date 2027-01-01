using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ModManager.Core
{
	public sealed class CatalogMod
	{
		public string Id = "", Folder = "", Version = "", Url = "", Sha256 = "", Page = "";
		public List<string> Game = new List<string>();
		public bool SaveSafe;
		public Dictionary<string, string> Name = new Dictionary<string, string>(), Description = new Dictionary<string, string>();
	}

	/// <summary>配布している MOD の一覧 (リポジトリの catalog.json)。作るのは tools/release.ps1</summary>
	public sealed class Catalog
	{
		public const int Schema = 1;
		public List<CatalogMod> Mods = new List<CatalogMod>();
		/// <summary>ManagerUrl と ManagerSha256 は、1.2.1 までの一覧では空</summary>
		public string ManagerVersion = "", ManagerPage = "", ManagerUrl = "", ManagerSha256 = "";

		/// <param name="allowed">受け付ける URL (配布元のリポジトリの中だけ)</param>
		public static Catalog Parse(string text, Func<string, bool> allowed)
		{
			try
			{
				var map = Json.Object(text);
				if (map.Get("schemaVersion") is not int schema) throw new ModException("BadCatalog");
				if (schema != Schema) throw new ModException("NewCatalog");
				var result = new Catalog();
				foreach (var item in ((object[]?)map.Get("mods") ?? Array.Empty<object>()).OfType<Dictionary<string, object?>>())
				{
					var mod = new CatalogMod
					{
						Id = item.Text("id"), Folder = item.Text("folder"), Version = item.Text("version"), Url = item.Text("url"), Sha256 = item.Text("sha256").ToLowerInvariant(), Page = item.Text("page"),
						Game = item.Texts("game"), SaveSafe = item.Flag("saveSafe", false), Name = item.Languages("name"), Description = item.Languages("description")
					};
					if (!Manifest.ValidId(mod.Id) || !ModStore.ValidFolder(mod.Folder) || mod.Version.Length == 0 || !allowed(mod.Url) || !Regex.IsMatch(mod.Sha256, "^[0-9a-f]{64}$")
						|| (mod.Page.Length > 0 && !allowed(mod.Page)) || result.Mods.Any(m => m.Id == mod.Id))
					{
						throw new ModException("BadCatalog");
					}
					result.Mods.Add(mod);
				}
				if (map.Get("manager") is Dictionary<string, object?> manager)
				{
					result.ManagerVersion = manager.Text("version");
					result.ManagerPage = manager.Text("page");
					result.ManagerUrl = manager.Text("url");
					result.ManagerSha256 = manager.Text("sha256").ToLowerInvariant();
					if (!allowed(result.ManagerPage) || (result.ManagerUrl.Length > 0 && (!allowed(result.ManagerUrl) || !Regex.IsMatch(result.ManagerSha256, "^[0-9a-f]{64}$")))) throw new ModException("BadCatalog");
				}
				return result;
			}
			catch (Exception error) when (error is FormatException or InvalidCastException)
			{
				throw new ModException("BadCatalog");
			}
		}
	}
}
