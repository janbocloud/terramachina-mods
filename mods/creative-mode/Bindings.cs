using System.Reflection;
using System.Reflection.Emit;
using Godot;
using TerraMachina;

namespace CreativeMode;

/// <summary>
/// 設定画面の「操作」に、この MOD のキーを足す。
/// ゲームは操作の一覧 (GameControls.Actions) から設定画面を作り、controls.cfg に保存する。
/// 読み込み (GameControls.Load) は、割り当てが 1 つでも重なると設定を全部捨てるので、その間だけ元の一覧に戻し、
/// この MOD の分は重なりを確かめて自分で読む
/// </summary>
internal static class Bindings
{
	public const string Menu = "creative_menu";
	public const string Demolish = "creative_demolish";
	public const string Teleport = "creative_teleport";

	private static readonly FieldInfo ActionsField = Reflect.Field(typeof(GameControls), "Actions");
	private static readonly FieldInfo Table = Reflect.Field(typeof(GameControls), "bindings");
	private static readonly FieldInfo ConfigPath = Reflect.Field(typeof(GameControls), "path");
	private static Action<GameControl[]>? setActions;
	private static GameControl[]? original;

	public static void BeforeLoad()
	{
		original ??= (GameControl[])ActionsField.GetValue(null)!;
		setActions ??= Setter();
		setActions(original);
	}

	public static void AfterLoad(GameControls controls)
	{
		GameControl[] mine =
		[
			new GameControl(Menu, Texts.MenuTitle, false, [new GameBinding(Key.F9)]),
			new GameControl(Demolish, Texts.DemolishKey, false, [new GameBinding(Key.F7)]),
			new GameControl(Teleport, Texts.TeleportKey, false, [new GameBinding(Key.T)]),
		];
		var table = (Dictionary<string, GameBinding[]>)Table.GetValue(controls)!;
		foreach (GameControl action in mine) table.Remove(action.Id);
		HashSet<GameBinding> used = table.Values.SelectMany(b => b).Where(b => !b.Empty).ToHashSet();
		using ConfigFile config = new();
		bool loaded = ConfigPath.GetValue(controls) is string { Length: > 0 } path && config.Load(path) == Error.Ok;
		foreach (GameControl action in mine)
		{
			GameBinding[] slots = new GameBinding[GameControls.Slots];
			for (int i = 0; i < slots.Length; i++)
			{
				GameBinding standard = i < action.Defaults.Length ? action.Defaults[i] : default;
				GameBinding binding = loaded ? GameBinding.Decode(config.GetValue("controls", $"{action.Id}_{i}", standard.Encode()).AsString()) : standard;
				// ほかの操作に使われているキーは空にする
				if (!binding.Empty && used.Add(binding)) slots[i] = binding;
			}
			table[action.Id] = slots;
		}
		setActions!([.. original!, .. mine]);
	}

	public static bool Pressed(GameControls controls, InputEvent input, string action)
	{
		if (input is not (InputEventKey or InputEventMouseButton) || !input.IsPressed() || input.IsEcho()) return false;
		return controls.ActionsFor(input).Contains(action);
	}

	/// <summary>画面に出すキーの名前。割り当てが無ければ空</summary>
	public static string Label(GameControls controls, string action)
	{
		try
		{
			return ((Dictionary<string, GameBinding[]>)Table.GetValue(controls)!).TryGetValue(action, out GameBinding[]? slots) ? slots.FirstOrDefault(b => !b.Empty) is { Empty: false } b ? b.DisplayLabel : "" : "";
		}
		catch (InvalidOperationException)
		{
			return "";
		}
	}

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
