using System.Text.Encodings.Web;
using System.Text.Json;
using TerraMachina.Core;

namespace TerraMachinaWiki;

/// <summary>攻略サイトのツール「植物の圧搾量」が読み込むファイル (サイトの assets/plants.js の書き出しと同じ形)</summary>
public static class PlantExport
{
	public const string DefaultFile = "terra-machina-plants.json";

	/// <summary>品種の名前 → サイトの図鑑のスラッグ。品種の番号は使わない (ゲームの更新で並びが変わっても、別の品種に入らないように)</summary>
	public static readonly IReadOnlyDictionary<string, string> Slugs = new Dictionary<string, string>
	{
		["タダノクサ"] = "common-grass", ["コハクアシ"] = "amber-reed", ["ツユハーブ"] = "dew-herb", ["ヒバナバナ"] = "hibanabana",
		["シモシダ"] = "frost-fern", ["ヒマワリマメ"] = "sunflower-bean", ["オキコンブ"] = "okikonbu", ["ツキラン"] = "tsukiran",
		["カザンツル"] = "volcanic-vine", ["ミツバナ"] = "mitsubana", ["ヒョウガソウ"] = "glaciergrass", ["ヌマホタル"] = "marsh-firefly",
		["ユキアカリ"] = "snowglow", ["シオサンゴ"] = "salt-coral", ["ナミシズク"] = "tidal-pearl", ["スナサボテン"] = "sand-cactus",
		["ヒナタイト"] = "sun-spindle", ["サンツボ"] = "acid-pitcher", ["ヌマユリ"] = "mire-lily", ["コクヨウバナ"] = "obsidian-bud",
		["サビゴケ"] = "rust-moss", ["ハイアシ"] = "ash-reed", ["メブキネ"] = "rebirth-root", ["ホシワタ"] = "star-cotton",
		["カナハス"] = "metal-lotus", ["キヨメネ"] = "cleanroot", ["ユラギタケ"] = "flux-cap", ["キラシズク"] = "glimmerdrop",
		["マホウリボン"] = "spellribbon", ["ホシアカリ"] = "starglow", ["モモミノリ"] = "peachbloom", ["サクラハーブ"] = "sakura-herb",
		["ハナシズク"] = "petaldrop", ["テンノワ"] = "tennowa", ["ホシノハナ"] = "hoshinohana", ["ソラシズク"] = "sorashizuku",
		["ジゴクバナ"] = "jigokubana", ["プルノハナ"] = "purunohana", ["ホムラシズク"] = "homurashizuku"
	};

	private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

	/// <summary>値は書き出すときの品種研究で計算する。サイトが知らない品種は飛ばす (count に入れない)</summary>
	public static (string Json, int Count) Create(SessionData data, IEnumerable<PlantTarget> targets)
	{
		Dictionary<string, object> plants = new();
		foreach (PlantTarget target in targets)
		{
			string name = PlantGenetics.Varieties[PlantGenetics.Variety(target.Plant)].Name;
			if (!Slugs.TryGetValue(name, out string? slug)) continue;
			PlantGenes genes = target.Genes(data);
			plants[slug] = new { name, biomass = genes.Biomass / 100m, byproduct = genes.Byproduct / 100m };
		}
		string json = JsonSerializer.Serialize(new { type = "terra-machina-plant-genes", version = 1, exportedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"), plants }, Options);
		return (json, plants.Count);
	}
}
