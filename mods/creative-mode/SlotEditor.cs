using System.Reflection;
using Godot;
using TerraMachina;
using TerraMachina.Core;

namespace CreativeMode;

/// <summary>セーブデータの編集画面 (SaveSlotsUi) に「クリエイティブモード」のチェックを足す。画面の関数はパッチせず、毎フレーム見て足す</summary>
internal static class SlotEditor
{
	private const string BoxName = "CreativeModeBox";
	private static readonly FieldInfo Slots = Reflect.Field(typeof(GameUi), "saveSlots");
	private static readonly FieldInfo EditorPage = Reflect.Field(typeof(SaveSlotsUi), "editorPage");
	private static readonly FieldInfo ListPage = Reflect.Field(typeof(SaveSlotsUi), "listPage");
	private static readonly FieldInfo Editing = Reflect.Field(typeof(SaveSlotsUi), "editing");
	private static readonly FieldInfo Selected = Reflect.Field(typeof(SaveSlotsUi), "selected");
	private static readonly FieldInfo Apply = Reflect.Field(typeof(SaveSlotsUi), "apply");
	private static readonly FieldInfo ListStatus = Reflect.Field(typeof(SaveSlotsUi), "listStatus");

	private static bool wasOpen;

	public static void Update(TerraMachina.Game game)
	{
		if (game.Ui == null || Slots.GetValue(game.Ui) is not SaveSlotsUi { Visible: true } screen || EditorPage.GetValue(screen) is not Control { Visible: true } page)
		{
			wasOpen = false;
			return;
		}
		CheckButton box = page.GetNodeOrNull<CheckButton>(BoxName + "/Check") ?? Add(game, screen, page);
		if (!wasOpen)
		{
			// 開いたときに、いまの印を写す。新しい世界は OFF から
			wasOpen = true;
			box.SetPressedNoSignal(Editing.GetValue(screen) is SaveSlotInfo slot && SlotMark.Read(game.Session.Saves, slot.Id));
		}
	}

	private static CheckButton Add(TerraMachina.Game game, SaveSlotsUi screen, Control page)
	{
		// 名前の欄の右。下の段は使わない (「セーブデータのコピー」のボタンが入る)
		VBoxContainer column = new() { Name = BoxName, Position = new Vector2(792f, 141f), Size = new Vector2(236f, 120f), MouseFilter = Control.MouseFilterEnum.Ignore };
		CheckButton box = new() { Name = "Check", Text = Texts.CreativeMode, TooltipText = Texts.CreativeTip, AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled, CustomMinimumSize = new Vector2(236f, 48f), MouseDefaultCursorShape = Control.CursorShape.PointingHand };
		box.AddThemeFontSizeOverride("font_size", 17);
		column.AddChild(box);
		Label note = new() { Text = Texts.CreativeNote, AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(236f, 0f), MouseFilter = Control.MouseFilterEnum.Ignore };
		note.AddThemeFontSizeOverride("font_size", 14);
		note.AddThemeColorOverride("font_color", new Color("9bb0b8"));
		column.AddChild(note);
		page.AddChild(column);
		// ゲームの処理のあとに動く。保存できていれば、一覧に戻っている
		((Button)Apply.GetValue(screen)!).Pressed += () =>
		{
			if (ListPage.GetValue(screen) is not Control { Visible: true } || Selected.GetValue(screen) is not SaveSlotInfo saved) return;
			try
			{
				if (SlotMark.Read(game.Session.Saves, saved.Id) != box.ButtonPressed) SlotMark.Write(game.Session.Saves, saved.Id, box.ButtonPressed);
			}
			catch (Exception error) when (error is IOException or UnauthorizedAccessException)
			{
				GD.PushError($"[creative-mode] {error}");
				((Label)ListStatus.GetValue(screen)!).Text = Texts.MarkFailed;
			}
		};
		return box;
	}
}
