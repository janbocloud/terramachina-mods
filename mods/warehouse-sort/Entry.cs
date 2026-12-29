using System.Reflection;
using Godot;
using HarmonyLib;
using TerraMachina;
using TerraMachina.Core;
using GameMaterial = TerraMachina.Core.Material;

namespace WarehouseSort;

/// <summary>
/// MOD の本体。
/// 倉庫の画面は、並べ終えた素材の一覧 (visibleMaterials) から、見えている分のタイルだけを描く。
/// 描く直前に一覧を並べ替え・絞り込んだものに差し替えるだけで、倉庫の中身には触れない
/// </summary>
public static class Entry
{
	private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
	private const BindingFlags Internal = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
	internal const string Id = "warehouse.sort";
	private const string ConfigPath = "user://warehouse-sort.cfg";

	private static readonly Type Screen = typeof(WarehouseUi);
	private static FieldInfo warehouse = null!, visible = null!, section = null!, category = null!, grid = null!, scroll = null!, search = null!, revision = null!;
	private static MethodInfo rowHeight = null!, columns = null!;

	private static SceneTree tree = null!;
	private static Toolbar? toolbar;
	private static bool stopped;

	/// <summary>この MOD が最後に作った一覧。いまの一覧と違えば、ゲームが作り直したということ</summary>
	private static GameMaterial[]? applied;
	/// <summary>ゲームが作った、並べ替える前の一覧</summary>
	internal static GameMaterial[] Source { get; private set; } = [];

	// ゲームの中だけで使われている関数
	internal delegate string NameOf(GameMaterial material, IReadOnlyDictionary<int, ResourceProfile>? profiles, WorldData? world);
	internal delegate int ExtractedOf(int material, IReadOnlyDictionary<int, ResourceProfile>? profiles);
	internal static NameOf MaterialName { get; private set; } = null!;
	internal static ExtractedOf LegacyExtracted { get; private set; } = null!;

	private static MethodInfo GameMethod(string type, string name) => typeof(TerraMachina.Game).Assembly.GetType(type, throwOnError: true)!.GetMethod(name, Internal) ?? throw new MissingMethodException(type, name);

	public static void Start(ModContext context)
	{
		tree = (SceneTree)Engine.GetMainLoop();
		tree.ProcessFrame += LeaveSave;
		try
		{
			warehouse = Field(typeof(GameUi), "warehouse");
			visible = Field(Screen, "visibleMaterials");
			section = Field(Screen, "section");
			category = Field(Screen, "category");
			grid = Field(Screen, "grid");
			scroll = Field(Screen, "materialsScroll");
			search = Field(Screen, "search");
			revision = Field(Screen, "materialsRevision");
			rowHeight = Method("get_MaterialRowHeight");
			columns = Method("get_MaterialColumns");
			MaterialName = GameMethod("TerraMachina.IndustryUiSupport", "MaterialName").CreateDelegate<NameOf>();
			LegacyExtracted = GameMethod("TerraMachina.Core.IndustrialSeparation", "LegacyExtracted").CreateDelegate<ExtractedOf>();
			new Harmony(Id).Patch(Method("RefreshVisibleMaterials"), prefix: new HarmonyMethod(typeof(Entry).GetMethod(nameof(BeforeDraw), Members)));
		}
		catch (Exception error)
		{
			GD.PushError($"[warehouse-sort] この版のゲームでは使えません: {error}");
			return;
		}
		LoadOrder();
		tree.ProcessFrame += Update;
	}

	private static FieldInfo Field(Type type, string name) => type.GetField(name, Members) ?? throw new MissingFieldException(type.Name, name);

	private static MethodInfo Method(string name) => Screen.GetMethod(name, Members, Type.EmptyTypes) ?? throw new MissingMethodException(Screen.Name, name);

	/// <summary>ゲームにデータを足さない MOD なので、セーブの「必要な MOD」から外す。MOD を抜いても、セーブを開けるようにする</summary>
	private static void LeaveSave()
	{
		if (tree.CurrentScene is TerraMachina.Game { Session: { Running: true, Client: false, Data.RequiredMods: { } mods } }) mods.Remove(Id);
	}

	/// <summary>並べ替えられるタブの分類。それ以外は空。金属部品は 1 行に 1 つの金属を並べる決まりなので、触らない</summary>
	internal static string Category(WarehouseUi screen) =>
		(string)section.GetValue(screen)! == "materials" && (string)category.GetValue(screen)! is var name && name != "metal-parts" ? name : "";

	private static void Update()
	{
		if (stopped) return;
		try
		{
			if (tree.CurrentScene is not TerraMachina.Game { Ui: { } ui } || warehouse.GetValue(ui) is not WarehouseUi screen) return;
			// 言語を変えるとゲームの画面が作り直されるので、こちらも作り直す
			if (toolbar == null || !toolbar.BelongsTo(screen)) toolbar = new Toolbar(screen, (LineEdit)search.GetValue(screen)!);
			toolbar.Update();
		}
		catch (Exception error)
		{
			Stop(error);
		}
	}

	private static void BeforeDraw(WarehouseUi __instance)
	{
		if (stopped) return;
		try
		{
			string name = Category(__instance);
			if (name.Length == 0 || __instance.Game?.Session is not { Running: true, LocalPlayer: { } player } session) return;
			var list = (List<GameMaterial>)visible.GetValue(__instance)!;
			if (applied != null && list.SequenceEqual(applied)) return;
			Source = list.ToArray();
			applied = Arrange.Apply(Source, name, __instance.Game, session.Data.Worlds[player.World]);
			list.Clear();
			list.AddRange(applied);
			int perRow = (int)columns.Invoke(__instance, null)!, height = (int)rowHeight.Invoke(__instance, null)!;
			Control area = (Control)grid.GetValue(__instance)!;
			area.CustomMinimumSize = new Godot.Vector2(area.CustomMinimumSize.X, (list.Count + perRow - 1) / perRow * height);
			toolbar?.ListChanged();
		}
		catch (Exception error)
		{
			Stop(error);
		}
	}

	internal static int ShownCount => applied?.Length ?? 0;

	/// <summary>条件が変わったときに、ゲームに一覧を作り直させる。toTop なら先頭まで戻す</summary>
	internal static void Rebuild(WarehouseUi screen, bool toTop = true)
	{
		applied = null;
		revision.SetValue(screen, -1);
		if (toTop) ((ScrollContainer)scroll.GetValue(screen)!).ScrollVertical = 0;
		screen.Refresh();
	}

	/// <summary>この MOD だけを止めて、画面をふだんの表示に戻す</summary>
	private static void Stop(Exception error)
	{
		stopped = true;
		GD.PushError($"[warehouse-sort] 止めました: {error}");
		toolbar?.Remove();
		if (toolbar?.Screen is { } screen && GodotObject.IsInstanceValid(screen)) revision.SetValue(screen, -1);
	}

	private static void LoadOrder()
	{
		using ConfigFile config = new();
		if (config.Load(ConfigPath) != Error.Ok) return;
		if (Enum.TryParse(config.GetValue("warehouse", "order", "").AsString(), out Order order) && Enum.IsDefined(order)) Arrange.Order = order;
		if (config.HasSectionKey("warehouse", "bio")) BioSort.Load(config.GetValue("warehouse", "bio", "").AsString());
		else BioSort.LoadOld(Arrange.Order);
	}

	internal static void SaveOrder()
	{
		using ConfigFile config = new();
		config.SetValue("warehouse", "order", Arrange.Order.ToString());
		config.SetValue("warehouse", "bio", BioSort.Save());
		config.Save(ConfigPath);
	}
}
