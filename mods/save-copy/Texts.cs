using TerraMachina;

namespace SaveCopy;

/// <summary>画面の文。日本語のほかの言語では英語を出す</summary>
internal static class Texts
{
	private static string T(string ja, string en) => Localization.Locale == "ja" ? ja : en;

	public static string Copy => T("コピー", "Copy");
	public static string CopyTip => T("保存済みの内容で、もう 1 つセーブデータを作ります。", "Creates another save with the same saved data.");
	public static string Copied(string name) => T($"「{name}」を作成しました。", $"Created \"{name}\".");
	public static string Failed => T("コピーできませんでした。ディスクの空きと、セーブデータの場所を確認してください。", "Could not copy the save. Check the free disk space and the save folder.");
}
