using System.Collections.Generic;
using System.Globalization;
using ModManager.Core;

namespace ModManager
{
	/// <summary>画面の文 (日本語・英語)</summary>
	internal static class Texts
	{
		// 選んでいないときは、Windows の表示言語に合わせる (日本語なら日本語、ほかは英語)
		private static readonly bool System = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ja";
		public static bool Japanese = System;

		public static void Use(string? language) => Japanese = language is "ja" or "en" ? language == "ja" : System;

		public static string Get(string key, params object[] args)
		{
			(string ja, string en) = All[key];
			return string.Format(CultureInfo.InvariantCulture, Japanese ? ja : en, args);
		}

		public static string Get(ModException error) => All.ContainsKey(error.Reason) ? Get(error.Reason, error.Args) : error.Message;

		public static string Pick(Dictionary<string, string> text)
			=> text.TryGetValue(Japanese ? "ja" : "en", out string? found) || text.TryGetValue("en", out found) || text.TryGetValue("ja", out found) ? found : "";

		private static readonly Dictionary<string, (string, string)> All = new Dictionary<string, (string, string)>
		{
			["Heading"] = ("TerraMachina MOD 管理ツール", "TerraMachina MOD Manager"),
			["Subheading"] = ("変更は、ゲームを起動すると反映されます。", "Changes take effect when you start the game."),
			["SubheadingLogo"] = ("MOD 管理ツール ・ 変更は、ゲームを起動すると反映されます。", "MOD Manager · Changes take effect when you start the game."),
			["Menu"] = ("メニュー", "Menu"),
			["Settings"] = ("設定", "Settings"),
			["Back"] = ("戻る", "Back"),
			["LanguageTitle"] = ("言語", "Language"),
			["LanguageAuto"] = ("PC と同じ", "Same as this PC"),
			["HelpTitle"] = ("使い方", "How to use"),
			["HelpInstallName"] = ("導入・更新", "Install and update"),
			["HelpInstall"] = ("一覧の「導入」を押すと、MOD を導入できます。\n新しい版があるときは「更新」が表示されます。「更新を確認」を押すと、一覧を読み込み直します。\n管理ツールの新しい版があるときは、起動時に確認メッセージが表示されます。", "Press \"Install\" in the list to add a MOD.\n\"Update\" appears when a new version is out. \"Check for updates\" reloads the list.\nWhen a new version of this manager is out, you are asked at startup."),
			["HelpSwitchName"] = ("有効・無効", "On and off"),
			["HelpSwitch"] = ("スイッチをオフにすると、MOD を削除せずに無効にできます。", "Turn the switch off to keep a MOD without the game loading it."),
			["HelpRemoveName"] = ("削除", "Remove"),
			["HelpRemove"] = ("MOD のフォルダを、ごみ箱に移動します。", "The MOD's folder is moved to the Recycle Bin."),
			["HelpZipName"] = ("zip から追加", "Add from zip"),
			["HelpZip"] = ("一覧にない MOD は、zip を選ぶか、この画面へドラッグすると追加できます。\nMOD は PC で動くプログラムなので、信頼できる人が作ったものだけを追加してください。", "For MODs not in the list, choose a zip or drop it on this window.\nMODs are programs that run on your PC, so only add ones from people you trust."),
			["HelpGameName"] = ("変更が反映されないとき", "If a change does not show up"),
			["HelpGame"] = ("ゲームの実行中は、MOD を変更できません。\nゲームを終了して変更し、もう一度起動してください。", "MODs cannot be changed while the game is running.\nClose the game, make the change, then start it again."),
			["HelpMultiName"] = ("マルチプレイ", "Multiplayer"),
			["HelpMulti"] = ("全員が、同じ MOD の同じ版を有効にしている必要があります。", "Everyone needs the same MODs, in the same versions, turned on."),
			["ReportTitle"] = ("バグ報告", "Report a bug"),
			["ReportText"] = ("バグ報告は、GitHub の Issues で受け付けています。\n「報告を書く」を押すと、下の情報が入力された画面がブラウザーで開きます。\n起きたことを書き足して、送信してください。", "Bug reports are handled on GitHub Issues.\n\"Write a report\" opens a page in your browser with the details below filled in.\nAdd what happened, then submit it."),
			["ReportTarget"] = ("報告するもの", "What is the report about?"),
			["ReportInfo"] = ("入力される情報", "Details filled in"),
			["ReportOpen"] = ("報告を書く", "Write a report"),
			["ReportList"] = ("これまでの報告を見る", "See existing reports"),
			["ReportNote"] = ("送信するには、GitHub のアカウントが必要です。\n送信した内容は、誰でも見られます。\nこのアプリが自動で送信することはありません。", "You need a GitHub account to submit.\nReports are public.\nThis app never sends anything by itself."),
			["ReportBody"] = ("### 起きたこと\n\n\n### 再現手順\n\n1. \n\n### 環境\n\n- ゲームの版：\n", "### What happened\n\n\n### How to make it happen\n\n1. \n\n### Environment\n\n- Game version: \n"),
			["ReportManager"] = ("MOD 管理ツール：{0}", "MOD manager: {0}"),
			["ReportMod"] = ("{0} {1}（{2}）", "{0} {1} ({2})"),
			["ReportMore"] = ("ほか {0} 個", "{0} more"),
			["LinkTitle"] = ("リンク", "Links"),
			["Wiki"] = ("攻略サイト「Terra Machina Wiki」", "Terra Machina Wiki"),
			["WikiText"] = ("アイテム・研究・バイオームなどのデータと、設計図をやり取りできる「生産プランナー」があります。", "Data on items, research, biomes and more, plus the Production Planner that can exchange blueprints."),
			["Source"] = ("配布元（GitHub）", "Download site (GitHub)"),
			["CreditTitle"] = ("クレジット", "Credits"),
			["Credit"] = ("TerraMachina MOD 管理ツール {0}\n制作：JANBO\nゲームのロゴ・名称などの権利は、各権利者に帰属します。", "TerraMachina MOD Manager {0}\nCreated by JANBO\nThe game's logo, name and other rights belong to their respective owners."),
			["Play"] = ("ゲームを起動", "Play"),
			["Refresh"] = ("更新を確認", "Check for updates"),
			["Add"] = ("zip から追加", "Add from zip"),
			["Add0"] = ("追加", "Add"),
			["TurnOff"] = ("無効にする", "Turn off"),
			["OpenError"] = ("開けませんでした。\n{0}", "Could not open it.\n{0}"),
			["PlayError"] = ("ゲームを起動できませんでした。Steam がインストールされているか確認してください。", "Could not start the game. Check that Steam is installed."),
			["Folder"] = ("MOD のフォルダを開く", "Open MOD folder"),
			["Install"] = ("導入", "Install"),
			["Update"] = ("更新", "Update"),
			["Remove"] = ("削除", "Remove"),
			["Page"] = ("説明を見る", "Details"),
			["On"] = ("有効", "On"),
			["Off"] = ("無効", "Off"),
			["ActionOf"] = ("{1}：{0}", "{0}: {1}"),
			["BadgeNew"] = ("未導入", "Not installed"),
			["BadgeOk"] = ("導入済み", "Installed"),
			["BadgeUpdate"] = ("更新あり", "Update available"),
			["BadgeManual"] = ("手動で追加", "Added manually"),
			["BadgeBroken"] = ("読み込めません", "Cannot be loaded"),
			["VersionChange"] = ("{0} → {1}", "{0} → {1}"),
			["Game"] = ("動作を確認したゲームの版：{0}", "Tested with game version: {0}"),
			["Unknown"] = ("この一覧で配布している MOD ではありません。更新は確認できません。", "This MOD is not from this list, so updates cannot be checked."),
			["ManifestOff"] = ("MOD の mod.json で無効になっているので、ゲームは読み込みません。", "The game will not load this MOD because its mod.json has it turned off."),
			["NeedsMod"] = ("必要な MOD がありません：{0}", "Missing required MOD: {0}"),
			["SameId"] = ("同じ ID の MOD が 2 つあります。ゲームはどちらも読み込まないので、どちらか一方を削除してください。", "Two MODs have the same ID. The game loads neither, so remove one."),
			["Empty"] = ("導入済みの MOD はありません。\n「zip から追加」を押すか、zip をここへドラッグすると追加できます。", "No MODs yet.\nUse \"Add from zip\", or drop a zip here."),
			["Running"] = ("ゲームの実行中は、MOD を変更できません。ゲームを終了すると変更できます。", "MODs cannot be changed while the game is running. Close the game first."),
			["Loading"] = ("配布中の MOD を確認しています…", "Checking available MODs…"),
			["Loaded"] = ("配布中の MOD を確認しました（{0}）", "Available MODs checked ({0})"),
			["OldList"] = ("前回確認した一覧を表示しています。", "Showing the last list that was loaded."),
			["GetManager"] = ("管理ツールを入手（{0}）", "Get manager ({0})"),
			["ManagerName"] = ("管理ツール", "the manager"),
			["UpdateManager"] = ("管理ツールを {0} に更新", "Update manager to {0}"),
			["AskManager"] = ("管理ツールを {0} に更新しますか？", "Update the manager to {0}?"),
			["AskManagerText"] = ("現在の版は {0} です。\n更新すると、管理ツールを自動で開き直します。", "You have version {0}.\nThe manager will reopen by itself after the update."),
			["DoneManager"] = ("管理ツールを {0} に更新しました。", "Updated the manager to {0}."),
			["Working"] = ("作業中…", "Working…"),
			["Downloading"] = ("{0} をダウンロードしています…", "Downloading {0}…"),
			["Checking"] = ("zip を確認しています…", "Checking the zip…"),
			["DoneInstall"] = ("{0} {1} を導入しました。", "Installed {0} {1}."),
			["DoneUpdate"] = ("{0} を {1} に更新しました。", "Updated {0} to {1}."),
			["DoneOn"] = ("{0} を有効にしました。", "Turned on {0}."),
			["DoneOff"] = ("{0} を無効にしました。", "Turned off {0}."),
			["DoneRemove"] = ("{0} を削除しました（ごみ箱に移動しました）。", "Removed {0} (it is in the Recycle Bin)."),
			["Cancel"] = ("キャンセル", "Cancel"),
			["AskManual"] = ("{0} {1} を追加しますか？", "Add {0} {1}?"),
			["AskManualText"] = ("MOD は、PC で動くプログラムです。\nこのツールでは安全かどうかを確認できないので、信頼できる人が作ったものだけを追加してください。", "A MOD is a program that runs on your PC.\nThis tool cannot tell whether it is safe. Only add MODs from people you trust."),
			["AskReplace"] = ("\n\n導入済みの {0} は、この版に置き換わります。", "\n\nIt replaces the installed version {0}."),
			["AskOff"] = ("{0} を無効にしますか？", "Turn off {0}?"),
			["AskRemove"] = ("{0} を削除しますか？", "Remove {0}?"),
			["SaveSafe"] = ("この MOD がなくても、セーブは開けます。", "Your saves open without this MOD."),
			["SaveRisk"] = ("この MOD を使って遊んだセーブは、この MOD がないと開けないことがあります。\nもう一度導入して有効にすると開けます。", "Saves played with this MOD may not open without it.\nInstalling and turning it on again lets you open them."),
			["Recycle"] = ("フォルダは、ごみ箱に移動します。", "The folder is moved to the Recycle Bin."),
			["NeededBy"] = ("\n\nこの MOD を必要とする MOD も動かなくなります：{0}", "\n\nMODs that need it will stop working: {0}"),
			["PickZip"] = ("MOD の zip を選ぶ", "Choose a MOD zip"),
			["OneZip"] = ("zip を 1 つだけドラッグしてください。", "Drop one zip file."),
			// ModException の Reason
			["GameRunning"] = ("ゲームの実行中は、MOD を変更できません。ゲームを終了してから、もう一度お試しください。", "MODs cannot be changed while the game is running. Close the game and try again."),
			["Offline"] = ("配布元に接続できませんでした。インターネット接続を確認して、もう一度お試しください。導入済みの MOD の管理はできます。", "Could not reach the download site. Check your connection and try again. You can still manage installed MODs."),
			["HttpError"] = ("配布元から読み込めませんでした（{0}）。時間をおいて、もう一度お試しください。", "The download site returned an error ({0}). Try again later."),
			["NoSource"] = ("この版には、配布元が設定されていません。zip からの追加と、導入済みの MOD の管理はできます。", "This build has no download site yet. You can add MODs from a zip and manage installed MODs."),
			["BadCatalog"] = ("配布中の MOD の一覧を読み込めませんでした。時間をおいて、もう一度お試しください。", "Could not read the MOD list. Try again later."),
			["NewCatalog"] = ("MOD の一覧が新しい形式のため、読み込めません。管理ツールを更新してください。", "The MOD list uses a newer format. Please update this manager."),
			["BadHash"] = ("ダウンロードしたファイルが配布元の一覧と一致しないため、導入を中止しました。", "The downloaded file does not match the list, so it was not installed."),
			["BadZip"] = ("zip を開けませんでした。ファイルが壊れているか、zip 形式ではありません。", "Could not open the zip. It is damaged or not a zip file."),
			["LargeZip"] = ("ファイルが大きすぎるため、導入を中止しました。", "The file is too large, so it was not installed."),
			["UnsafeZip"] = ("zip に、使用できない名前のファイルが含まれています：{0}", "The zip contains a file with an unsafe name: {0}"),
			["ManyMods"] = ("zip に、MOD が 2 つ以上含まれています。MOD ごとに zip を分けてください。", "The zip contains more than one MOD. Use one zip per MOD."),
			["NoManifest"] = ("mod.json がありません。TerraMachina の MOD ではないようです。", "There is no mod.json. This does not look like a TerraMachina MOD."),
			["BadManifest"] = ("mod.json の内容が正しくありません。", "The mod.json is not valid."),
			["ManifestSchema"] = ("mod.json の形式に対応していません。", "This mod.json format is not supported."),
			["MissingFile"] = ("MOD に必要なファイルがありません：{0}", "The MOD is missing a file: {0}"),
			["Duplicate"] = ("同じ ID（{0}）の MOD が、ほかにも導入されています。どちらか一方を削除してください。", "Another MOD with the same ID ({0}) is installed. Remove one of them."),
			["UpdateError"] = ("管理ツールを更新できませんでした。「管理ツールを入手」から配布ページを開き、ダウンロードした exe に置き換えてください。{0}", "Could not update the manager. Open the download page with \"Get manager\" and replace the exe yourself.{0}"),
			["FileError"] = ("ファイルを変更できませんでした。ほかのソフトで開いていないか確認してください。\n{0}", "Could not change the files. Check that no other program is using them.\n{0}")
		};
	}
}
