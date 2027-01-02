using Godot;
using TerraMachina;

namespace InventoryRefill;

/// <summary>持ち物のタイル 1 つに足す、オレンジの枠と Alt+クリックの処理</summary>
internal sealed class LockMark
{
	private const string NodeName = "InventoryRefillMark";
	private static readonly Color Orange = new("ff9a2e");
	private static readonly Dictionary<ulong, LockMark> Marks = [];

	private readonly WarehousePortableTile tile;
	private readonly Panel frame;
	private readonly Label target;

	public static LockMark Of(WarehousePortableTile tile)
	{
		ulong id = tile.GetInstanceId();
		if (!Marks.TryGetValue(id, out LockMark? mark))
		{
			Marks[id] = mark = new LockMark(tile);
			tile.TreeExited += () => Marks.Remove(id);
		}
		return mark;
	}

	public static void RemoveAll(Node grid)
	{
		foreach (Node tile in grid.GetChildren()) (tile.GetNodeOrNull(NodeName) as Control)?.Hide();
	}

	private LockMark(WarehousePortableTile tile)
	{
		this.tile = tile;
		// タイルの背景より上に描くので、子にする
		frame = new Panel { Name = NodeName, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
		frame.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		frame.AddThemeStyleboxOverride("panel", new StyleBoxFlat
		{
			DrawCenter = false, BorderColor = Orange,
			BorderWidthLeft = 3, BorderWidthTop = 3, BorderWidthRight = 3, BorderWidthBottom = 3,
			CornerRadiusTopLeft = 5, CornerRadiusTopRight = 5, CornerRadiusBottomLeft = 5, CornerRadiusBottomRight = 5,
		});
		target = new Label { Position = new Vector2(7f, 3f), MouseFilter = Control.MouseFilterEnum.Ignore, AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled };
		target.AddThemeFontSizeOverride("font_size", 13);
		target.AddThemeColorOverride("font_color", Orange);
		target.AddThemeColorOverride("font_outline_color", new Color("07151d"));
		target.AddThemeConstantOverride("outline_size", 4);
		frame.AddChild(target);
		tile.AddChild(frame);
		tile.GuiInput += OnInput;
	}

	/// <summary>count はロックした個数。0 ならロックしていない。いまの個数と違うときだけ、左上に出す</summary>
	public void Show(long count)
	{
		frame.Visible = count > 0;
		if (count > 0) target.Text = count == tile.Quantity ? "" : count.ToString("#,0");
	}

	/// <summary>GuiInput の信号はタイル自身の処理より先に来る。ここで受け取り済みにすると、ふだんのクリック (倉庫へ移す) は起きない</summary>
	private void OnInput(InputEvent input)
	{
		if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true, AltPressed: true } || tile.Warehouse.DismantleMode) return;
		tile.AcceptEvent();
		Entry.Toggle(tile);
	}
}
