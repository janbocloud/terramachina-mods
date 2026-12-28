using System.Reflection;
using Godot;
using TerraMachina;
using TerraMachina.Core;

namespace SaveCopy;

/// <summary>セーブデータの編集画面 (SaveSlotsUi) に「コピー」を足す。画面の関数はパッチせず、毎フレーム見てボタンを足す</summary>
public static class Entry
{
	private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
	private const string Id = "save.copy";
	private const string ButtonName = "SaveCopyButton";

	private static readonly FieldInfo? Slots = typeof(GameUi).GetField("saveSlots", Members);
	private static readonly FieldInfo? EditorPage = typeof(SaveSlotsUi).GetField("editorPage", Members);
	private static readonly FieldInfo? Editing = typeof(SaveSlotsUi).GetField("editing", Members);
	private static readonly FieldInfo? Selected = typeof(SaveSlotsUi).GetField("selected", Members);
	private static readonly FieldInfo? Status = typeof(SaveSlotsUi).GetField("status", Members);
	private static readonly FieldInfo? Order = typeof(SaveSlotsUi).GetField("displayOrder", Members);
	private static readonly FieldInfo? Scroll = typeof(SaveSlotsUi).GetField("slotScroll", Members);
	private static readonly MethodInfo? ShowList = typeof(SaveSlotsUi).GetMethod("ShowList", Members, [typeof(string)]);

	private static SceneTree tree = null!;
	private static bool stopped;

	public static void Start(ModContext context)
	{
		tree = (SceneTree)Engine.GetMainLoop();
		tree.ProcessFrame += LeaveSave;
		if (Slots == null || EditorPage == null || Editing == null || Selected == null || Status == null || Order == null || Scroll == null || ShowList == null)
		{
			GD.PushWarning("[save-copy] この版のゲームでは使えません (SaveSlotsUi の中身が違います)");
			return;
		}
		tree.ProcessFrame += Update;
	}

	/// <summary>
	/// ゲームにデータを足さない MOD なので、セーブの「必要な MOD」に入れない。MOD を抜いても、セーブを開けるようにする。
	/// 同じ関数を 2 つの MOD がパッチすると片方しか効かないので、パッチせずに、開いているセーブデータを見て外す
	/// </summary>
	private static void LeaveSave()
	{
		if (tree.CurrentScene is TerraMachina.Game { Session: { Running: true, Client: false, Data.RequiredMods: { } mods } }) mods.Remove(Id);
	}

	private static void Update()
	{
		if (stopped) return;
		try
		{
			if (tree.CurrentScene is not TerraMachina.Game { Ui: { } ui } game || Slots!.GetValue(ui) is not SaveSlotsUi { Visible: true } screen) return;
			if (EditorPage!.GetValue(screen) is not Control { Visible: true } page) return;
			Button button = page.GetNodeOrNull<Button>(ButtonName) ?? AddButton(game, screen, page);
			// 「新しい世界を作成」でも同じ画面を使う。まだ無いセーブデータはコピーできない
			button.Visible = Editing!.GetValue(screen) != null && !game.Session.Running;
		}
		catch (Exception error)
		{
			stopped = true;
			GD.PushError($"[save-copy] 止めました: {error}");
		}
	}

	private static Button AddButton(TerraMachina.Game game, SaveSlotsUi screen, Control page)
	{
		Button button = new()
		{
			Name = ButtonName,
			Text = Texts.Copy,
			TooltipText = Texts.CopyTip,
			AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled,
			// 下の段の「一覧へ戻る」と「変更を保存」の間
			Position = new Vector2(521f, 646f),
			Size = new Vector2(210f, 49f),
			MouseDefaultCursorShape = Control.CursorShape.PointingHand,
		};
		button.Pressed += () =>
		{
			game.Sounds.Play("click");
			Copy(game, screen);
		};
		page.AddChild(button);
		return button;
	}

	private static void Copy(TerraMachina.Game game, SaveSlotsUi screen)
	{
		if (Editing!.GetValue(screen) is not SaveSlotInfo editing || game.Session.Running) return;
		try
		{
			SaveSlotStore saves = game.Session.Saves;
			SaveSlotInfo copy = SlotCopier.Copy(saves, editing.Id);
			// 新しい世界を作ったときと同じく、一覧の先頭に置いて選ぶ
			((DisplayOrderSettings)Order!.GetValue(screen)!).PlaceNewFirst("save-slots", saves.List().Select(s => s.Id).ToArray(), copy.Id);
			Selected!.SetValue(screen, copy);
			ShowList!.Invoke(screen, [Texts.Copied(copy.Name)]);
			((ScrollContainer)Scroll!.GetValue(screen)!).ScrollVertical = 0;
		}
		catch (Exception error)
		{
			GD.PushError($"[save-copy] {error}");
			((Label)Status!.GetValue(screen)!).Text = Texts.Failed;
		}
	}
}
