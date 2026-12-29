using TerraMachina;

namespace StrataLabel;

/// <summary>画面の文。日本語のほかの言語では英語を出す</summary>
internal static class Texts
{
	private static string T(string ja, string en) => Localization.Locale == "ja" ? ja : en;

	public static string Layer(int layer) => layer == 0 ? T("地表", "Surface") : T($"{layer} 層", $"Layer {layer}");
}
