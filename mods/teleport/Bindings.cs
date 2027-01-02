using System.Reflection;
using System.Reflection.Emit;
using Godot;
using HarmonyLib;
using TerraMachina;

namespace Teleport;

/// <summary>
/// 設定画面の「操作」に、この MOD のキーを足す。
/// ゲームは操作の一覧 (GameControls.Actions) から設定画面を作り、controls.cfg に保存する。
/// 読み込み (GameControls.Load) は、割り当てが 1 つでも重なると設定を全部捨てるので、
/// 読み込みのあと、設定画面を作る直前に足し、ゲームの画面が作り直される前に外す。
/// GameControls.Load は creative-mode、SettingsUi.BuildControls は slot-extension がパッチしているので、使わない
/// </summary>
internal static class Bindings
{
	public const string Teleport = "cursor_teleport";

	/// <summary>creative-mode のテレポートのキー。どちらか片方しか働かないので、同じキーでよい</summary>
	private const string Creative = "creative_teleport";

	private static readonly FieldInfo ActionsField = Reflect.Field(typeof(GameControls), "Actions");
	private static readonly FieldInfo Table = Reflect.Field(typeof(GameControls), "bindings");
	private static readonly FieldInfo ConfigPath = Reflect.Field(typeof(GameControls), "path");
	private static readonly Action<GameControl[]> SetActions = Setter();

	/// <summary>操作の一覧を読む BuildKeyboardControls 自体をパッチすると、足す前の一覧が埋め込まれる (static readonly のため)。呼び出し元を使う</summary>
	public static void Apply() => new Harmony(Entry.Id).Patch(Reflect.Method(typeof(SettingsUi), "BuildControlPages"), prefix: new HarmonyMethod(Reflect.Method(typeof(Bindings), nameof(BuildPrefix))));

	private static void BuildPrefix(SettingsUi __instance) => Entry.Try(() => Add(__instance.Game.Controls));

	public static void Remove() => SetActions(Others());

	private static void Add(GameControls controls)
	{
		GameControl mine = new(Teleport, Texts.Key, false, [new GameBinding(Key.T)]);
		GameControl[] others = Others();
		var table = (Dictionary<string, GameBinding[]>)Table.GetValue(controls)!;
		table.Remove(Teleport);
		HashSet<GameBinding> used = table.Where(pair => pair.Key != Creative).SelectMany(pair => pair.Value).Where(b => !b.Empty).ToHashSet();
		using ConfigFile config = new();
		bool loaded = ConfigPath.GetValue(controls) is string { Length: > 0 } path && config.Load(path) == Error.Ok;
		GameBinding[] slots = new GameBinding[GameControls.Slots];
		for (int i = 0; i < slots.Length; i++)
		{
			GameBinding standard = i < mine.Defaults.Length ? mine.Defaults[i] : default;
			GameBinding binding = loaded ? GameBinding.Decode(config.GetValue("controls", $"{Teleport}_{i}", standard.Encode()).AsString()) : standard;
			// ほかの操作に使われているキーは空にする
			if (!binding.Empty && used.Add(binding)) slots[i] = binding;
		}
		table[Teleport] = slots;
		SetActions([.. others, mine]);
	}

	/// <summary>画面に出すキーの名前。割り当てが無ければ空</summary>
	public static string Label(GameControls controls) =>
		((Dictionary<string, GameBinding[]>)Table.GetValue(controls)!).TryGetValue(Teleport, out GameBinding[]? slots) && slots.FirstOrDefault(b => !b.Empty) is { Empty: false } binding ? binding.DisplayLabel : "";

	private static GameControl[] Others() => ((GameControl[])ActionsField.GetValue(null)!).Where(a => a.Id != Teleport).ToArray();

	/// <summary>static readonly のフィールドは FieldInfo.SetValue では書けないので、代入だけの関数を作る</summary>
	private static Action<GameControl[]> Setter()
	{
		DynamicMethod method = new("SetGameControlsActions", null, [typeof(GameControl[])], typeof(GameControls).Module, skipVisibility: true);
		ILGenerator il = method.GetILGenerator();
		il.Emit(OpCodes.Ldarg_0);
		il.Emit(OpCodes.Stsfld, ActionsField);
		il.Emit(OpCodes.Ret);
		return method.CreateDelegate<Action<GameControl[]>>();
	}
}
