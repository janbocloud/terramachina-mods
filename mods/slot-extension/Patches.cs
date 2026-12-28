using System.Reflection;
using System.Reflection.Emit;
using Godot;
using HarmonyLib;
using TerraMachina;
using TerraMachina.Core;

namespace SlotExtension;

/// <summary>ゲームの関数へのパッチ。どれか 1 つでも当てられないときは、全部外して何もしない (セーブを壊さないため)</summary>
public static class Patches
{
	private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

	/// <summary>ページを切り替えるときの行き先。ふだんは null で、いまのページの中で選ぶ</summary>
	private static int? destination;

	public static void Apply()
	{
		Harmony harmony = new(Entry.Id);
		try
		{
			// 保存するファイルには、ゲームが認める 0〜9 だけを書く
			foreach (string name in new[] { nameof(SaveCodec.WriteAtomic), nameof(SaveCodec.CaptureDungeonCheckpoint) })
			{
				harmony.Patch(Method(typeof(SaveCodec), name), prefix: Mine(nameof(SavePrefix)), finalizer: Mine(nameof(SaveFinalizer)));
			}
			foreach (MethodInfo limited in new[] { Method(typeof(Backpack), nameof(Backpack.Valid)), Method(typeof(Simulation), "SelectSlot"), Method(typeof(ClientActionPrediction), "ConfirmSelection") })
			{
				harmony.Patch(limited, transpiler: Mine(nameof(WidenLimit)));
			}
			harmony.Patch(Method(typeof(DrillAbilityRules), nameof(DrillAbilityRules.FirstHotbarDrill)), prefix: Mine(nameof(FirstDrillPrefix)));
			harmony.Patch(Method(typeof(TerraMachina.Game), nameof(TerraMachina.Game.SelectHotbar)), prefix: Mine(nameof(SelectHotbarPrefix)));
			// 操作の一覧を読む BuildKeyboardControls 自体をパッチすると、作り直された関数に足す前の一覧が埋め込まれる (static readonly のため)。呼び出し元を使う
			harmony.Patch(Method(typeof(SettingsUi), "BuildControls"), prefix: Mine(nameof(BuildControlsPrefix)));
		}
		catch
		{
			harmony.UnpatchAll(Entry.Id);
			throw;
		}
	}

	internal static FieldInfo Field(Type type, string name) => type.GetField(name, Members) ?? throw new MissingFieldException(type.Name, name);

	private static MethodInfo Method(Type type, string name) => type.GetMethods(Members).SingleOrDefault(m => m.Name == name) ?? throw new MissingMethodException(type.Name, name);

	private static HarmonyMethod Mine(string name) => new(Method(typeof(Patches), name));

	/// <summary>同じ列のまま、ページを切り替える</summary>
	internal static void SelectPage(TerraMachina.Game game, Backpack bag, int page)
	{
		destination = page;
		try
		{
			game.SelectHotbar(bag.Selected % Pages.Size);
		}
		finally
		{
			destination = null;
		}
	}

	/// <summary>数字キー・ホイール・コントローラーは 0〜9 で選ぶ。それを、いまのページのスロットに直す</summary>
	private static void SelectHotbarPrefix(TerraMachina.Game __instance, ref int __0)
	{
		if (__0 is >= 0 and < Pages.Size) __0 += (destination ?? Pages.Of(__instance.Session.LocalPlayer?.Bag)) * Pages.Size;
	}

	/// <summary>「10 未満」の検査を「60 未満」にする</summary>
	private static IEnumerable<CodeInstruction> WidenLimit(IEnumerable<CodeInstruction> instructions, MethodBase original)
	{
		List<CodeInstruction> code = instructions.ToList();
		CodeInstruction[] limits = code.Where(c => c.LoadsConstant(Pages.Size)).ToArray();
		if (limits.Length != 1) throw new InvalidOperationException($"{original.Name}: {limits.Length} limits");
		limits[0].opcode = OpCodes.Ldc_I4;
		limits[0].operand = Items.SlotCount;
		return code;
	}

	/// <summary>ドリルアビリティで使うドリルは、いまのページから先に探す。無ければ、ゲームと同じく 1 ページ目から探す</summary>
	private static bool FirstDrillPrefix(PlayerData __0, ref int __result)
	{
		int start = Pages.Of(__0.Bag) * Pages.Size;
		if (start == 0) return true;
		int found = Array.FindIndex(__0.Bag.Slots, start, Pages.Size, s => s is { Count: > 0 } && Items.DrillTier(s.Kind) > 0);
		if (found < 0) return true;
		__result = found;
		return false;
	}

	/// <summary>
	/// 保存する間だけ、選んでいるスロットを 1 ページ目の同じ列にする。10 以上のまま保存すると、MOD を抜いたときにセーブを開けなくなる。
	/// 同じ理由で、セーブの「必要な MOD」からも外す
	/// </summary>
	private static void SavePrefix(SessionData data, out List<(Backpack Bag, int Selected)> __state)
	{
		__state = [];
		data.RequiredMods?.Remove(Entry.Id);
		foreach (PlayerData player in data.Players)
		{
			if (player.Bag is not { Selected: >= Pages.Size and < Items.SlotCount } bag) continue;
			__state.Add((bag, bag.Selected));
			bag.Selected %= Pages.Size;
		}
	}

	private static void SaveFinalizer(List<(Backpack Bag, int Selected)>? __state)
	{
		foreach ((Backpack bag, int selected) in __state ?? []) bag.Selected = selected;
	}

	private static void BuildControlsPrefix(SettingsUi __instance)
	{
		try
		{
			Bindings.Add(__instance.Game.Controls);
		}
		catch (Exception error)
		{
			GD.PushError($"[slot-extension] bindings: {error}");
		}
	}
}
