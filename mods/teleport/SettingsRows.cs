using System.Reflection;
using Godot;
using TerraMachina;

namespace Teleport;

/// <summary>
/// 設定画面の「ゲーム」タブに、消費電力の項目を足す。
/// タブはゲームの項目で埋まっているので、スクロールできる枠に移してから、いちばん下に足す
/// </summary>
internal static class SettingsRows
{
	private const string ScrollName = "TeleportSettingsScroll";
	private const float RowHeight = 54f, HeadingHeight = 46f;
	private static readonly FieldInfo Settings = Reflect.Field(typeof(GameUi), "settings");
	private static readonly FieldInfo Pages = Reflect.Field(typeof(SettingsUi), "pages");
	private static readonly FieldInfo Status = Reflect.Field(typeof(SettingsUi), "status");
	private const int GamePage = 4;
	private static SettingsUi? attached;

	public static void Update(TerraMachina.Game game)
	{
		if (Settings.GetValue(game.Ui) is not SettingsUi settings || settings == attached || !settings.IsNodeReady()) return;
		attached = settings;
		Control page = ((List<Control>)Pages.GetValue(settings)!)[GamePage];
		Label status = (Label)Status.GetValue(settings)!;
		ScrollContainer scroll = new()
		{
			Name = ScrollName, Size = page.Size, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true,
		};
		Control content = new() { Name = "Content" };
		float bottom = 0f;
		foreach (Node child in page.GetChildren())
		{
			if (child is Control control) bottom = Math.Max(bottom, control.Position.Y + control.Size.Y);
			page.RemoveChild(child);
			content.AddChild(child);
		}
		scroll.AddChild(content);
		page.AddChild(scroll);
		Panel group = AddGroup(content, bottom + 20f);
		AddRow(group, status, HeadingHeight, map: false);
		AddRow(group, status, HeadingHeight + RowHeight, map: true);
		content.CustomMinimumSize = new Vector2(916f, group.Position.Y + group.Size.Y + 8f);
	}

	/// <summary>この MOD の項目をまとめる、見出し付きの枠。左右の端は、ゲームの項目にそろえる</summary>
	private static Panel AddGroup(Control content, float y)
	{
		Panel group = new() { Name = "TeleportGroup", Position = new Vector2(14f, y), Size = new Vector2(898f, HeadingHeight + RowHeight * 2f + 4f), MouseFilter = Control.MouseFilterEnum.Ignore };
		StyleBoxFlat frame = new() { BgColor = new Color("18323e"), BorderColor = new Color("648782") };
		frame.SetBorderWidthAll(1);
		frame.SetCornerRadiusAll(6);
		group.AddThemeStyleboxOverride("panel", frame);
		content.AddChild(group);
		AddText(group, Texts.Group, new Vector2(16f, 6f), new Vector2(866f, 36f), 19, "d4b580");
		return group;
	}

	/// <summary>見た目は、「画面」タブの「HUDの大きさ」に合わせる</summary>
	private static void AddRow(Control content, Label status, float y, bool map)
	{
		AddText(content, map ? Texts.MapCost : Texts.ScreenCost, new Vector2(16f, y), new Vector2(416f, 46f), 19, "e2e8df");
		HSlider slider = new()
		{
			Name = map ? "TeleportMapCost" : "TeleportScreenCost", Position = new Vector2(440f, y + 7f), Size = new Vector2(340f, 36f),
			MinValue = 0.0, MaxValue = 100.0, Step = 5.0, Scrollable = false, TooltipText = Texts.CostTip, AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled,
		};
		// タブをホイールでスクロールしたときに、値が変わらないようにする (Scrollable)
		slider.Value = Costs.Percent(map);
		Label value = AddText(content, $"{Costs.Percent(map)}%", new Vector2(786f, y), new Vector2(96f, 46f), 18, "81deca");
		value.HorizontalAlignment = HorizontalAlignment.Right;
		content.AddChild(slider);
		slider.ValueChanged += percent =>
		{
			value.Text = $"{percent:0}%";
			status.Text = Costs.Set(map, (int)percent) ? "" : Texts.NotSaved;
		};
	}

	private static Label AddText(Control parent, string text, Vector2 position, Vector2 size, int font, string color)
	{
		Label label = new()
		{
			Text = text, Position = position, Size = size, VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = Control.MouseFilterEnum.Ignore, AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled,
		};
		label.AddThemeFontSizeOverride("font_size", font);
		label.AddThemeColorOverride("font_color", new Color(color));
		parent.AddChild(label);
		return label;
	}
}
