using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using ModManager.Core;

Console.OutputEncoding = Encoding.UTF8;
string root = Path.Combine(Path.GetTempPath(), "tm-manager-test-" + Guid.NewGuid().ToString("N"));
int count = 0, failed = 0;
void Check(string name, bool ok) { count++; if (ok) return; failed++; Console.WriteLine("NG " + name); }
string Reason(Action act) { try { act(); return ""; } catch (ModException e) { return e.Reason; } }
string Json(string id, string version, string more = "") => $"{{\"schemaVersion\":1,\"id\":\"{id}\",\"version\":\"{version}\"{more}}}";
int zips = 0;
string Zip(params (string Name, string Text)[] files)
{
	string path = Path.Combine(root, $"z{++zips}.zip");
	using var file = new FileStream(path, FileMode.Create);
	using var zip = new ZipArchive(file, ZipArchiveMode.Create);
	foreach (var (name, text) in files) using (var w = new StreamWriter(zip.CreateEntry(name).Open())) w.Write(text);
	return path;
}
try
{
	Directory.CreateDirectory(root);
	bool running = false;
	var recycled = new List<string>();
	var store = new ModStore(Path.Combine(root, "user", "mods"), () => running, p => { recycled.Add(p); Directory.Delete(p, true); });
	void Add(string zip, string? folder = null) { using var s = store.Stage(zip, folder); store.Install(s); }
	string State() => string.Join(" ", store.List().Select(m => $"{m.Folder}:{m.Id}@{m.Version}{(m.Active ? "" : "-")}{m.Problem?.Reason}"));
	bool NoWork() => !Directory.Exists(store.Work);

	Check("攻略サイトの MOD のページ", Wiki.ModPage("save-copy", true) == "https://terra-machina.janbocloud.com/mods/save-copy/" && Wiki.ModPage("save-copy", false) == "https://terra-machina.janbocloud.com/en/mods/save-copy/");
	string Hash(char c) => new string(c, 64);
	string ManagerJson(string more) => "{\"schemaVersion\":1,\"mods\":[],\"manager\":{\"version\":\"9.0.0\",\"page\":\"https://ok/p\"" + more + "}}";
	Catalog ReadManager(string more) => Catalog.Parse(ManagerJson(more), u => u.StartsWith("https://ok/"));
	Check("管理ツールの URL のない一覧", ReadManager("").ManagerUrl == "");
	Check("管理ツールの URL のある一覧", ReadManager(",\"url\":\"https://ok/a.exe\",\"sha256\":\"" + Hash('A') + "\"") is { ManagerUrl: "https://ok/a.exe" } m && m.ManagerSha256 == Hash('a'));
	Check("配布元の外の管理ツール", Reason(() => ReadManager(",\"url\":\"https://ng/a.exe\",\"sha256\":\"" + Hash('a') + "\"")) == "BadCatalog");
	Check("SHA-256 のない管理ツール", Reason(() => ReadManager(",\"url\":\"https://ok/a.exe\"")) == "BadCatalog");

	string app = Path.Combine(root, "app.exe");
	string AppState() => string.Join(",", new[] { app, SelfUpdate.NewFile(app), SelfUpdate.OldFile(app) }.Select(f => File.Exists(f) ? File.ReadAllText(f) : "-"));
	File.WriteAllText(app, "1");
	File.WriteAllText(SelfUpdate.NewFile(app), "2");
	SelfUpdate.Swap(app);
	Check("exe の入れ替え", AppState() == "2,-,1");
	SelfUpdate.Undo(app);
	Check("exe を戻す", AppState() == "1,-,-");
	File.WriteAllText(SelfUpdate.NewFile(app), "2");
	SelfUpdate.Swap(app);
	// 実行中の exe と同じで、名前は変えられるが消せない状態
	using (new FileStream(app, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete)) SelfUpdate.Undo(app);
	Check("使用中の exe でも戻す", File.ReadAllText(app) == "1" && !File.Exists(SelfUpdate.OldFile(app)));
	SelfUpdate.Clean(app, 1);
	bool failedSwap = false;
	try { SelfUpdate.Swap(app); } catch (IOException) { failedSwap = true; }
	Check("新しい exe がないときは元のまま", failedSwap && AppState() == "1,-,-");
	File.WriteAllText(SelfUpdate.NewFile(app), "2");
	SelfUpdate.Swap(app);
	SelfUpdate.Clean(app, 1);
	Check("入れ替えの残りを消す", AppState() == "2,-,-");
	File.Delete(app);
	Check("開き直すときの引数", SelfUpdate.Arguments(new[] { "--mods", "C:\\a b\\" }) == "\"--mods\" \"C:\\a b\\\\\"");

	Check("空", State() == "");
	Add(Zip(("a-mod/mod.json", Json("a.mod", "1.0.0")), ("a-mod/x/y.txt", "1")));
	Check("フォルダ入りの zip", State() == "a-mod:a.mod@1.0.0" && File.Exists(Path.Combine(store.Mods, "a-mod", "x", "y.txt")) && NoWork());
	Add(Zip(("mod.json", Json("b.mod", "1.0")), ("sub/mod.json", "{}")));
	Check("すぐ下に mod.json のある zip", State() == "a-mod:a.mod@1.0.0 b.mod:b.mod@1.0");
	Add(Zip(("other/mod.json", Json("a.mod", "1.1.0"))));
	Check("更新 (フォルダの名前はそのまま、古いファイルは残らない)", State() == "a-mod:a.mod@1.1.0 b.mod:b.mod@1.0" && !Directory.Exists(Path.Combine(store.Mods, "a-mod", "x")) && NoWork());
	store.SetActive(store.List()[0], false);
	Check("無効", State() == "a-mod:a.mod@1.1.0- b.mod:b.mod@1.0");
	Add(Zip(("mod.json", Json("a.mod", "1.2.0"))));
	Check("無効のまま更新", State() == "a-mod:a.mod@1.2.0- b.mod:b.mod@1.0");
	store.SetActive(store.List()[0], true);
	Check("有効", State() == "a-mod:a.mod@1.2.0 b.mod:b.mod@1.0");
	Add(Zip(("a-mod/mod.json", Json("c.mod", "1"))));
	Check("別の MOD と同じフォルダの名前", State() == "a-mod:a.mod@1.2.0 b.mod:b.mod@1.0 c.mod:c.mod@1");

	// 名前 (info.json)。壊れていても MOD は使える
	Add(Zip(("mod.json", Json("b.mod", "1.0")), ("info.json", "{\"name\":{\"ja\":\"試し\"},\"description\":{\"ja\":\"説明\"},\"game\":[\"v1\"]}")));
	Check("名前", store.List()[1] is { Problem: null } named && named.Name["ja"] == "試し" && named.Description["ja"] == "説明" && store.List()[0].Name.Count == 0);
	Add(Zip(("mod.json", Json("b.mod", "1.0")), ("info.json", "{")));
	Check("壊れた info.json", store.List()[1] is { Problem: null } broken && broken.Name.Count == 0);

	// 断る zip。どれも、入っている MOD を変えず、作業用のフォルダも残さない
	string before = State();
	string ok = Json("d.mod", "1");
	File.WriteAllText(Path.Combine(root, "text.zip"), "zip ではない");
	foreach (var (name, zip, reason) in new[]
	{
		("zip でない", Path.Combine(root, "text.zip"), "BadZip"), ("空の zip", Zip(), "NoManifest"), ("mod.json なし", Zip(("a.txt", "")), "NoManifest"),
		("深すぎる mod.json", Zip(("a/b/mod.json", ok)), "NoManifest"), ("2 つの MOD", Zip(("a/mod.json", ok), ("b/mod.json", ok)), "ManyMods"),
		("外へ出る", Zip(("mod.json", ok), ("../evil.txt", "")), "UnsafeZip"), ("外へ出る (円記号)", Zip(("mod.json", ok), ("..\\evil.txt", "")), "UnsafeZip"),
		("途中で外へ出る", Zip(("mod.json", ok), ("a/../../evil.txt", "")), "UnsafeZip"), ("絶対パス", Zip(("mod.json", ok), ("/evil.txt", "")), "UnsafeZip"),
		("ドライブ", Zip(("mod.json", ok), ("C:/evil.txt", "")), "UnsafeZip"), ("別の流れ", Zip(("mod.json", ok), ("a.txt:evil", "")), "UnsafeZip"),
		("使えない名前", Zip(("mod.json", ok), ("NUL.txt", "")), "UnsafeZip"), ("同じ名前", Zip(("mod.json", ok), ("a.txt", ""), ("A.txt", "")), "BadZip"),
		("多すぎる", Zip(Enumerable.Range(0, ModZip.MaxFiles + 1).Select(n => (n + ".txt", "")).ToArray()), "LargeZip"),
		("壊れた mod.json", Zip(("mod.json", "{")), "BadManifest"), ("mod.json が配列", Zip(("mod.json", "[]")), "BadManifest"), ("ID が違う形", Zip(("mod.json", Json("../x", "1"))), "BadManifest"),
		("新しい形式", Zip(("mod.json", "{\"schemaVersion\":2,\"id\":\"d.mod\"}")), "ManifestSchema"), ("DLL がない", Zip(("mod.json", Json("d.mod", "1", ",\"assembly\":\"a.dll\",\"entryType\":\"A\""))), "MissingFile"),
		("DLL が外", Zip(("mod.json", Json("d.mod", "1", ",\"assembly\":\"../a.dll\",\"entryType\":\"A\""))), "MissingFile")
	})
	{
		string found = Reason(() => Add(zip));
		Check($"断る zip：{name} ({found})", found == reason && State() == before && NoWork());
	}
	Check("外に書いていない", !Directory.GetFiles(root, "evil*", SearchOption.AllDirectories).Any());

	// 大きすぎる zip (中身は 0 なので、zip は小さい)
	string bomb = Path.Combine(root, "bomb.zip");
	using (var file = new FileStream(bomb, FileMode.Create))
	using (var zip = new ZipArchive(file, ZipArchiveMode.Create))
	using (Stream s = zip.CreateEntry("a.bin", CompressionLevel.Fastest).Open())
	{
		byte[] zero = new byte[1024 * 1024];
		for (int n = 0; n <= ModZip.MaxBytes / zero.Length; n++) s.Write(zero, 0, zero.Length);
	}
	Check("大きすぎる zip", Reason(() => Add(bomb)) == "LargeZip" && State() == before && NoWork());

	// ゲームの実行中・使用中
	running = true;
	Check("実行中は入れない", Reason(() => Add(Zip(("mod.json", ok)))) == "GameRunning" && Reason(() => store.SetActive(store.List()[0], false)) == "GameRunning" && Reason(() => store.Remove(store.List()[0])) == "GameRunning" && State() == before);
	running = false;
	using (File.Open(Path.Combine(store.Mods, "a-mod", "mod.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
	{
		Check("使用中のファイル", Reason(() => Add(Zip(("mod.json", Json("a.mod", "9"))))) == "FileError" && State() == before);
	}
	store.Recover();
	Check("使用中のあと", State() == before && NoWork());

	// 入れ替えの途中で終わったとき
	string job = Path.Combine(store.Work, "job");
	Directory.CreateDirectory(job);
	Directory.Move(Path.Combine(store.Mods, "a-mod"), Path.Combine(job, "old"));
	File.WriteAllText(Path.Combine(job, "restore.txt"), Path.Combine(store.Mods, "a-mod"));
	Check("途中", State() != before);
	store.Recover();
	Check("途中から戻す", State() == before && NoWork());
	string outside = Path.Combine(root, "outside");
	Directory.CreateDirectory(Path.Combine(job, "old"));
	File.WriteAllText(Path.Combine(job, "restore.txt"), outside);
	store.Recover();
	Check("外へは戻さない", !Directory.Exists(outside));
	Directory.Delete(store.Work, true);

	// 重複・読めないフォルダ・削除
	Directory.CreateDirectory(Path.Combine(store.Mods, "broken"));
	Directory.CreateDirectory(Path.Combine(store.Disabled, "a-copy"));
	File.WriteAllText(Path.Combine(store.Disabled, "a-copy", "mod.json"), Json("a.mod", "0.1"));
	Check("重複は有効にしない", Reason(() => store.SetActive(store.List().First(m => m.Folder == "a-copy"), true)) == "Duplicate");
	Check("重複があるときは入れ替えない", Reason(() => Add(Zip(("mod.json", Json("a.mod", "3"))))) == "Duplicate" && NoWork());
	Check("読めないフォルダ", store.List().First(m => m.Folder == "broken").Problem?.Reason == "NoManifest");
	store.Remove(store.List().First(m => m.Folder == "broken"));
	store.Remove(store.List().First(m => m.Folder == "a-copy"));
	Check("削除", recycled.Count == 2 && State() == before);
	Check("外は削除しない", Reason(() => store.Remove(new InstalledMod { Path = root })) == "FileError" && recycled.Count == 2);

	// 版
	foreach (var (a, b, sign) in new[] { ("1.0.0", "1.0.0", 0), ("1.0", "1.0.0", 0), ("1.10.0", "1.9.9", 1), ("v2", "1.9", 1), ("1.0.0-beta", "1.0.0", -1), ("1.0.0-beta.2", "1.0.0-beta.10", -1), ("1.0.0+7", "1.0.0", 0) })
	{
		Check($"版 {a} と {b}", Math.Sign(Manifest.Compare(a, b)) == sign && Math.Sign(Manifest.Compare(b, a)) == -sign);
	}

	// 一覧
	string dist = Path.Combine(root, "dist"), cache = Path.Combine(root, "data", "catalog.json");
	Directory.CreateDirectory(dist);
	string pack = Path.Combine(dist, "d-1.0.0.zip");
	File.Copy(Zip(("d/mod.json", Json("d.mod", "1.0.0"))), pack);
	string hash;
	using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(pack))).Replace("-", "");
	string Entry(string sha, string url = "https://github.com/o/r/releases/download/d-1.0.0/d-1.0.0.zip", string folder = "d") => $"{{\"id\":\"d.mod\",\"folder\":\"{folder}\",\"version\":\"1.0.0\",\"url\":\"{url}\",\"sha256\":\"{sha}\",\"game\":[\"1.0.5\"],\"name\":{{\"ja\":\"試し\"}}}}";
	string List(string entries, int schema = 1) => $"{{\"schemaVersion\":{schema},\"mods\":[{entries}]}}";
	using (var source = new Source("o/r", cache, dist))
	{
		string file = Path.Combine(dist, "catalog.json"), to = Path.Combine(root, "down.zip");
		string Load(string text) { File.WriteAllText(file, text); return Reason(() => source.Load().GetAwaiter().GetResult()); }
		Check("一覧なし", Reason(() => source.Load().GetAwaiter().GetResult()) == "Offline" && source.Cached() == null);
		Check("一覧", Load(List(Entry(hash))) == "" && source.Cached()!.Mods[0].Name["ja"] == "試し");
		CatalogMod mod = source.Cached()!.Mods[0];
		source.Download(mod.Url, mod.Sha256, to, null).GetAwaiter().GetResult();
		Check("取得", File.Exists(to));
		Check("新しい形式の一覧", Load(List("", 2)) == "NewCatalog");
		Check("壊れた一覧", new[] { "", "{", "[]", "{}", List(Entry("xx")), List(Entry(hash, folder: "..")), List(Entry(hash) + "," + Entry(hash)) }.All(t => Load(t) == "BadCatalog"));
		Check("壊れた一覧のあとも、前の一覧が残る", source.Cached()!.Mods.Count == 1);
		mod.Sha256 = new string('0', 64);
		Check("SHA-256 違い", Reason(() => source.Download(mod.Url, mod.Sha256, to, null).GetAwaiter().GetResult()) == "BadHash" && !File.Exists(to));
	}
	using (var source = new Source("o/r", cache))
	{
		bool Read(string url) { File.WriteAllText(cache, List(Entry(hash, url))); return source.Cached() != null; }
		Check("配布元の URL だけ", Read("https://github.com/o/r/releases/download/a/a.zip") && !Read("https://github.com/o/r2/a.zip") && !Read("http://github.com/o/r/a.zip") && !Read("https://example.com/o/r/a.zip") && !Read("https://github.com/o/r/../../x/a.zip") && !Read("file:///C:/a.zip"));
	}
	// バグ報告の下書き
	string Words(string key, params object[] args) => key switch { "ReportMod" => string.Format("{0} {1} {2}", args), "ReportMore" => $"more{args[0]}", "ReportManager" => "manager " + args[0], _ => key };
	InstalledMod Installed(string id, bool active = true) => new InstalledMod { Path = @"C:\Users\someone\mods\x", Id = id, Version = "1.0", Active = active };
	string report = Uri.UnescapeDataString(Report.Url("https://github.com/o/r", "a-mod 1.0", "1.2.0", new[] { Installed("a&b#c 日本"), Installed("b", false) }, Words));
	Check("報告の下書き", report == "https://github.com/o/r/issues/new?title=[a-mod 1.0] &body=ReportBody- manager 1.2.0\n- a&b#c 日本 1.0 On\n- b 1.0 Off\n");
	Check("記号は URL を壊さない", new Uri(Report.Url("https://github.com/o/r", "a", "1", new[] { Installed("a&b#c") }, Words)) is { Fragment: "" } safe && safe.Query.Count(c => c == '&') == 1);
	string many = Report.Url("https://github.com/o/r", "a", "1", Enumerable.Range(0, 500).Select(n => Installed("長い名前の MOD" + n)).ToList(), Words);
	Check("MOD が多いときも、長すぎない", many.Length <= 7000 && Uri.UnescapeDataString(many).Contains("- more"));
	using (var source = new Source("", cache)) Check("配布元が未設定", Reason(() => source.Load().GetAwaiter().GetResult()) == "NoSource");
}
finally
{
	Directory.Delete(root, true);
}
Console.WriteLine($"{count} 件 / NG {failed} 件");
return failed == 0 ? 0 : 1;
