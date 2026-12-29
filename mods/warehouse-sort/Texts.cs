using TerraMachina;

namespace WarehouseSort;

/// <summary>画面の文。日本語のほかの言語では英語を出す</summary>
internal static class Texts
{
	private static string T(string ja, string en) => Localization.Locale == "ja" ? ja : en;

	public static string SortButton(Order order) => T("並び順：", "Sort: ") + Name(order);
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
