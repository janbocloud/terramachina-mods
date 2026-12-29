using TerraMachina;

namespace CreativeMode;

/// <summary>画面の文。日本語のほかの言語では英語を出す</summary>
internal static class Texts
{
	private static string T(string ja, string en) => Localization.Locale == "ja" ? ja : en;
	private static string Key(string label) => label.Length > 0 ? label : T("未設定", "not set");

	// セーブデータの編集画面
	public static string CreativeMode => T("クリエイティブモード", "Creative mode");
	public static string SlotTag => T("クリエイティブ", "Creative");
	public static string CreativeTip => T("このセーブデータで、クリエイティブメニューを使えるようにします。", "Enables the creative menu in this save.");
	public static string CreativeNote => T("クリエイティブモードのセーブデータでは、実績が解除されません。", "Achievements are disabled in creative saves.");
	public static string MarkFailed => T("クリエイティブモードの設定を保存できませんでした。", "Could not save the creative mode setting.");

	// 設定画面の「操作」
	public static string MenuTitle => T("クリエイティブメニュー", "Creative menu");
	public static string DemolishKey => T("破壊モード（クリエイティブ）", "Demolition mode (creative)");
	public static string TeleportKey => T("カーソルの位置へテレポート", "Teleport to cursor (creative)");

	// メニュー
	public static string MenuHeading(string key) => T($"クリエイティブメニュー　（{Key(key)} / Esc で閉じる）", $"Creative menu  ({Key(key)} / Esc to close)");
	public static string Invincible => T("無敵", "Invincible");
	public static string InfiniteHover => T("連続ホバー", "Endless hover");
	public static string FreeFlight => T("自由飛行", "Free flight");
	public static string FreeCamera => T("フリーカメラ", "Free camera");
	public static string InfinitePower => T("電力無限", "Infinite power");
	public static string InfinitePlacement => T("無限設置", "Infinite placement");
	public static string ResearchControl => T("研究操作", "Research control");
	public static string Demolish(string key) => T($"破壊モード（{Key(key)}）", $"Demolition mode ({Key(key)})");
	public static string MoveSpeed => T("移動速度", "Move speed");
	public static string RevealMap => T("現在のディメンションのマップを全解放", "Reveal this dimension's map");
	public static string MapRevealed => T("マップを全解放しました。", "The map is fully revealed.");
	public static string MapRequested => T("ホストから地図を受け取っています。\n近くから順に見えるようになります。", "Receiving the map from the host.\nIt fills in from your surroundings.");
	public static string GuestNote => T("マルチプレイの参加者は、自分だけに効く機能を使えます。", "As a guest, you can use the features that only affect you.");
	public static string PlaceOre => T("空の大鉱脈を設置", "Place an empty ore vein");
	public static string PlaceGeyser => T("空の間欠泉を設置", "Place an empty geyser");
	public static string Unavailable => T("（使えません）", " (unavailable)");

	public static string InvincibleTip => T("個人電力が減りません。", "Your personal power never drops.");
	public static string FlightTip => T("壁をすり抜けて飛びます。\n移動キーで動き、スニークを押している間は速くなります。", "Fly through walls with the movement keys.\nHold sneak to go faster.");
	public static string CameraTip => T("移動キーでカメラを動かします。\nShift で速くなります。プレイヤーは動きません。", "Move the camera with the movement keys.\nHold Shift to go faster. The player stays put.");
	public static string PowerTip => T("すべてのディメンションの電力が減りません。\n蓄電できる設備が無いディメンションでは、動かない設備があります。", "Power never drops in any dimension.\nSome machines will not run in a dimension without power storage.");
	public static string PlacementTip => T("設置しても、持ち物と倉庫の数が減りません。\n1 個は持っている必要があります。", "Placing things does not use them up.\nYou need at least one of the item.");
	public static string ResearchTip => T("研究ツリーで、左クリックした研究を素材・時間なしで完了します。\n右クリックで未研究に戻します。\n前提の研究が済んでいるものだけです。", "In the research tree, left-click completes a research for free.\nRight-click undoes it.\nPrerequisites must be complete.");
	public static string DemolishTip => T("ドラッグした範囲の設備・ブロック・岩などをまとめて壊します。\n確認は出ません。", "Drag to demolish machines, blocks and rock in an area.\nThere is no confirmation.");

	// 研究の全解放
	public static string UnlockAll => T("研究を全解放", "Unlock all research");
	public static string KeepAll => T("研究の全解放を固定（戻せません）", "Keep all research (permanent)");
	public static string AllUnlocked => T("研究は全解放済み", "All research unlocked");
	public static string UnlockAllTip => T("1 回目：ゲームを終了するまで、全部の研究を完了にします。\n2 回目：その状態で固定します。", "First press: completes all research until you quit.\nSecond press: makes it permanent.");
	public static string Unlocked => T("研究を全解放しました。\nセーブデータを開き直すと、解放前に戻ります。\nもう一度押すと固定します（戻せません）。", "All research is unlocked.\nIt reverts the next time you load this save.\nPress again to keep it permanently.");
	public static string Kept => T("研究の全解放を固定しました。", "All research is now permanent.");

