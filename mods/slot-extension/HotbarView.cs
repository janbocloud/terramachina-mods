using System.Reflection;
using Godot;
using TerraMachina;

namespace SlotExtension;

/// <summary>画面のホットバー。10 個の枠が指すスロットをページに合わせて変え、ページの番号を出す</summary>
internal sealed class HotbarView
{
	private static readonly FieldInfo Hotbar = Patches.Field(typeof(GameUi), "hotbar");

	private readonly GameUi ui;
	private readonly List<ItemSlot> slots;
	private readonly Label label;
	private readonly List<Control> keys = [];
	private int shown = -1;
	private bool narrow;

	public HotbarView(GameUi ui)
	{
		this.ui = ui;
		slots = (List<ItemSlot>)Hotbar.GetValue(ui)!;
		label = new Label
		{
			Name = "HotbarPage",
			Size = new Vector2(150f, 26f),
			MouseFilter = Control.MouseFilterEnum.Ignore,
			AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled,
		};
		label.AddThemeFontSizeOverride("font_size", 17);
		label.AddThemeColorOverride("font_color", new Color("d5b681"));
		label.AddThemeColorOverride("font_outline_color", new Color("07151d"));
		label.AddThemeConstantOverride("outline_size", 4);
		slots[0].GetParent().AddChild(label);
		foreach (ItemSlot slot in slots)
		{
			// 枠の Draw の信号は、枠の背景より先に来る。子にして、上に描く
			Control key = new() { Name = "SlotKey", MouseFilter = Control.MouseFilterEnum.Ignore };
			key.Draw += () => DrawKey(key, slot);
			slot.AddChild(key);
			keys.Add(key);
		}
	}

	public bool BelongsTo(GameUi other) => ui == other && GodotObject.IsInstanceValid(label);

	public void Show(int page, bool vertical)
	{
		label.Position = new Vector2(slots[0].Position.X, Math.Max(0f, slots[0].Position.Y - 30f));
		if (page == shown && vertical == narrow) return;
		shown = page;
		narrow = vertical;
		// 縦並びのときは、右の目標の表示に重ならないように短くする
		label.Text = vertical ? Texts.ShortPage(page) : Texts.Page(page);
		for (int i = 0; i < slots.Count; i++)
		{
			slots[i].Slot = page * Pages.Size + i;
			slots[i].Refresh();
			keys[i].QueueRedraw();
		}
	}

	/// <summary>ゲームは 1 ページ目の枠にだけキーの番号を描くので、ほかのページでは同じ見た目で描く</summary>
	private static void DrawKey(Control key, ItemSlot slot)
	{
		if (slot.Slot >= Pages.Size) key.DrawString(Localization.JapaneseFont, new Vector2(5f, 16f), ((slot.Slot + 1) % Pages.Size).ToString(), HorizontalAlignment.Left, -1f, 13, new Color("96aaa8"));
	}
}
