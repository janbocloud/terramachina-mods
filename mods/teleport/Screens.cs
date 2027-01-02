using System.Reflection;
using Godot;
using TerraMachina;
using TerraMachina.Core;
using Vector2 = Godot.Vector2;

namespace Teleport;

/// <summary>カーソルの位置を、ふだんの画面とマップのそれぞれから求める。マップには、操作の案内も出す</summary>
internal static class Screens
{
	private static readonly Type CanvasType = typeof(TerraMachina.Game).Assembly.GetType("TerraMachina.TerrainMapCanvas", throwOnError: true)!;
	private static readonly FieldInfo World = Reflect.Field(CanvasType, "world");
	private static readonly FieldInfo Center = Reflect.Field(CanvasType, "center");
	private static readonly FieldInfo Scale = Reflect.Field(CanvasType, "pixelsPerTile");
	private static readonly FieldInfo Map = Reflect.Field(typeof(GameUi), "worldMap");
	private static readonly FieldInfo MapCanvas = Reflect.Field(typeof(WorldMapUi), "canvas");
	private static readonly FieldInfo Boarding = Reflect.Field(typeof(WorldMapUi), "boardingStationId");
	private static readonly FieldInfo Teleporter = Reflect.Field(typeof(WorldMapUi), "teleporterSourceId");

	private static Control? attached;
	private static Label? hint;

	public static void Update(TerraMachina.Game game)
	{
		if (Map.GetValue(game.Ui) is not WorldMapUi map || MapCanvas.GetValue(map) is not Control canvas) return;
		if (canvas != attached)
		{
			attached = canvas;
			// マップのダブルクリックは、ゲームでは使われていない (左はドラッグで移動、右はピン)
			canvas.GuiInput += input =>
			{
				if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true, DoubleClick: true } click) Entry.Try(() => FromMap(game, map, canvas, click.Position));
			};
			hint = AddHint(map);
		}
		if (!map.IsVisibleInTree()) return;
		hint!.Visible = Entry.Usable(game) && canvas.Visible && !Choosing(map);
		// 参加者が使う電力はホストの設定で決まり、参加者からは見えない
		if (hint.Visible) hint.Text = Texts.MapHint(Bindings.Label(game.Controls), game.Session.Client ? null : Costs.Map);
	}

	/// <summary>操作の案内。下の段はゲームの案内でいっぱいなので、右上の「×」の左に出す</summary>
	private static Label AddHint(WorldMapUi map)
	{
		Label label = new()
		{
			Name = "TeleportHint", AnchorLeft = 1f, AnchorRight = 1f, OffsetLeft = -660f, OffsetRight = -96f, OffsetTop = 18f, OffsetBottom = 65f,
			HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = Control.MouseFilterEnum.Ignore, AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled,
		};
		label.AddThemeFontSizeOverride("font_size", 16);
		label.AddThemeColorOverride("font_color", new Color("d4b580"));
		map.AddChild(label);
		return label;
	}

	public static void FromCursor(TerraMachina.Game game)
	{
		if (!game.Ui.MapOpen)
		{
			if (game.Ui.BlocksGameplay || !Entry.Usable(game)) return;
			Vector2 at = game.GetGlobalTransformWithCanvas().AffineInverse() * game.GetViewport().GetMousePosition();
			Warp.Request(game, at.X, at.Y, map: false);
			return;
		}
		if (Map.GetValue(game.Ui) is not WorldMapUi map || MapCanvas.GetValue(map) is not Control { Visible: true } canvas) return;
		Vector2 mouse = canvas.GetLocalMousePosition();
		if (new Rect2(Vector2.Zero, canvas.Size).HasPoint(mouse)) FromMap(game, map, canvas, mouse);
	}

	/// <summary>テレポーターの行き先・駅を選ぶマップか</summary>
	private static bool Choosing(WorldMapUi map) => (int)Boarding.GetValue(map)! >= 0 || (int)Teleporter.GetValue(map)! >= 0;

	private static void FromMap(TerraMachina.Game game, WorldMapUi map, Control canvas, Vector2 at)
	{
		if (!Entry.Usable(game) || Choosing(map) || game.Session.LocalPlayer is not { } player) return;
		float scale = (float)Scale.GetValue(canvas)!;
		if (World.GetValue(canvas) is not WorldData world || world.Id != player.World || scale <= 0f) return;
		Vector2 tile = (Vector2)Center.GetValue(canvas)! + (at - canvas.Size / 2f) / scale;
		Warp.Request(game, tile.X * world.CellSize, tile.Y * world.CellSize, map: true);
	}
}
