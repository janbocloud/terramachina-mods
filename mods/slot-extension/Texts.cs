using TerraMachina;

namespace SlotExtension;

/// <summary>画面の文。日本語のほかの言語では英語を出す</summary>
internal static class Texts
{
	private static string T(string ja, string en) => Localization.Locale == "ja" ? ja : en;

	public static string Previous => T("スロットの前のページ", "Previous slot page");
	public static string Next => T("スロットの次のページ", "Next slot page");
	public static string ShortPage(int page) => $"{page + 1} / {Pages.Count}";
	public static string Page(int page) => T($"ページ {page + 1} / {Pages.Count}", $"Page {page + 1} / {Pages.Count}");
}
