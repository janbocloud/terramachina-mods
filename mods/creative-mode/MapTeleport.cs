using System.Reflection;
using Godot;
using TerraMachina;
using TerraMachina.Core;
using Vector2 = Godot.Vector2;

namespace CreativeMode;

/// <summary>
/// マップをダブルクリックした場所 (またはキーを押したときのマウスの場所) へ動く。
/// マップを開いていないときは、キーで、ゲームの画面のカーソルの位置へ動く。
/// マップのダブルクリックは、ゲームでは使われていない (左はドラッグで移動、右はピン)
/// </summary>
internal static class MapTeleport
{
	private static readonly Type CanvasType = Reflect.GameType("TerraMachina.TerrainMapCanvas");
	private static readonly FieldInfo World = Reflect.Field(CanvasType, "world");
	private static readonly FieldInfo Center = Reflect.Field(CanvasType, "center");
	private static readonly FieldInfo Scale = Reflect.Field(CanvasType, "pixelsPerTile");
	private static readonly FieldInfo Map = Reflect.Field(typeof(GameUi), "worldMap");
	private static readonly FieldInfo MapCanvas = Reflect.Field(typeof(WorldMapUi), "canvas");
	private static readonly FieldInfo Boarding = Reflect.Field(typeof(WorldMapUi), "boardingStationId");
	private static readonly FieldInfo Teleporter = Reflect.Field(typeof(WorldMapUi), "teleporterSourceId");

	private static Control? attached;
	private static Label? hint;

	/// <summary>行き先の地形を待っている間の情報。From は元の場所</summary>
	private sealed record Arrival(int World, Vector2 To, Vector2 From, ulong Started);
	private static Arrival? arrival;
	private const ulong WaitLimit = 15000;
	/// <summary>空いている場所を探す範囲 (ゲームは 8 マス先まで見る) と、プレイヤーの大きさの分</summary>
	private const int SearchTiles = 11;

	/// <summary>参加者は近くの地形しか受け取っていない。遠くへ動いたら、地形が届くまでプレイヤーを止めておく</summary>
	public static bool Waiting => arrival != null;

	public static void Cancel() => arrival = null;

