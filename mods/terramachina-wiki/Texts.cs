using TerraMachina;

namespace TerraMachinaWiki;

/// <summary>画面の文。日本語のほかの言語では英語を出す</summary>
internal static class Texts
{
	private static string T(string ja, string en) => Localization.Locale == "ja" ? ja : en;

	// 星。1 行目はゲームの文 (PlantFavoriteUi.AddToggle) と同じ
	private static string Favorite(bool selected) => Localization.Locale == "en"
		? selected ? "Remove favorite" : "Favorite this genotype"
		: Localization.Text(selected ? "お気に入りから外す" : "この個体をお気に入りに登録");
	public static string StarTip(bool favorite, bool target) => Favorite(favorite) + "\n" + (target
		? T("右クリック：Wiki への書き出し対象から外す", "Right-click: stop exporting to the wiki")
		: T("右クリック：Wiki への書き出し対象にする", "Right-click: export to the wiki"));
	public static string SaveFailed => T("書き出し対象を保存できませんでした。", "Could not save the export selection.");

	// 切り替えの確認
	public static string SwitchTitle => T("書き出し対象の切り替え", "Switch export");
	public static string SwitchText(string variety) => T($"「{variety}」には、すでに書き出し対象があります。\n次の個体に切り替えますか？", $"{variety} already has a plant to export.\nSwitch to the new one?");
	public static string Ok => T("切り替える", "Switch");
	public static string Cancel => T("キャンセル", "Cancel");
	public static string Before => T("今の対象", "Current");
	public static string After => T("新しい対象", "New");
	public static string Change => T("差", "Change");
	public static string Dimension => T("ディメンション", "Dimension");
	public static string Plant => T("個体", "Plant");
	public static string PressHeading => T("圧搾 1 個あたり", "Per plant pressed");
	public static string GeneHeading => T("遺伝子", "Genes");

	// 一時停止画面
	public static string Export(int count) => T($"植物の圧搾量を書き出す（{count} 品種）", $"Export plant pressing yields ({count})");
	public static string ExportTip => T("攻略サイトの「植物の圧搾量」で読み込めるファイルに保存します。", "Saves a file for the wiki's Plant Pressing Yields tool.");
	public static string Nothing => T("書き出す植物がありません。\n倉庫などで、植物の★を右クリックして選んでください。", "No plants to export.\nRight-click a plant's ★ (in the warehouse, for example) to pick it.");
	public static string SaveTitle => T("植物の圧搾量をファイルに保存", "Save plant pressing yields");
	public static string Filter => T("植物の圧搾量", "Plant pressing yields");
	public static string Saved(int count) => T($"{count} 品種の値を書き出しました。\n攻略サイトの「植物の圧搾量」で読み込めます。", $"Exported {count} plant(s).\nImport the file in the wiki's Plant Pressing Yields tool.");
	public static string Skipped(int count) => T($"\nこの MOD が知らない {count} 品種は書き出していません。MOD を更新してください。", $"\n{count} plant(s) unknown to this MOD were skipped. Update the MOD.");
	public static string FileFailed => T("ファイルに保存できませんでした。", "The file could not be saved.");
	public static string NoDialog => T("この環境では、ファイルを選ぶ画面を出せません。", "File dialogs are not available here.");
}
