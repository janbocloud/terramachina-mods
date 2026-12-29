using System.Globalization;
using TerraMachina;
using TerraMachina.Core;

namespace WarehouseSort;

internal enum BioKey { Press, Harvest, Growth, Liquid, Amount, Variety, Name }

/// <summary>圧搾で採れるもの。固体と液体は番号の付け方が別なので、分けて持つ</summary>
internal readonly record struct Product(bool Fluid, int Id)
{
	public string Name => Localization.Text(Fluid ? IndustrialFluids.FluidName(Id) : Catalog.Name((Material)Id));
}

/// <summary>バイオの並び順の条件 1 つ。Product は圧搾のときだけ使う</summary>
internal readonly record struct BioRule(BioKey Key, Product Product, bool Descending)
{
	/// <summary>追加したときの向き。栽培に都合のよいほうを先にする</summary>
	public static BioRule Default(BioKey key, Product product = default) => new(key, product, key is BioKey.Press or BioKey.Harvest or BioKey.Amount);

	public bool Same(BioRule other) => Key == other.Key && Product == other.Product;

	public override string ToString() => $"{Key}{(Key == BioKey.Press ? (Product.Fluid ? ":F" : ":S") + Product.Id.ToString(CultureInfo.InvariantCulture) : "")}:{(Descending ? "desc" : "asc")}";

	public static bool TryParse(string text, out BioRule rule)
	{
		rule = default;
		string[] parts = text.Split(':');
		if (!Enum.TryParse(parts[0], out BioKey key) || !Enum.IsDefined(key) || parts.Length != (key == BioKey.Press ? 3 : 2) || parts[^1] is not ("asc" or "desc")) return false;
		Product product = default;
		if (key == BioKey.Press)
		{
			if (parts[1].Length < 2 || parts[1][0] is not ('F' or 'S') || !int.TryParse(parts[1].AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out int id)) return false;
			product = new Product(parts[1][0] == 'F', id);
		}
		rule = new BioRule(key, product, parts[^1] == "desc");
		return true;
	}
}

/// <summary>バイオのタブの並び順。条件を上から順に比べ、同じ値のものだけを次の条件で比べる</summary>
internal static class BioSort
{
	/// <summary>一覧が画面からはみ出さない数</summary>
	public const int MaxRules = 6;

	/// <summary>優先する順の条件。空なら標準の並び</summary>
	public static readonly List<BioRule> Rules = new();

	public static string Save() => string.Join(",", Rules);

	public static void Load(string text)
	{
		Rules.Clear();
		foreach (string part in text.Split(',', StringSplitOptions.RemoveEmptyEntries))
		{
			if (Rules.Count < MaxRules && BioRule.TryParse(part, out BioRule rule) && !Rules.Any(rule.Same)) Rules.Add(rule);
		}
	}

	/// <summary>1.0.0 で選んでいた並び順を引き継ぐ</summary>
	public static void LoadOld(Order order)
	{
		Rules.Clear();
		if (order == Order.Name) Rules.Add(BioRule.Default(BioKey.Name));
		if (order is Order.Most or Order.Least) Rules.Add(new BioRule(BioKey.Amount, default, order == Order.Most));
	}

	public static Material[] Apply(IReadOnlyList<Material> source, SessionData data, WorldData world)
	{
		if (Rules.Count == 0) return source.ToArray();
		IOrderedEnumerable<Material> result = source.OrderBy(_ => 0);
		foreach (BioRule rule in Rules)
		{
			if (rule.Key == BioKey.Name)
			{
				string Name(Material m) => Localization.Text(Entry.MaterialName(m, data.Profiles, world));
				result = rule.Descending ? result.ThenByDescending(Name, StringComparer.OrdinalIgnoreCase) : result.ThenBy(Name, StringComparer.OrdinalIgnoreCase);
				continue;
			}
			// 値の無いもの（DNA や、その素材が採れない植物）は、どちらの向きでも後ろにする
			Dictionary<Material, long?> values = source.Distinct().ToDictionary(m => m, m => Value(rule, m, world));
			result = result.ThenBy(m => values[m] == null);
			result = rule.Descending ? result.ThenByDescending(m => values[m]) : result.ThenBy(m => values[m]);
		}
		return result.ToArray();
	}

	/// <summary>比べる値。植物の値は、倉庫の説明文と同じく、研究の改良と交配を入れたもの</summary>
	public static long? Value(BioRule rule, Material material, WorldData world)
	{
		if (rule.Key == BioKey.Amount) return world.Stock.Thousandths(material);
		if (!PlantGenetics.IsPlant(material)) return null;
		Material plant = PlantResearchRules.ImprovedSpecimen(world, material);
		switch (rule.Key)
		{
			case BioKey.Press: return Pressed(plant, world).TryGetValue(rule.Product, out long amount) ? amount : null;
			case BioKey.Harvest: return PlantGenetics.Harvest(plant, world.Stock);
			case BioKey.Growth: return (long)PlantGenetics.GrowthSeconds(plant, world.Stock);
			case BioKey.Liquid: return PlantGenetics.RequiredLiquidThousandths(plant, world.Stock);
			case BioKey.Variety:
				var key = BiomeDisplayOrder.MaterialKey(plant);
				return key.Biome * 1000L + key.Variety;
			default: return null;
		}
	}

	private static Dictionary<Product, long> Pressed(Material plant, WorldData world)
	{
		Dictionary<Product, long> result = PlantGenetics.Extracts(plant, world.Stock).Where(p => p.Value > 0).ToDictionary(p => new Product(false, (int)p.Key), p => p.Value);
		if (PlantGenetics.ExtractedFluid(plant, world.Stock) is { Amount: > 0 } fluid) result[new Product(true, fluid.Id)] = fluid.Amount;
		return result;
	}

	/// <summary>いま並んでいる植物から採れるもの。多くの植物から採れるものを先にする</summary>
	public static Product[] Products(IEnumerable<Material> source, WorldData world) =>
		source.Where(PlantGenetics.IsPlant).DistinctBy(PlantGenetics.Variety).SelectMany(m => Pressed(m, world).Keys)
			.GroupBy(p => p).OrderByDescending(g => g.Count()).ThenBy(g => !g.Key.Fluid).ThenBy(g => g.Key.Id).Select(g => g.Key).ToArray();
}