	public static void Update(TerraMachina.Game game)
	{
		Arrive(game);
		if (!Entry.Usable || Map.GetValue(game.Ui) is not WorldMapUi map || MapCanvas.GetValue(map) is not Control canvas)
		{
			if (GodotObject.IsInstanceValid(hint)) hint!.Hide();
			return;
		}
		if (canvas != attached)
		{
			attached = canvas;
			canvas.GuiInput += input =>
			{
				if (Entry.Usable && input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true, DoubleClick: true } click) Entry.Try(Feature.Teleport, () => Teleport(game, map, canvas, click.Position));
			};
			hint = AddHint(map);
		}
		if (!map.IsVisibleInTree()) return;
		// 資源統計などを開いているとき・テレポーターの行き先を選ぶときは出さない
		hint!.Visible = canvas.Visible && !Choosing(map);
		hint.Text = Texts.MapHint(Bindings.Label(game.Controls, Bindings.Teleport));
	}

	/// <summary>操作の案内。下の段はゲームの案内でいっぱいなので、右上の「×」の左に出す</summary>
	private static Label AddHint(WorldMapUi map)
	{
		Label label = new()
		{
			Name = "CreativeTeleportHint", AnchorLeft = 1f, AnchorRight = 1f, OffsetLeft = -560f, OffsetRight = -96f, OffsetTop = 18f, OffsetBottom = 65f,
			HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = Control.MouseFilterEnum.Ignore, AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled,
		};
		label.AddThemeFontSizeOverride("font_size", 16);
		label.AddThemeColorOverride("font_color", new Color("d4b580"));
		map.AddChild(label);
		return label;
	}

	public static void TeleportToMouse(TerraMachina.Game game)
	{
		if (Map.GetValue(game.Ui) is not WorldMapUi map || MapCanvas.GetValue(map) is not Control canvas) return;
		Vector2 at = canvas.GetLocalMousePosition();
		if (new Rect2(Vector2.Zero, canvas.Size).HasPoint(at)) Teleport(game, map, canvas, at);
	}

	/// <summary>ふだんの画面で、カーソルの位置へ動く。フリーカメラの間は、カメラに映っている場所になる</summary>
	public static void TeleportToCursor(TerraMachina.Game game)
	{
		if (Entry.World is not { } world) return;
		Vector2 at = Entry.ToWorld(game, game.GetViewport().GetMousePosition());
		Go(game, world, at.X, at.Y);
	}

	/// <summary>テレポーターの行き先・駅を選ぶマップか</summary>
	private static bool Choosing(WorldMapUi map) => (int)Boarding.GetValue(map)! >= 0 || (int)Teleporter.GetValue(map)! >= 0;

	private static void Teleport(TerraMachina.Game game, WorldMapUi map, Control canvas, Vector2 at)
	{
		if (Choosing(map)) return;
		if (World.GetValue(canvas) is not WorldData world || Entry.World != world) return;
		float scale = (float)Scale.GetValue(canvas)!;
		if (scale <= 0f) return;
		Vector2 tile = (Vector2)Center.GetValue(canvas)! + (at - canvas.Size / 2f) / scale;
		Go(game, world, tile.X * world.CellSize, tile.Y * world.CellSize);
	}

	/// <summary>ワールドの座標 (px) へ動く</summary>
	private static void Go(TerraMachina.Game game, WorldData world, float x, float y)
	{
		PlayerData p = Entry.Player!;
		if (p.MountedVehicle || p.Transferring || p.RailRide != null || !p.Active)
		{
			Entry.Notice(Texts.TeleportBusy);
			return;
		}
		if (DungeonRules.IsDungeonWorld(world))
		{
			Entry.Notice(Texts.NotInDungeon);
			return;
		}
		if (x < 0f || y < 0f || x >= world.TerrainWidth * world.CellSize || y >= world.TerrainHeight * world.CellSize) return;
		if (!Loaded(world, x, y))
		{
			arrival = new Arrival(world.Id, new Vector2(x, y), arrival?.From ?? new Vector2(p.X, p.Y), Time.GetTicksMsec());
			Put(p, world, x, y);
			game.Sounds.Play("gate");
			return;
		}
		if (Land(world, ref x, ref y))
		{
			arrival = null;
			Put(p, world, x, y);
			game.Sounds.Play("gate");
		}
		else Entry.Notice(Texts.TeleportBlocked);
	}

	private static bool Loaded(WorldData world, float x, float y)
	{
		int left = Math.Clamp((int)(x / world.CellSize) - SearchTiles, 0, world.TerrainWidth - 1), top = Math.Clamp((int)(y / world.CellSize) - SearchTiles, 0, world.TerrainHeight - 1);
		int right = Math.Min(left + 2 * SearchTiles + 1, world.TerrainWidth), bottom = Math.Min(top + 2 * SearchTiles + 1, world.TerrainHeight);
		return world.IsTerrainRegionLoaded(left, top, right - left, bottom - top);
	}

	/// <summary>地形が届いたら、空いている場所へ下ろす。空いていなければ元の場所へ戻す</summary>
	private static void Arrive(TerraMachina.Game game)
	{
		if (arrival is not { } wait) return;
		if (Entry.Player is not { } p || Entry.World is not { } world || world.Id != wait.World || p.Transferring || !p.Active)
		{
			arrival = null;
			return;
		}
		(float x, float y) = (wait.To.X, wait.To.Y);
		bool loaded = Loaded(world, x, y);
		if (!loaded && Time.GetTicksMsec() - wait.Started < WaitLimit) return;
		arrival = null;
		if (loaded && Land(world, ref x, ref y))
		{
			Put(p, world, x, y);
			return;
		}
		Put(p, world, wait.From.X, wait.From.Y);
		Entry.Notice(loaded ? Texts.TeleportBlocked : Texts.TeleportTimeout);
	}

	private static bool Land(WorldData world, ref float x, ref float y)
	{
		// 岩の中なら、テレポーターと同じく近くの空いている場所へずらす
		if (TeleporterRules.TryNearbyClearPosition(world, x, y, out float clearX, out float clearY)) (x, y) = (clearX, clearY);
		else return State.FreeFlight;
		return true;
	}

	private static void Put(PlayerData p, WorldData world, float x, float y)
	{
		p.X = Math.Clamp(x, 12f, world.TerrainWidth * world.CellSize - 12f);
		p.Y = Math.Clamp(y, 14f, world.TerrainHeight * world.CellSize - 14f);
		p.Vx = p.Vy = 0f;
		p.OnGround = false;
	}
}
