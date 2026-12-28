using Godot;
using TerraMachina;
using TerraMachina.Core;
using Vector2 = Godot.Vector2;

namespace CreativeMode;

/// <summary>破壊モードと、大鉱脈・間欠泉を置くときの画面 (範囲・置く場所・外枠)</summary>
internal sealed class Overlay
{
	private enum Mode { None, Demolish, Ore, Geyser }

	private static readonly Color Red = new("ff3b30");
	private static readonly Color Green = new("7be07b");
	private const float Border = 8f;

	private readonly TerraMachina.Game game;
	/// <summary>ワールドの上・ゲームの画面の下</summary>
	private readonly CanvasLayer worldLayer = new() { Name = "CreativeWorldLayer", Layer = 1 };
	private readonly CanvasLayer frameLayer = new() { Name = "CreativeFrameLayer", Layer = 94 };
	private readonly Control drawing = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
	private readonly Control frame = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
	private readonly Label caption = new() { MouseFilter = Control.MouseFilterEnum.Ignore, AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled, HorizontalAlignment = HorizontalAlignment.Center };

	private Mode mode;
	private Vector2I? corner;

	public bool Active => mode != Mode.None;
	public bool Demolishing => mode == Mode.Demolish;

	public Overlay(TerraMachina.Game game)
	{
		this.game = game;
		worldLayer.AddChild(drawing);
		drawing.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		drawing.Draw += DrawWorld;
		frameLayer.AddChild(frame);
		frame.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		frame.Draw += DrawFrame;
		frame.AddChild(caption);
		caption.SetAnchorsPreset(Control.LayoutPreset.TopWide);
		caption.OffsetTop = 14f;
		caption.OffsetBottom = 44f;
		caption.AddThemeFontOverride("font", Localization.Font);
		caption.AddThemeFontSizeOverride("font_size", 18);
		caption.AddThemeColorOverride("font_outline_color", Colors.Black);
		caption.AddThemeConstantOverride("outline_size", 6);
		Node root = game.GetTree().Root;
		root.CallDeferred(Node.MethodName.AddChild, worldLayer);
		root.CallDeferred(Node.MethodName.AddChild, frameLayer);
	}

	public void Free()
	{
		worldLayer.QueueFree();
		frameLayer.QueueFree();
	}

	public void ToggleDemolition() => Set(mode == Mode.Demolish ? Mode.None : Mode.Demolish);

	public void PlaceNode(ResourceNodeKind kind) => Set(kind == ResourceNodeKind.Ore ? Mode.Ore : Mode.Geyser);

	public void Stop() => Set(Mode.None);

	private void Set(Mode next)
	{
		mode = next;
		corner = null;
		if (next != Mode.None && game.Ui != null)
		{
			// 選びかけの建築・開いている設備の画面をやめて、押しっぱなしの採掘も止める
			game.CancelConstructionSelection();
			game.Ui.CloseInspector();
			game.ResetHeld();
		}
		Entry.Menu?.Refresh();
	}

	public void Update()
	{
		bool shown = Active && Entry.Usable && !game.Ui.BlocksGameplay;
		if (!shown) corner = null;
		worldLayer.Visible = shown || (Entry.Usable && !game.Ui.BlocksGameplay);
		// 誤って壊さないように、マップや持ち物を開いている間も外枠は出しておく
		frameLayer.Visible = Active && Entry.Usable;
		caption.Text = mode == Mode.Demolish ? Texts.DemolishCaption(Bindings.Label(game.Controls, Bindings.Demolish)) : Texts.PlaceCaption(mode == Mode.Ore);
		caption.AddThemeColorOverride("font_color", mode == Mode.Demolish ? new Color("ffb3ad") : new Color("f2cf8c"));
		drawing.QueueRedraw();
		frame.QueueRedraw();
	}

	// ---- 操作 ----

	private Vector2I Tile(Vector2 screen, float cell)
	{
		Vector2 at = Entry.ToWorld(game, screen) / cell;
		return new Vector2I(Mathf.FloorToInt(at.X), Mathf.FloorToInt(at.Y));
	}

	/// <summary>資源 (8×5) は、マウスが中央になるように置く</summary>
	private Vector2I NodeCorner(Vector2 screen) => Tile(screen, 32f) - new Vector2I(ResourceNodeRules.Width / 2, ResourceNodeRules.Height / 2);

