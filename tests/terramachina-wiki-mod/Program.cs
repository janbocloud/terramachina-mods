using System.Text.Json;
using TerraMachina.Core;
using TerraMachinaWiki;

int failed = 0;
void Check(string name, bool ok)
{
	Console.WriteLine((ok ? "OK  " : "NG  ") + name);
	if (!ok) failed++;
}

string folder = Path.Combine(Path.GetTempPath(), "terramachina-wiki-mod-test-" + Guid.NewGuid().ToString("N"));
string file = Path.Combine(folder, PlantTargets.FileName);
try
{
	SessionData data = SessionData.Create(false, 12345);
	WorldData home = data.Worlds[0];
	string save = Guid.NewGuid().ToString("N"), other = Guid.NewGuid().ToString("N");
	Material first = PlantGenetics.Create(0, 100), second = PlantGenetics.Create(0, 200), moss = PlantGenetics.Create(20, 300);

	PlantTargets.Load(file);
	Check("空の記録", PlantTargets.All(save).Length == 0);
	Check("設定と保存", PlantTargets.Set(save, PlantTarget.From(home, moss, "A")) && PlantTargets.Set(save, PlantTarget.From(home, first, "A")) && File.Exists(file));
	Check("同じ品種は 1 つ", PlantTargets.Set(save, PlantTarget.From(home, second, "B")) && PlantTargets.All(save).Length == 2 && PlantTargets.Get(save, 0)!.Plant == second);
	Check("品種の順に並ぶ", PlantTargets.All(save)[0].Plant == second);
	Check("ほかのセーブには出ない", PlantTargets.All(other).Length == 0);
	PlantTargets.RemovePlant(save, first);
	Check("別の個体を外しても、対象は残る", PlantTargets.Get(save, 0) != null);
	PlantTargets.RemovePlant(save, PlantGenetics.WithEdits(second, 31));
	Check("編集の違う同じ個体を外すと、対象も外れる", PlantTargets.Get(save, 0) == null);

	// 交配株: 値は倉庫にあるので、写しを持つ
	Material bred = PlantGenetics.Create(0, 400, 0, 3);
	home.Stock.BredPlants[bred] = new BredPlantProfile { Name = "ためし", Genes = new PlantGenes(1, 2, 180, 3, 5) };
	PlantTarget target = PlantTarget.From(home, bred, "C");
	Check("交配株の値と名前", target.Genes(data).Biomass == 180 && target.Name == "ためし");
	PlantTargets.Set(save, target);
	home.Stock.BredPlants.Clear();
	PlantTargets.Load(file);
	PlantTarget stored = PlantTargets.Get(save, 0)!;
	Check("読み直しても、倉庫になくても、値が残る", stored.Genes(data).Biomass == 180 && stored.Name == "ためし" && stored.Dimension == "C" && stored.World == home.Id);
	Check("同じ番号の別の株は、違う個体", !stored.Same(data, PlantTarget.From(home, bred, "C")) && stored.Same(data, target));
	data.PlantEditedGeneMasks[0] = 1 << 2;
	Check("選んだあとの品種研究も入る (最大 200)", stored.Genes(data).Biomass == 200);
	Check("ゲームの計算と同じ", PlantTarget.From(home, first, "").Genes(data) == PlantGenetics.Genes(PlantGenetics.WithEdits(first, 1 << 2)));

	(string json, int count) = PlantExport.Create(data, PlantTargets.All(save));
	JsonElement root = JsonDocument.Parse(json).RootElement;
	JsonElement grass = root.GetProperty("plants").GetProperty("common-grass");
	Check("書き出しの形", count == 2 && root.GetProperty("type").GetString() == "terra-machina-plant-genes" && root.GetProperty("version").GetInt32() == 1
		&& grass.GetProperty("name").GetString() == "タダノクサ" && grass.GetProperty("biomass").GetDecimal() == 2m && grass.GetProperty("byproduct").GetDecimal() == 0.03m);
	Check("ゲームの全品種にスラッグがある", PlantGenetics.Varieties.All(v => PlantExport.Slugs.ContainsKey(v.Name)) && PlantExport.Slugs.Values.Distinct().Count() == PlantExport.Slugs.Count);

	File.WriteAllText(file, "{こわれた");
	PlantTargets.Load(file);
	Check("壊れた記録は、控えを残して空から始める", PlantTargets.All(save).Length == 0 && File.Exists(file + ".broken"));

	// 攻略サイトの codex.json を渡すと、品種とスラッグが合っているかを見る
	if (args is ["--site", string codex])
	{
		Dictionary<string, string> site = JsonDocument.Parse(File.ReadAllText(codex)).RootElement.GetProperty("plants").GetProperty("list").EnumerateArray()
			.ToDictionary(p => p.GetProperty("n").GetString()!, p => p.GetProperty("s").GetString()!);
		Check($"サイトの {site.Count} 品種とスラッグが同じ", site.Count == PlantExport.Slugs.Count && site.All(p => PlantExport.Slugs.GetValueOrDefault(p.Key) == p.Value));
	}
}
finally
{
	if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
}
Console.WriteLine(failed == 0 ? "すべて OK" : $"NG {failed} 件");
return failed == 0 ? 0 : 1;
