using System.Reflection;
using Godot;
using HarmonyLib;
using TerraMachina;
using TerraMachina.Core;
using Material = TerraMachina.Core.Material;

namespace TerraMachinaWiki;

public static class WikiMod
{
	private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

	private const string Id = "terramachina.wiki";

	public static void Start(ModContext context)
	{
		Harmony harmony = new(Id);
		// 必要な関数が無いとき (ゲームの更新など) は、この MOD の機能だけを止める
		Try("RequiredMods", () => harmony.Patch(typeof(Simulation).GetConstructors(Members).Single(c => c.GetParameters() is [{ } a, ..] && a.ParameterType == typeof(SessionData)), postfix: Mine(nameof(SimulationPostfix))));
		Try("plants", () =>
		{
			PauseUi.Check();
			Type favorites = typeof(TerraMachina.Game).Assembly.GetType("TerraMachina.PlantFavoriteUi", throwOnError: true)!;
			MethodInfo add = Find(favorites, "AddToggle"), refresh = Find(favorites, "RefreshToggle");
			MethodInfo set = Find(typeof(PlantFavoritesSettings), "SetFavorite"), pause = Find(typeof(GameUi), "ShowPauseMenu");
			PlantTargets.Load(GameSettings.SettingsPath(PlantTargets.FileName));
			harmony.Patch(set, postfix: Mine(nameof(SetFavoritePostfix)));
			harmony.Patch(add, postfix: Mine(nameof(AddTogglePostfix)));
			harmony.Patch(refresh, postfix: Mine(nameof(RefreshTogglePostfix)));
			harmony.Patch(pause, postfix: Mine(nameof(ShowPauseMenuPostfix)));
		});
	}

	private static MethodInfo Find(Type type, string name) => type.GetMethod(name, Members) ?? throw new MissingMethodException(type.Name, name);

	private static HarmonyMethod Mine(string name) => new(typeof(WikiMod).GetMethod(name, Members)!);

	internal static void Try(string part, Action action)
	{
		try
		{
			action();
		}
		catch (Exception error)
		{
			GD.PushWarning($"[terramachina-wiki-mod] {part}: {error}");
		}
	}

	/// <summary>
	/// ゲームにデータを足さない MOD なので、セーブの「必要な MOD」に入れない。MOD を抜いても、セーブを開けるようにする。
	/// 一覧を作る ModRuntime.PrepareSession は設計図シェアもパッチする。同じ関数を 2 つの MOD (別々の Harmony) がパッチすると、
	/// 先の MOD の処理がゲームの読み込んだほうの DLL (Boot で読み込み直す前) につなぎ直され、static の値が空になる。
	/// そのため、それを呼ぶ Simulation のコンストラクターのあとで外し、値は static フィールドではなく定数を使う
	/// </summary>
	private static void SimulationPostfix(SessionData __0) => __0.RequiredMods?.RemoveAll(x => x == Id);

	/// <summary>お気に入りから外した個体は、書き出し対象からも外す</summary>
	private static void SetFavoritePostfix(string __0, Material __1, bool __2, bool __result)
	{
		if (!__2 && __result) Try("favorite", () => PlantTargets.RemovePlant(__0, __1));
	}

	private static void AddTogglePostfix(TerraMachina.Game __0, Material __2, Action? __3, Button __result) => Try("star", () => StarUi.Attach(__0, __result, __2, __3));

	private static void RefreshTogglePostfix(TerraMachina.Game __0, Button __1, Material __2) => Try("star", () =>
	{
		if (__1.GetNodeOrNull<Button>("Favorite" + (int)__2) is { } star) StarUi.Paint(__0, star, __2);
	});

	private static void ShowPauseMenuPostfix(GameUi __instance) => Try("pause", () => PauseUi.Decorate(__instance));
}
