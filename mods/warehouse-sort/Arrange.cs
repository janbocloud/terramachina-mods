using Strata;
using TerraMachina;
using TerraMachina.Core;

namespace WarehouseSort;

internal enum Order { Standard, Name, Most, Least, Metal, Layer }

/// <summary>並び順と絞り込みの条件、それを当てる処理</summary>
internal static class Arrange
{
	/// <summary>バイオのほかのタブの並び順。画面を閉じても残す</summary>
	public static Order Order;

	// 絞り込みは、ゲームの検索欄と同じく、倉庫を閉じると外す。同じ項目の中は「どれか」、項目どうしは「すべて」に合うものを出す
	public static readonly HashSet<RawKind> Kinds = new();
	public static readonly HashSet<int> Metals = new();
	public static readonly HashSet<int> Worlds = new();
	public static readonly HashSet<int> Layers = new();

	public static int Conditions => Kinds.Count + Metals.Count + Worlds.Count + Layers.Count;

	public static void Clear()
	{
		Kinds.Clear();
		Metals.Clear();
		Worlds.Clear();
		Layers.Clear();
	}

	/// <summary>その分類のタブで使える並び順</summary>
	public static Order[] Orders(string category) => category == "raw" ? Enum.GetValues<Order>() : [Order.Standard, Order.Name, Order.Most, Order.Least];

	public static Order Effective(string category) => Orders(category).Contains(Order) ? Order : Order.Standard;

	public static Material[] Apply(IReadOnlyList<Material> source, string category, TerraMachina.Game game, WorldData world)
	{
		SessionData data = game.Session.Data;
		if (category == "bio") return BioSort.Apply(source, data, world);
		Order order = Effective(category);
		IEnumerable<Material> result = source;
		Dictionary<Material, Raw> raws = new();
		if (category == "raw" && (Conditions > 0 || order is Order.Metal or Order.Layer))
		{
			raws = Classify(source, data);
			result = result.Where(m => Matches(raws[m]));
		}
		// OrderBy は元の順を保つので、同じ値のものは標準の順に並ぶ
		return (order switch
		{
			Order.Name => result.OrderBy(m => Localization.Text(Entry.MaterialName(m, data.Profiles, world)), StringComparer.OrdinalIgnoreCase),
			Order.Most => result.OrderByDescending(m => world.Stock.Thousandths(m)),
			Order.Least => result.OrderBy(m => world.Stock.Thousandths(m)),
			Order.Metal => result.OrderBy(m => MetalKey(raws[m].Metal)).ThenBy(m => raws[m].Kind),
			Order.Layer => result.OrderBy(m => raws[m].Origin is { } o ? (o.World.Id, o.Layer) : (int.MaxValue, 0)),
			_ => result,
		}).ToArray();
	}

	public static Dictionary<Material, Raw> Classify(IEnumerable<Material> source, SessionData data)
	{
		StrataMap map = new(data);
		return source.Distinct().ToDictionary(m => m, m => Raw.Of(m, data, map));
	}

	/// <summary>金属は、ゲームのインゴットの並びと同じ順 (Tier の低い順)。金属の分からないものは後ろ</summary>
	public static (int, int, int) MetalKey(int metal)
	{
		if (metal <= 0) return (int.MaxValue, 0, 0);
		var key = StockWarehouseRules.MetalDisplayOrder((Material)IndustrialIdentity.ComponentMaterial(metal));
		return (key.Group, key.Tier, key.Metal);
	}

	private static bool Matches(Raw raw) =>
		(Kinds.Count == 0 || Kinds.Contains(raw.Kind))
		&& (Metals.Count == 0 || Metals.Contains(raw.Metal))
		&& (Worlds.Count == 0 || (raw.Origin is { } a && Worlds.Contains(a.World.Id)))
		&& (Layers.Count == 0 || (raw.Origin is { } b && Layers.Contains(b.Layer)));
}
