using TerraMachina;

namespace Teleport;

/// <summary>画面の文。日本語のほかの言語では英語を出す</summary>
internal static class Texts
{
	private static string T(string ja, string en) => Localization.Locale == "ja" ? ja : en;

	// 設定画面
	public static string Key => T("カーソルの位置へテレポート", "Teleport to cursor");
	public static string Group => T("テレポートMOD", "Teleport MOD");
	public static string ScreenCost => T("テレポートの消費電力（画面）", "Teleport power cost (screen)");
	public static string MapCost => T("テレポートの消費電力（マップ）", "Teleport power cost (map)");
	public static string CostTip => T("いまいるディメンションの蓄電容量に対する割合です。\nマルチプレイでは、ホストの設定が使われます。", "Share of the current dimension's power capacity.\nIn multiplayer, the host's setting is used.");
	public static string NotSaved => T("設定は変更されましたが保存できませんでした。", "The setting was changed but could not be saved.");

	// マップ
	public static string MapHint(string key, int? percent)
	{
		string keys = key.Length > 0 ? T($"ダブルクリック / {key}", $"Double-click / {key}") : T("ダブルクリック", "Double-click");
		return keys + T("：テレポート", ": teleport") + (percent is { } p ? T($"（消費電力 {p}%）", $" ({p}% power)") : "");
	}

	// テレポートできないとき
	public static string NoPower(double needed, int percent, float stored) => T(
		$"電力が足りません。\n必要：{Math.Ceiling(needed):#,0} E（蓄電容量の {percent}%）　現在：{Math.Floor(stored):#,0} E",
		$"Not enough power.\nNeeded: {Math.Ceiling(needed):#,0} E ({percent}% of capacity)   Stored: {Math.Floor(stored):#,0} E");
	public static string NoStorage => T("このディメンションには蓄電できる設備がないため、テレポートできません。", "You cannot teleport here because this dimension has no power storage.");
	public static string Busy => T("乗り物に乗っているときや移動中は、テレポートできません。", "You cannot teleport while riding or travelling.");
	public static string Blocked => T("近くに空いている場所がないため、テレポートできません。", "You cannot teleport there because there is no open space nearby.");
	public static string Outside => T("ディメンションの外にはテレポートできません。", "You cannot teleport outside the dimension.");
	public static string NotInDungeon => T("遺跡ダンジョンではテレポートできません。", "You cannot teleport in ruin dungeons.");
}
