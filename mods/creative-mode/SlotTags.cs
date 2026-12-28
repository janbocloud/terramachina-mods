using System.Reflection;
using Godot;
using TerraMachina;

namespace CreativeMode;

/// <summary>セーブデータの選択画面で、クリエイティブモードのセーブデータに印を出す。画面の関数はパッチせず、毎フレーム見て足す</summary>
internal static class SlotTags
{
	private const string TagName = "CreativeModeTag";
	private static readonly FieldInfo Slots = Reflect.Field(typeof(GameUi), "saveSlots");
	private static readonly FieldInfo ListPage = Reflect.Field(typeof(SaveSlotsUi), "listPage");
	private static readonly FieldInfo Buttons = Reflect.Field(typeof(SaveSlotsUi), "slotButtons");

	public static void Update(TerraMachina.Game game)
	{
		if (game.Ui == null || Slots.GetValue(game.Ui) is not SaveSlotsUi { Visible: true } screen || ListPage.GetValue(screen) is not Control { Visible: true }) return;
		foreach ((string id, Button button) in (Dictionary<string, Button>)Buttons.GetValue(screen)!)
		{
			// 一覧はゲームが開くたびに作り直す。印のファイルを読むのは、行ごとに 1 回だけ
			if (button.HasMeta(TagName)) continue;
			button.SetMeta(TagName, true);
			if (SlotMark.Read(game.Session.Saves, id)) button.AddChild(Create());
		}
	}

	private static PanelContainer Create()
	{
		// 下の段 (プレイ時間) の右端。上の段は、長い名前だと右端まで届く
		PanelContainer tag = new() { Name = TagName, MouseFilter = Control.MouseFilterEnum.Ignore, GrowHorizontal = Control.GrowDirection.Begin, GrowVertical = Control.GrowDirection.Begin };
		tag.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
		tag.OffsetLeft = tag.OffsetRight = -14f;
		tag.OffsetTop = tag.OffsetBottom = -12f;
		tag.AddThemeStyleboxOverride("panel", new StyleBoxFlat
		{
			BgColor = new Color("3a2f12"), BorderColor = new Color("e0b04a"),
			BorderWidthLeft = 1, BorderWidthTop = 1, BorderWidthRight = 1, BorderWidthBottom = 1,
			CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4, CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4,
			ContentMarginLeft = 10f, ContentMarginRight = 10f, ContentMarginTop = 1f, ContentMarginBottom = 2f
		});
		Label text = new() { Text = Texts.SlotTag, AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled, MouseFilter = Control.MouseFilterEnum.Ignore };
		text.AddThemeFontSizeOverride("font_size", 14);
		text.AddThemeColorOverride("font_color", new Color("ffd98a"));
		tag.AddChild(text);
		return tag;
	}
}
