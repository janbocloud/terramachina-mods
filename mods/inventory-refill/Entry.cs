using System.Reflection;
using Godot;
using HarmonyLib;
using TerraMachina;
using TerraMachina.Core;

namespace InventoryRefill;

/// <summary>
/// MOD の本体。
/// 倉庫の画面を毎フレーム見て、開いたときに補充し、持ち物のタイルに枠と Alt+クリックの処理を足す。
/// 補充は画面の「倉庫から持ち物へ移す」操作 (WarehouseUi.Transfer) をそのまま使うので、マルチプレイでも働く
/// </summary>
public static class Entry
{
	private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
	internal const string Id = "inventory.refill";

	private static SceneTree tree = null!;
	private static FieldInfo warehouse = null!, bagGrid = null!;
	private static WarehouseUi? opened;
	private static bool stopped;

	public static void Start(ModContext context)
	{
		tree = (SceneTree)Engine.GetMainLoop();
		tree.ProcessFrame += LeaveSave;
		try
		{
			warehouse = Field(typeof(GameUi), "warehouse");
			bagGrid = Field(typeof(WarehouseUi), "bagGrid");
			MethodInfo transfer = typeof(WarehouseUi).GetMethod(nameof(WarehouseUi.Transfer), Members, [typeof(ItemKind), typeof(bool), typeof(int)]) ?? throw new MissingMethodException(nameof(WarehouseUi), nameof(WarehouseUi.Transfer));
			new Harmony(Id).Patch(transfer, prefix: Mine(nameof(BeforeTransfer)), postfix: Mine(nameof(AfterTransfer)));
		}
		catch (Exception error)
		{
			GD.PushError($"[inventory-refill] この版のゲームでは使えません: {error}");
			return;
		}
		tree.ProcessFrame += Update;
	}

	private static FieldInfo Field(Type type, string name) => type.GetField(name, Members) ?? throw new MissingFieldException(type.Name, name);

	private static HarmonyMethod Mine(string name) => new(typeof(Entry).GetMethod(name, Members));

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
			if (tree.CurrentScene is not TerraMachina.Game { Ui: { } ui, Session: { Running: true, LocalPlayer: { } player } session } || warehouse.GetValue(ui) is not WarehouseUi { Visible: true } screen)
			{
				opened = null;
				return;
			}
			if (opened != screen)
			{
				opened = screen;
				Refill(screen, session.Data, player);
			}
			foreach (Node child in ((Node)bagGrid.GetValue(screen)!).GetChildren())
			{
				if (child is WarehousePortableTile tile) LockMark.Of(tile).Show(Locks.Target(session.Data.WorldId, tile.Kind));
			}
		}
		catch (Exception error)
		{
			Stop(error);
		}
	}

	/// <summary>ロックした個数に足りない分を、倉庫から移す。足りない分が倉庫にそろっていないアイテムは、移さない</summary>
	private static void Refill(WarehouseUi screen, SessionData data, PlayerData player)
	{
		foreach ((ItemKind kind, long target) in Locks.All(data.WorldId))
		{
			// Total は、カーソルで持っている分も数える
			long missing = target - player.Bag.Total(kind);
			if (missing <= 0 || PortableWarehouseRules.Count(data.Worlds[player.World], kind) < missing) continue;
			int count = (int)Math.Min(missing, Room(player.Bag, kind));
			if (count > 0) screen.Transfer(kind, withdraw: true, count);
		}
	}

	/// <summary>持ち物に、あと何個入るか</summary>
	private static long Room(Backpack bag, ItemKind kind)
	{
		long limit = Items.Limit(kind);
		return bag.Slots.Sum(slot => slot == null ? limit : slot.Kind == kind ? Math.Max(0L, limit - slot.Count) : 0L);
	}

	/// <summary>Alt+クリック。ロックしていれば外し、していなければ、いまの個数でロックする</summary>
	internal static void Toggle(WarehousePortableTile tile)
	{
		if (stopped || tile.Warehouse.Game.Session is not { Running: true, LocalPlayer: { } player } session) return;
		string world = session.Data.WorldId;
		bool saved = Locks.Set(world, tile.Kind, Locks.Target(world, tile.Kind) > 0 ? 0 : player.Bag.Available(tile.Kind));
		if (!saved) tile.Warehouse.Game.Ui.ShowNotice(Texts.NotSaved);
	}

	private static void BeforeTransfer(WarehouseUi __instance, ItemKind __0, out long __state)
	{
		__state = __instance.Game?.Session?.LocalPlayer?.Bag?.Available(__0) ?? 0;
	}

	/// <summary>持ち物から倉庫へ移したら、ロックを外す。倉庫に入らなかったときは外さない</summary>
	private static void AfterTransfer(WarehouseUi __instance, ItemKind __0, bool __1, long __state)
	{
		if (stopped || __1) return;
		try
		{
			if (__instance.Game.Session is { LocalPlayer: { } player } session && player.Bag.Available(__0) < __state) Locks.Set(session.Data.WorldId, __0, 0);
		}
		catch (Exception error)
		{
			Stop(error);
		}
	}

	/// <summary>この MOD だけを止めて、画面をふだんの表示に戻す</summary>
	private static void Stop(Exception error)
	{
		stopped = true;
		GD.PushError($"[inventory-refill] 止めました: {error}");
		if (opened != null && GodotObject.IsInstanceValid(opened)) LockMark.RemoveAll((Node)bagGrid.GetValue(opened)!);
	}
}
