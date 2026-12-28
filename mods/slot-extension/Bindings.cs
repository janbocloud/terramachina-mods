using System.Reflection;
using System.Reflection.Emit;
using Godot;
using TerraMachina;

namespace SlotExtension;

/// <summary>
/// 設定画面の「操作」に、この MOD のキーを足す。
/// ゲームは操作の一覧 (GameControls.Actions) から設定画面を作り、controls.cfg に保存する。
/// 読み込み (GameControls.Load) は、割り当てが 1 つでも重なると設定を全部捨てるので、
/// 読み込みのあと、設定画面を作る直前に足し、ゲームの画面が作り直される前に外す。
/// GameControls.Load は creative-mode がパッチしているので、使わない
/// </summary>
internal static class Bindings
{
	public const string Previous = "slot_page_previous";
	public const string Next = "slot_page_next";

	private static readonly FieldInfo ActionsField = Patches.Field(typeof(GameControls), "Actions");
	private static readonly FieldInfo Table = Patches.Field(typeof(GameControls), "bindings");
	private static readonly FieldInfo ConfigPath = Patches.Field(typeof(GameControls), "path");
	private static readonly Action<GameControl[]> SetActions = Setter();

	public static void Remove() => SetActions(Others());

	public static void Add(GameControls controls)
	{
		GameControl[] others = Others();
		GameControl[] mine =
		[
			new GameControl(Previous, Texts.Previous, false, [new GameBinding(Key.Pageup), new GameBinding(Key.None, MouseButton.Xbutton1)]),
			new GameControl(Next, Texts.Next, false, [new GameBinding(Key.Pagedown), new GameBinding(Key.None, MouseButton.Xbutton2)]),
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
		SetActions([.. others, .. mine]);
	}

	private static GameControl[] Others() => ((GameControl[])ActionsField.GetValue(null)!).Where(a => a.Id is not (Previous or Next)).ToArray();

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
