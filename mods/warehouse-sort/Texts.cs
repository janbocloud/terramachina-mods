using TerraMachina;

namespace WarehouseSort;

/// <summary>画面の文。日本語のほかの言語では英語を出す</summary>
internal static class Texts
{
	private static string T(string ja, string en) => Localization.Locale == "ja" ? ja : en;

	public static string SortButton(Order order) => T("並び順：", "Sort: ") + Name(order);
	public static string BioButton(int count) => count == 0 ? SortButton(Order.Standard) : T($"並び順（{count}）", $"Sort ({count})");
	public static string FilterButton(int count) => T("絞り込み", "Filter") + (count > 0 ? T($"（{count}）", $" ({count})") : "");
	public static string Name(Order order) => order switch
	{
		Order.Name => T("名前", "Name"),
		Order.Most => T("個数が多い順", "Most first"),
		Order.Least => T("個数が少ない順", "Least first"),
		Order.Metal => T("金属", "Metal"),
		Order.Layer => T("階層", "Layer"),
		_ => T("標準", "Default"),
	};

	public static string BioHint(int count) => count == 0 ? T("条件を選ぶと、上にあるものほど優先して並べます", "Pick conditions. Higher ones take priority") : T("上にある条件ほど優先します", "Higher conditions take priority");
	public static string PressTitle => T("圧搾で採れる量", "Pressing output");
	public static string OtherTitle => T("そのほか", "Other");
	public static string Name(BioRule rule) => rule.Key == BioKey.Press ? T("圧搾：", "Pressing: ") + rule.Product.Name : Name(rule.Key);
	public static string Name(BioKey key) => key switch
	{
		BioKey.Harvest => T("収穫数", "Harvest"),
		BioKey.Growth => T("生育時間", "Growth time"),
		BioKey.Liquid => T("必要な液体の量", "Liquid needed"),
		BioKey.Amount => T("個数", "Amount in stock"),
		BioKey.Variety => T("品種", "Variety"),
		_ => T("名前", "Name"),
	};
	public static string Direction(BioRule rule) => rule.Key switch
	{
		BioKey.Growth => rule.Descending ? T("長い順", "Longest first") : T("短い順", "Shortest first"),
		BioKey.Name or BioKey.Variety => rule.Descending ? T("降順", "Descending") : T("昇順", "Ascending"),
		_ => rule.Descending ? T("多い順", "Most first") : T("少ない順", "Least first"),
	};

	public static string KindTitle => T("種類", "Type");
	public static string MetalTitle => T("主な金属", "Main metal");
	public static string WorldTitle => T("ディメンション", "Dimension");
	public static string LayerTitle => T("階層", "Layer");
	public static string Clear => T("すべて解除", "Clear all");
	public static string Shown(int shown, int all) => T($"{all} 種類のうち {shown} 種類を表示", $"Showing {shown} of {all}");
	public static string Layer(int layer) => layer == 0 ? T("地表", "Surface") : T($"{layer} 層", $"{layer}");
	public static string Name(RawKind kind) => kind switch
	{
		RawKind.Ore => T("原鉱", "Ore"),
		RawKind.CrushedOre => T("砕鉱", "Crushed ore"),
		RawKind.Rock => T("岩石", "Rock"),
		RawKind.RockPowder => T("岩石粉末", "Rock powder"),
		RawKind.Residue => T("残渣", "Residue"),
		RawKind.MetalPowder => T("金属粉末", "Metal powder"),
		_ => T("その他", "Other"),
	};
}
