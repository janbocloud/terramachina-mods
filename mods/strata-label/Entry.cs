using System.Reflection;
using Godot;
using Strata;
using TerraMachina;
using TerraMachina.Core;
using GameMaterial = TerraMachina.Core.Material;
using Vector2 = Godot.Vector2;

namespace StrataLabel;

/// <summary>倉庫の「原料」のタイルの右上に、採れるディメンションと階層を出す。ゲームの関数はパッチせず、毎フレーム見て文字を足す</summary>
public static class Entry
{
	private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
	private const string Id = "strata.label";
	private const string LabelName = "StrataLabel";
	/// <summary>ディメンションの追加や改名を反映する間隔</summary>
	private const ulong RefreshInterval = 2000;

	private static readonly FieldInfo? Warehouse = typeof(GameUi).GetField("warehouse", Members);
	private static readonly FieldInfo? Tiles = typeof(WarehouseUi).GetField("materialTiles", Members);
	private static readonly FieldInfo? Bound = typeof(WarehouseUi).GetField("boundMaterials", Members);
	private static readonly FieldInfo? Section = typeof(WarehouseUi).GetField("section", Members);
	private static readonly FieldInfo? Category = typeof(WarehouseUi).GetField("category", Members);

	/// <summary>タイルの文字が始まる位置 (アイコンの右)</summary>
	private const float TextLeft = 58f;

	private static SceneTree tree = null!;
	private static StrataMap? map;
	private static SessionData? mapped;
	private static ulong refreshed;
	private static bool stopped;

	public static void Start(ModContext context)
	{
		tree = (SceneTree)Engine.GetMainLoop();
		tree.ProcessFrame += LeaveSave;
		if (Warehouse == null || Tiles == null || Bound == null || Section == null || Category == null)
		{
			GD.PushWarning("[strata-label] この版のゲームでは使えません (WarehouseUi の中身が違います)");
			return;
		}
		tree.ProcessFrame += Update;
	}

	/// <summary>ゲームにデータを足さない MOD なので、セーブの「必要な MOD」から外す。MOD を抜いても、セーブを開けるようにする</summary>
	private static void LeaveSave()
	{
		if (tree.CurrentScene is TerraMachina.Game { Session: { Running: true, Client: false, Data.RequiredMods: { } mods } }) mods.Remove(Id);
	}

	private static void Update()
	{
		if (stopped) return;
		try
		{
			if (tree.CurrentScene is not TerraMachina.Game { Ui: { } ui, Session: { Running: true, Data: { } data } } || Warehouse!.GetValue(ui) is not WarehouseUi { Visible: true } screen)
			{
				map = null;
				mapped = null;
				return;
			}
			bool raw = (string)Section!.GetValue(screen)! == "materials" && (string)Category!.GetValue(screen)! == "raw";
			ulong now = Time.GetTicksMsec();
			if (raw && (map == null || mapped != data || now - refreshed >= RefreshInterval))
			{
				map = new StrataMap(data);
				mapped = data;
				refreshed = now;
			}
			var tiles = (List<WarehouseMaterialTile>)Tiles!.GetValue(screen)!;
			var materials = (List<GameMaterial>)Bound!.GetValue(screen)!;
			for (int i = 0; i < tiles.Count && i < materials.Count; i++)
			{
				if (tiles[i].Visible) Show(tiles[i], raw ? map!.Find(materials[i]) : null);
			}
		}
		catch (Exception error)
		{
			stopped = true;
			GD.PushError($"[strata-label] 止めました: {error}");
		}
	}

	private static void Show(Button tile, Origin? origin)
	{
		HBoxContainer? row = tile.GetNodeOrNull<HBoxContainer>(LabelName);
		if (origin is not { } from)
		{
			row?.Hide();
			return;
		}
		row ??= AddRow(tile);
		row.Show();
		Label name = row.GetChild<Label>(0), layer = row.GetChild<Label>(1);
		string world = Localization.WorldName(from.World);
		if (name.Text != world) name.Text = world;
		string text = from.Layer < 0 ? "" : Texts.Layer(from.Layer);
		if (layer.Text != text) layer.Text = text;
		// 鉱石の名前は 3 行で、1 行目が同じ高さに来る。その右から始めて、重ならないようにする
		string[] lines = tile.Text.Split('\n');
		float left = TextLeft + (lines.Length < 3 ? 0f : tile.GetThemeFont("font").GetStringSize(lines[0], HorizontalAlignment.Left, -1f, tile.GetThemeFontSize("font_size")).X + 6f);
		if (row.OffsetLeft != left) row.OffsetLeft = left;
	}

	/// <summary>ディメンションの名前は長いことがあるので、入りきらない分を省く。階層はいつも全部出す</summary>
	private static HBoxContainer AddRow(Button tile)
	{
		HBoxContainer row = new()
		{
			Name = LabelName, AnchorLeft = 0f, AnchorRight = 1f, OffsetLeft = TextLeft, OffsetRight = -7f, OffsetTop = 1f, OffsetBottom = 17f,
			MouseFilter = Control.MouseFilterEnum.Ignore, AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled,
		};
		row.AddThemeConstantOverride("separation", 5);
		Label name = Text(new Color("9bb0b8"));
		name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsisForce;
		row.AddChild(name);
		row.AddChild(Text(new Color("f2cf8c")));
		tile.AddChild(row);
		return row;
	}

	private static Label Text(Color color)
	{
		Label label = new() { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
		label.AddThemeFontSizeOverride("font_size", 12);
		label.AddThemeColorOverride("font_color", color);
		return label;
	}
}