	public void Press(InputEventMouseButton button)
	{
		if (Entry.World is not { } world) return;
		if (button.ButtonIndex == MouseButton.Right)
		{
			// 範囲を選んでいる途中なら、その範囲だけをやめる
			if (corner != null) corner = null;
			else Stop();
			return;
		}
		if (mode == Mode.Demolish)
		{
			corner = Tile(button.Position, world.CellSize);
			return;
		}
		Entry.Try(Feature.Nodes, () =>
		{
			Vector2I at = NodeCorner(button.Position);
			string error = CreativeNodes.Place(Entry.Sim!.Data, world, mode == Mode.Ore ? ResourceNodeKind.Ore : ResourceNodeKind.Geyser, at.X, at.Y);
			Entry.Notice(error.Length > 0 ? error : Texts.NodePlaced);
			if (error.Length == 0) game.Sounds.Play("click");
		});
	}

	public void Release(Vector2 position)
	{
		if (corner is not { } start || mode != Mode.Demolish || Entry.World is not { } world) return;
		corner = null;
		Rect2I area = Area(start, Tile(position, world.CellSize));
		Entry.Try(Feature.Demolition, () =>
		{
			Entry.Notice(Demolition.Run(Entry.Sim!, Entry.Player!, world, area.Position.X, area.Position.Y, area.Size.X, area.Size.Y));
			game.Sounds.Play("click");
		});
		if (!State.Available(Feature.Demolition)) Stop();
	}

	private static Rect2I Area(Vector2I a, Vector2I b) => new(new Vector2I(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y)), (a - b).Abs() + Vector2I.One);

	// ---- 表示 ----

	private void DrawFrame()
	{
		if (mode != Mode.Demolish) return;
		Vector2 size = frame.Size;
		frame.DrawRect(new Rect2(0f, 0f, size.X, Border), Red);
		frame.DrawRect(new Rect2(0f, size.Y - Border, size.X, Border), Red);
		frame.DrawRect(new Rect2(0f, 0f, Border, size.Y), Red);
		frame.DrawRect(new Rect2(size.X - Border, 0f, Border, size.Y), Red);
	}

	private void DrawWorld()
	{
		if (Entry.World is not { } world) return;
		Transform2D toScreen = game.GetGlobalTransformWithCanvas();
		Rect2 Screen(float x, float y, float width, float height) => new(toScreen * new Vector2(x, y), toScreen.BasisXform(new Vector2(width, height)));
		DrawEmptyNodes(world, Screen);
		if (!Active || game.Ui.BlocksGameplay) return;
		Vector2 mouse = drawing.GetGlobalMousePosition();
		if (mode == Mode.Demolish)
		{
			Vector2I at = Tile(mouse, world.CellSize);
			Rect2I area = Area(corner ?? at, at);
			Box(Screen(area.Position.X * world.CellSize, area.Position.Y * world.CellSize, area.Size.X * world.CellSize, area.Size.Y * world.CellSize), Red);
			return;
		}
		Vector2I node = NodeCorner(mouse);
		bool ok = CreativeNodes.Check(world, node.X, node.Y).Length == 0;
		Box(Screen(node.X * 32f, node.Y * 32f, ResourceNodeRules.Width * 32f, ResourceNodeRules.Height * 32f), ok ? Green : Red);
	}

	private void Box(Rect2 rect, Color color)
	{
		drawing.DrawRect(rect, new Color(color, 0.22f));
		drawing.DrawRect(rect, color, filled: false, width: 2f);
	}

	/// <summary>成分を選んでいない資源の上に「空」と出す</summary>
	private void DrawEmptyNodes(WorldData world, Func<float, float, float, float, Rect2> screen)
	{
		Rect2 view = new(Vector2.Zero, drawing.Size);
		foreach (ResourceNodeData node in world.ResourceNodes)
		{
			if (!CreativeNodes.IsEmpty(world, node)) continue;
			Rect2 rect = screen(node.X * 32f, node.Y * 32f, ResourceNodeRules.Width * 32f, ResourceNodeRules.Height * 32f);
			if (!view.Intersects(rect)) continue;
			Vector2 at = rect.Position + new Vector2(0f, rect.Size.Y * 0.25f);
			drawing.DrawStringOutline(Localization.Font, at, Texts.EmptyNode, HorizontalAlignment.Center, rect.Size.X, 18, 6, Colors.Black);
			drawing.DrawString(Localization.Font, at, Texts.EmptyNode, HorizontalAlignment.Center, rect.Size.X, 18, new Color("f2cf8c"));
		}
	}
}
