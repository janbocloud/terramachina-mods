using System.Reflection;
using Godot;
using HarmonyLib;
using TerraMachina;
using TerraMachina.Core;

namespace BlueprintShare;

public static class ShareMod
{
	private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

	private static string id = "";

	internal static string ImportCommand => $"mod:{id}:{Transfer.Command}";

	public static void Start(ModContext context)
	{
		id = context.Id;
		Harmony harmony = new(id);
		// 必要な関数が無いとき (ゲームの更新など) は、この MOD の機能だけを止める
		Try("PrepareSession", () => harmony.Patch(Find(typeof(ModRuntime), "PrepareSession"), postfix: Mine(nameof(PrepareSessionPostfix))));
		Try("import", () =>
		{
			Importer.Check();
			context.OnCommand(Transfer.Command, Transfer.Receive);
			ShareUi.Check();
			harmony.Patch(Find(typeof(ConstructionUi), "Refresh"), postfix: Mine(nameof(RefreshPostfix)));
			((SceneTree)Engine.GetMainLoop()).ProcessFrame += ShareUi.Frame;
		});
	}

	private static MethodInfo Find(Type type, string name) => type.GetMethod(name, Members) ?? throw new MissingMethodException(type.Name, name);

	private static HarmonyMethod Mine(string name) => new(typeof(ShareMod).GetMethod(name, Members)!);

	private static void Try(string part, Action action)
	{
		try
		{
			action();
		}
		catch (Exception error)
		{
			GD.PushWarning($"[blueprint-share] {part}: {error.Message}");
		}
	}

	/// <summary>ゲームにデータを足さない MOD なので、セーブの「必要な MOD」に入れない。MOD を抜いても、セーブを開けるようにする</summary>
	private static void PrepareSessionPostfix(SessionData __0) => __0.RequiredMods?.RemoveAll(x => x == id);

	private static void RefreshPostfix(ConstructionUi __instance) => Try("ui", () => ShareUi.Decorate(__instance));
}
