using TerraMachina;

namespace BlueprintShare;

/// <summary>画面の文。日本語のほかの言語では英語を出す</summary>
internal static class Texts
{
	private static string T(string ja, string en) => Localization.Locale == "ja" ? ja : en;

	public static string Import => T("取り込む", "Import");
	public static string Paste => T("文字列を貼り付け", "Paste text");
	public static string PasteTip => T("コピーした設計図の文字列（TMBP1: で始まる）を、クリップボードから取り込みます。", "Imports a blueprint text (starting with TMBP1:) from the clipboard.");
	public static string Open => T("ファイルを開く", "Open file");
	public static string OpenTip => T("書き出した設計図のファイル（.json）を取り込みます。", "Imports an exported blueprint file (.json).");
	public static string Share => T("共有", "Share");
	public static string ShareTip => T("設計図を、文字列かファイルで書き出します。", "Exports this blueprint as text or a file.");
	public static string Copy => T("文字列をコピー", "Copy text");
	public static string Save => T("ファイルに保存", "Save file");
	public static string Back => T("戻る", "Back");
	public static string SaveTitle => T("設計図をファイルに保存", "Save blueprint file");
	public static string OpenTitle => T("設計図のファイルを開く", "Open blueprint file");
	public static string Filter => T("設計図", "Blueprint");
	public static string Untitled => T("設計図", "Blueprint");
	public static string Copied(string name, int length) => T($"「{name}」をコピーしました（{length:#,0} 文字）。", $"Copied \"{name}\" ({length:#,0} characters).");
	public static string Saved(string name) => T($"「{name}」をファイルに保存しました。", $"Saved \"{name}\" to a file.");
	public static string Sending => T("設計図をホストに送っています…", "Sending the blueprint to the host...");

	public static string Imported(string name, int reset) => T($"「{name}」を取り込みました。", $"Imported \"{name}\".")
		+ (reset == 0 ? "" : T($"\nこのワールドで使えない設定を、{reset} か所で初期値に戻しました。", $"\nReset {reset} setting(s) that this world cannot use."));

	public static string Error(string reason) => reason switch
	{
		"empty" => T("クリップボードに文字列がありません。", "The clipboard has no text."),
		"clipboard" => T("クリップボードにコピーできませんでした。もう一度押してください。", "Could not copy to the clipboard. Try again."),
		"format" => T("設計図の文字列・ファイルではありません。", "This is not a blueprint text or file."),
		"broken" => T("設計図を読めません。文字列が途中で切れていないか確かめてください。", "The blueprint cannot be read. Check that the text is complete."),
		"version" => T("新しい形式の設計図です。MOD を更新してください。", "This blueprint uses a newer format. Update the MOD."),
		"large" => T("設計図が大きすぎます。", "The blueprint is too large."),
		"remote" => T("この設計図は大きすぎて、マルチプレイの参加者からは取り込めません。ホストが取り込んでください。", "This blueprint is too large for a guest to import. Ask the host to import it."),
		"full" => T("建築図は32件まで保存できます。", "You can save up to 32 blueprints."),
		"microverse" => T("マイクロバースの設計図は取り込めません。", "Microverse blueprints cannot be imported."),
		"tool" => T("ブループリントツールを持って取り込んでください。", "Hold the Blueprint Tool to import."),
		"file" => T("ファイルを読み書きできません。", "The file cannot be read or written."),
		"timeout" => T("ホストから返事がないので、取り込めたか確かめられません。", "No reply from the host. The import could not be confirmed."),
		"dialog" => T("この環境では、ファイルを選ぶ画面を出せません。", "File dialogs are not available here."),
		_ => T("この設計図は、今のゲームでは使えません。", "This blueprint cannot be used in the current game.")
	};
}