	// 研究操作
	public static string ResearchDone(string name) => T($"「{name}」を完了しました。", $"Completed {name}.");
	public static string ResearchUndone(string name) => T($"「{name}」を未研究に戻しました。", $"Undid {name}.");
	public static string NeedsPrerequisites => T("先に前提研究を完了してください。", "Complete the prerequisites first.");
	public static string UndoNeeded(string name) => T($"「{name}」の前提になっているので戻せません。先にそちらを戻してください。", $"{name} depends on this. Undo that first.");
	public static string UndoStarting => T("この研究は未研究に戻せません。", "This research cannot be undone.");
	public static string UndoWhileTemporary => T("全解放を固定するまでは、未研究に戻せません。", "Keep all research first to undo single entries.");

	// アイテムの取り出し
	public static string Items => T("アイテムの取り出し", "Take out items");
	public static string Search => T("名前で検索", "Search by name");
	public static string Count => T("個数", "Amount");
	public static string Give => T("取り出す", "Take out");
	public static string Warehouse => T("　〔倉庫〕", "  [warehouse]");
	public static string PickFirst => T("一覧から選んでください。ダブルクリックでも取り出せます。", "Pick an item from the list. Double-click also works.");
	public static string GaveMaterial(string name, int count) => T($"{name} を {count} 個、いまいるディメンションの倉庫に入れました。", $"Put {count} × {name} in this dimension's warehouse.");
	public static string GaveItem(string name, int count) => T($"{name} を {count} 個、持ち物に入れました。", $"Added {count} × {name} to your inventory.");
	public static string GavePart(string name, int count) => T($"持ち物がいっぱいなので、{name} は {count} 個だけ入れました。", $"Your inventory is full. Added only {count} × {name}.");
	public static string BagFull => T("持ち物がいっぱいで入りません。", "Your inventory is full.");
	public static string GiveFailed => T("取り出せませんでした。", "Could not take out the item.");

	// マップ
	public static string MapHint(string key) => key.Length > 0 ? T($"クリエイティブ　ダブルクリック / {key}: テレポート", $"Double-click / {key}: teleport") : T("ダブルクリック: テレポート", "Double-click: teleport");
	public static string TeleportBusy => T("乗り物に乗っているときや移動中は、テレポートできません。", "You cannot teleport while riding or travelling.");
	public static string TeleportBlocked => T("近くに空いている場所がありません。「自由飛行」を ON にすると、そのまま移動できます。", "There is no open space nearby. Turn on free flight to go there anyway.");
	public static string TeleportTimeout => T("地形を受け取れなかったので、元の場所に戻りました。", "The terrain did not arrive, so you were moved back.");
	public static string NotInDungeon => T("遺跡ダンジョンでは使えません。", "Not available in ruin dungeons.");

	// 破壊モード・設置
	public static string DemolishCaption(string key) => T($"破壊モード　ドラッグ：範囲を破壊　右クリック / {Key(key)}：終了", $"Demolition mode   Drag: demolish   Right-click / {Key(key)}: exit");
	public static string PlaceCaption(bool ore) => ore ? T("空の大鉱脈　クリック：設置　右クリック / Esc：終了", "Empty ore vein   Click: place   Right-click / Esc: exit") : T("空の間欠泉　クリック：設置　右クリック / Esc：終了", "Empty geyser   Click: place   Right-click / Esc: exit");
	public static string DemolishBusy => T("移動中は使えません。", "Not available while travelling.");
	public static string RelicKept => T("ミシックコードの入った結晶は残しました。", "Crystals holding mythic codes were kept.");
	public static string NodePlaced => T("設置しました。右クリックで成分を選んでください。", "Placed. Right-click it to choose its resource.");
	public static string NodeWorld => T("このディメンションには設置できません。", "It cannot be placed in this dimension.");
	public static string NodeEdge => T("ディメンションの端には設置できません。", "It cannot be placed at the edge of the dimension.");
	public static string NodeDepth => T("もっと深い場所に設置してください（地表から 18 ブロック分より下）。", "Place it deeper underground.");
	public static string NodeBlocked => T("設備・ブロック・資源などと重なる場所には設置できません。", "Something is in the way.");
	public static string EmptyNode => T("空", "Empty");
	public static string EmptyResource => T("空（成分を選んでください）", "Empty (choose a resource)");
	public static string ChooseTitle(bool ore) => ore ? T("大鉱脈の成分", "Ore vein resource") : T("間欠泉の成分", "Geyser resource");
	public static string OreNote => T("倉庫にあるか、一度手に入れたものを選べます。\n採掘機を置くと変えられません。", "Anything in stock or found before. Locked once an extractor is built.");
	public static string NoOres => T("選べる原鉱がありません。先に採掘して手に入れてください。", "No ores to choose. Mine some first.");
	public static string GeyserNote => T("このディメンションで出せる流体です。\n採取機を置くと変えられません。", "Fluids allowed in this dimension. Locked once a collector is built.");
	public static string ChooseFailed => T("この成分にはできませんでした。", "That resource cannot be used here.");
}
