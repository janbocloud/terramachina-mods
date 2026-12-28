using System.Text.Json;
using System.Text.Json.Serialization;
using TerraMachina.Core;

namespace TerraMachinaWiki;

/// <summary>書き出し対象の 1 個体。ディメンションが消えても書き出せるように、交配株の値と名前も持つ</summary>
public sealed class PlantTarget
{
	/// <summary>個体 (編集を除いた標本)</summary>
	public Material Plant { get; set; }

	/// <summary>選んだときのディメンション。番号は使い回されるので、シードも合わせて見る</summary>
	public int World { get; set; }
	public int Seed { get; set; }
	public string Dimension { get; set; } = "";

	/// <summary>交配株・よそから運んだ株の値 (ゲームはディメンションごとの倉庫に持つ)。野生の株は null</summary>
	public BredPlantProfile? Profile { get; set; }

	public static PlantTarget From(WorldData world, Material plant, string dimension)
	{
		Material identity = PlantResearchRules.IndividualIdentity(plant);
		return new PlantTarget
		{
			Plant = identity, World = world.Id, Seed = world.Seed, Dimension = dimension,
			Profile = world.Stock.SavedBredPlants?.GetValueOrDefault(identity)?.Copy()
		};
	}

	private Inventory Stock => new() { SavedBredPlants = Profile == null ? null : new Dictionary<Material, BredPlantProfile> { [Plant] = Profile } };

	/// <summary>品種研究の編集を重ねた、今の標本</summary>
	private Material Improved(SessionData data) => PlantGenetics.WithEdits(Plant, data.PlantEditedGeneMasks.GetValueOrDefault(PlantGenetics.Variety(Plant)));

	public PlantGenes Genes(SessionData data) => PlantGenetics.Genes(Improved(data), Stock);

	/// <summary>ゲームの一覧と同じ名前 (編集を除いた標本の名前)</summary>
	[JsonIgnore]
	public string Name => PlantGenetics.Name(Plant, Stock);

	/// <summary>別のディメンションにある同じ個体も、同じものとして扱う。交配株は、番号が同じでも別の株のことがあるので中身も見る</summary>
	public bool Same(SessionData data, PlantTarget other) => Plant == other.Plant && Name == other.Name && Genes(data) == other.Genes(data);
}

/// <summary>書き出し対象の記録。セーブ (WorldId) ごとに、品種ごとに 1 つ。ゲームのお気に入りと同じ場所に、別のファイルで置く</summary>
public static class PlantTargets
{
	public const string FileName = "terramachina-wiki-plants.json";

	private static Dictionary<string, Dictionary<int, PlantTarget>> saves = new();
	private static string path = "";

	public static void Load(string file)
	{
		path = file;
		saves = new();
		if (!File.Exists(path)) return;
		try
		{
			var stored = JsonSerializer.Deserialize<Dictionary<string, Dictionary<int, PlantTarget>>>(File.ReadAllText(path), SaveCodec.Options);
			foreach ((string save, Dictionary<int, PlantTarget> plants) in stored ?? new())
			{
				if (plants == null) continue;
				saves[save] = plants.Where(p => p.Value != null && PlantGenetics.IsPlant(p.Value.Plant) && PlantGenetics.Variety(p.Value.Plant) == p.Key).ToDictionary(p => p.Key, p => p.Value);
			}
		}
		catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
		{
			// 読めないファイルを、次の保存で消してしまわないように控える
			try { File.Copy(path, path + ".broken", overwrite: true); }
			catch (Exception copy) when (copy is IOException or UnauthorizedAccessException) { }
		}
	}

	public static PlantTarget? Get(string save, int variety) => saves.GetValueOrDefault(save)?.GetValueOrDefault(variety);

	/// <summary>品種の順</summary>
	public static PlantTarget[] All(string save) => saves.TryGetValue(save, out var plants) ? plants.OrderBy(p => p.Key).Select(p => p.Value).ToArray() : [];

	/// <summary>保存できなければ、元に戻して false</summary>
	public static bool Set(string save, PlantTarget target) => Change(save, PlantGenetics.Variety(target.Plant), target);

	public static bool Remove(string save, int variety) => Get(save, variety) == null || Change(save, variety, null);

	public static void RemovePlant(string save, Material plant)
	{
		int variety = PlantGenetics.Variety(plant);
		if (Get(save, variety)?.Plant == PlantResearchRules.IndividualIdentity(plant)) Remove(save, variety);
	}

	private static bool Change(string save, int variety, PlantTarget? target)
	{
		if (!saves.TryGetValue(save, out var plants)) saves[save] = plants = new();
		PlantTarget? before = plants.GetValueOrDefault(variety);
		Put(target);
		if (Save()) return true;
		Put(before);
		return false;

		void Put(PlantTarget? value)
		{
			if (value == null) plants.Remove(variety);
			else plants[variety] = value;
		}
	}

	private static bool Save()
	{
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
			string temporary = path + ".tmp";
			File.WriteAllText(temporary, JsonSerializer.Serialize(saves, SaveCodec.Options));
			File.Move(temporary, path, overwrite: true);
			return true;
		}
		catch (Exception error) when (error is IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}
}
