using TerraMachina;

namespace InventoryRefill;

/// <summary>画面の文。日本語のほかの言語では英語を出す</summary>
internal static class Texts
{
	public static string NotSaved => Localization.Locale == "ja" ? "ロックを保存できませんでした。" : "Could not save the item lock.";
}
