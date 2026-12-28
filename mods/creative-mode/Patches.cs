using System.Reflection;
using Godot;
using HarmonyLib;
using TerraMachina;
using TerraMachina.Core;

namespace CreativeMode;

/// <summary>ゲームの関数へのパッチ。どれも、クリエイティブモードで遊んでいるときだけ働く</summary>
internal static class Patches
{
	/// <summary>Simulation.Move (壁の判定つきの移動)。移動速度の追加の移動に使う</summary>
	private static Action<PlayerData, WorldData, float, float, bool>? move;

	/// <summary>マルチプレイで相手から受け取ったデータか</summary>
	private static Func<SessionData, bool>? peerData;

	internal struct StepState
	{
		public bool Active, Flight, Fast;
		public int World;
		public float X, Y, Dx, Dy;
	}

	public static void Apply()
	{
		Harmony harmony = new(Entry.Id);
		Entry.Try("session", () => peerData = Getter(typeof(SessionData), "LucidPeerPrediction").CreateDelegate<Func<SessionData, bool>>());
		Entry.Try("session", () => harmony.Patch(Reflect.Method(typeof(ResearchRules), nameof(ResearchRules.Initialize)), prefix: Mine(nameof(InitializePrefix))));
		Entry.Try(Feature.Guests, () =>
		{
			harmony.Patch(Reflect.Method(typeof(SessionData), nameof(SessionData.PublicCopy)), postfix: Mine(nameof(PublicCopyPostfix)));
			harmony.Patch(Reflect.Method(typeof(SessionController), nameof(SessionController.SetInput)), prefix: Mine(nameof(SetInputPrefix)));
		});
		Entry.Try("achievements", () => harmony.Patch(Getter(typeof(SessionController), "CanTrackAchievements"), postfix: Mine(nameof(CanTrackAchievementsPostfix))));
		Entry.Try("input", () =>
		{
			harmony.Patch(Reflect.Method(typeof(TerraMachina.Game), "_Input"), prefix: Mine(nameof(InputPrefix)));
			harmony.Patch(Reflect.Method(typeof(TerraMachina.Game), "_UnhandledInput"), prefix: Mine(nameof(UnhandledInputPrefix)));
		});
		Entry.Try("bindings", () => harmony.Patch(Reflect.Method(typeof(GameControls), "Load"), prefix: Mine(nameof(LoadPrefix)), postfix: Mine(nameof(LoadPostfix))));
		Entry.Try(Feature.Step, () => harmony.Patch(Reflect.Method(typeof(Simulation), "StepPlayer", typeof(PlayerData), typeof(float)), prefix: Mine(nameof(StepPrefix)), postfix: Mine(nameof(StepPostfix))));
		Entry.Try(Feature.Move, () => move = Reflect.Method(typeof(Simulation), "Move", typeof(PlayerData), typeof(WorldData), typeof(float), typeof(float), typeof(bool)).CreateDelegate<Action<PlayerData, WorldData, float, float, bool>>());
		Entry.Try(Feature.Invincible, () => harmony.Patch(Setter(typeof(PlayerData), nameof(PlayerData.Energy)), prefix: Mine(nameof(PlayerEnergyPrefix))));
		Entry.Try(Feature.Power, () =>
		{
			harmony.Patch(Setter(typeof(WorldData), nameof(WorldData.Energy)), prefix: Mine(nameof(WorldEnergyPrefix)));
			harmony.Patch(Reflect.Method(typeof(IndustrialPowerBudget), nameof(IndustrialPowerBudget.TrySpend)), prefix: Mine(nameof(TrySpendPrefix)));
		});
		Entry.Try(Feature.Placement, () => harmony.Patch(Reflect.Method(typeof(Simulation), "Act", typeof(int), typeof(GameCommand), typeof(Func<PlayerData, int, bool>)), prefix: Mine(nameof(ActPrefix)), postfix: Mine(nameof(ActPostfix))));
		Entry.Try(Feature.Research, () =>
		{
			harmony.Patch(Reflect.Method(typeof(Simulation), "StartResearch", typeof(PlayerData), typeof(ResearchKind)), prefix: Mine(nameof(StartResearchPrefix)));
			harmony.Patch(Reflect.Method(typeof(IndustryResearchTreeUi), "AddNode"), postfix: Mine(nameof(AddNodePostfix)));
		});
		Entry.Try(Feature.Nodes, () =>
		{
			harmony.Patch(Reflect.Method(typeof(ResourceNodeRules), nameof(ResourceNodeRules.CanBuild)), postfix: Mine(nameof(CanBuildPostfix)));
			harmony.Patch(Reflect.Method(typeof(ResourceNodeUi), "Refresh"), postfix: Mine(nameof(NodeRefreshPostfix)));
		});
	}

	private static HarmonyMethod Mine(string name) => new(Reflect.Method(typeof(Patches), name));

	private static MethodInfo Getter(Type type, string name) => type.GetProperty(name, Reflect.Members)?.GetGetMethod(true) ?? throw new MissingMemberException(type.Name, name);

	private static MethodInfo Setter(Type type, string name) => type.GetProperty(name, Reflect.Members)?.GetSetMethod(true) ?? throw new MissingMemberException(type.Name, name);

	// ---- セーブデータ ----

	/// <summary>
	/// セーブデータを開くときに、一時的な研究の全解放を元に戻し、セーブの「必要な MOD」から外す
	/// (ゲームにデータを足さない MOD なので、MOD を抜いてもセーブを開けるようにする)。
	/// 同じ関数を 2 つの MOD がパッチすると片方しか効かない。Simulation のコンストラクターはほかの MOD も使うので、その中で呼ばれるこの関数を使う
	/// </summary>
	private static void InitializePrefix(SessionData __0)
	{
		// マルチプレイで受け取ったデータは、相手のもの
		if (peerData?.Invoke(__0) == true) return;
		__0.RequiredMods?.Remove(Entry.Id);
		try
		{
			Research.Restore(__0);
		}
		catch (Exception error)
		{
			GD.PushError($"[creative-mode] research restore: {error}");
		}
	}

	/// <summary>クリエイティブモードのセーブデータでは、実績を記録・解除しない (機能を使っていなくても)</summary>
	private static void CanTrackAchievementsPostfix(SessionController __instance, ref bool __result)
	{
		if (__result && (__instance.Client ? Guests.HostIsCreative(__instance.Data) : SlotMark.Enabled(__instance.Saves, __instance.SelectedSaveId))) __result = false;
	}

	/// <summary>参加者に送るデータ (セーブではない写し) に、クリエイティブモードの印を付ける</summary>
	private static void PublicCopyPostfix(SessionData __instance, SessionData __result)
	{
		if (Entry.Host && __instance == Entry.Sim?.Data) Guests.Mark(__result);
	}

	/// <summary>参加者の操作は、StepPlayer を通らずにホストへ送られる。メニューを開いている間は、送る前に止める</summary>
	private static void SetInputPrefix(SessionController __instance, PlayerInput __0)
	{
		if (!__instance.Client || !Entry.Usable || !(State.MenuOpen || State.FreeCamera || MapTeleport.Waiting)) return;
		__0.Move = 0f;
		__0.Jump = __0.Up = __0.Down = __0.Sneak = false;
		if (State.MenuOpen || MapTeleport.Waiting) __0.Drill = __0.Attack = __0.Interact = false;
	}

	// ---- 操作 ----

	private static bool InputPrefix(TerraMachina.Game __instance, InputEvent __0)
	{
		try
		{
			return !Entry.HandleInput(__instance, __0);
		}
		catch (Exception error)
		{
			GD.PushError($"[creative-mode] input: {error}");
			return true;
		}
	}

	private static bool UnhandledInputPrefix(TerraMachina.Game __instance, InputEvent __0)
	{
		try
		{
			return !Entry.HandleClick(__instance, __0);
		}
		catch (Exception error)
		{
			GD.PushError($"[creative-mode] click: {error}");
			return true;
		}
	}

	private static void LoadPrefix() => Entry.Try("bindings", Bindings.BeforeLoad);

	private static void LoadPostfix(GameControls __instance) => Entry.Try("bindings", () => Bindings.AfterLoad(__instance));

	// ---- プレイヤー ----

	/// <summary>無敵：自分の個人電力 (ゲームでは体力も兼ねる) を減らさない</summary>
	private static void PlayerEnergyPrefix(PlayerData __instance, ref float __0)
	{
		if (State.Invincible && Entry.Host && __instance == Entry.Player && __0 < __instance.Energy) __0 = Math.Min(__instance.Energy, __instance.Capacity);
	}

	/// <summary>電力無限：ディメンションの電力を減らさない</summary>
	private static void WorldEnergyPrefix(WorldData __instance, ref float __0)
	{
		if (!State.InfinitePower || !Entry.Host) return;
		float now = __instance.Energy;
		if (__0 < now) __0 = Math.Min(now, Math.Max(0f, __instance.Capacity));
	}

	private static bool TrySpendPrefix(long __0, ref bool __result)
	{
		if (!State.InfinitePower || !Entry.Host || __0 < 0) return true;
		__result = true;
		return false;
	}

	/// <summary>ゲームが進む前に、満タンにしておく</summary>
	public static void KeepEnergy()
	{
		if (State.Invincible) Entry.Player!.Energy = Entry.Player.Capacity;
		if (!State.InfinitePower) return;
		foreach (WorldData world in Entry.Sim!.Data.Worlds)
		{
			if (!world.Deleted && world.Energy < world.Capacity) world.Energy = world.Capacity;
		}
	}

	private static void StepPrefix(Simulation __instance, PlayerData __0, out StepState __state)
	{
		__state = default;
		if (!Entry.IsLocal(__instance, __0) || !State.Available(Feature.Step)) return;
		PlayerData p = __0;
		__state.Active = true;
		__state.World = p.World;
		if (State.InfiniteHover) p.JetFlightUsedSeconds = 0f;
		PlayerInput input = p.Input ?? new PlayerInput();
		bool waiting = MapTeleport.Waiting;
		bool flight = (State.FreeFlight || waiting) && !p.MountedVehicle && !p.Transferring && p.RailRide == null;
		bool frozen = State.FreeCamera || State.MenuOpen || waiting;
		if (flight)
		{
			__state.Flight = true;
			__state.X = p.X;
			__state.Y = p.Y;
			if (!frozen)
			{
				__state.Dx = Math.Clamp(input.Move, -1f, 1f);
				__state.Dy = (input.Down ? 1f : 0f) - (input.Jump || input.Up ? 1f : 0f);
				__state.Fast = input.Sneak;
			}
			p.Vx = 0f;
			p.Vy = 0f;
		}
		if (!flight && !frozen) return;
		// 動きの入力だけを止める (ゲーム側でジャンプ・噴射・はしごなどが起きないように)
		PlayerInput still = input.Copy();
		still.Move = 0f;
		still.Jump = still.Up = still.Down = still.Sneak = false;
		if (State.MenuOpen) still.Drill = still.Attack = still.Interact = false;
		p.Input = still;
	}

	private static void StepPostfix(Simulation __instance, PlayerData __0, float __1, StepState __state)
	{
		if (!__state.Active) return;
		PlayerData p = __0;
		float dt = __1;
		WorldData[] worlds = __instance.Data.Worlds;
		bool sameWorld = p.World == __state.World && p.World >= 0 && p.World < worlds.Length && !p.Transferring;
		if (__state.Flight && sameWorld)
		{
			WorldData w = worlds[p.World];
			float speed = State.FlightSpeed * State.MoveMultiplier * (__state.Fast ? 3f : 1f);
			p.X = Math.Clamp(__state.X + __state.Dx * speed * dt, 12f, Math.Max(12f, w.TerrainWidth * w.CellSize - 12f));
			p.Y = Math.Clamp(__state.Y + __state.Dy * speed * dt, 15f, Math.Max(15f, w.TerrainHeight * w.CellSize - 15f));
			p.Vx = p.Vy = 0f;
			p.OnGround = p.Flying = p.JumpAscent = false;
		}
		else if (!__state.Flight && move != null && State.MoveIndex != State.NormalMove && sameWorld && !p.MountedVehicle && p.RailRide == null)
		{
			// ゲームが動かした分に (倍率 − 1) 倍を足す。壁の判定はゲームの Move のまま
			float extra = p.Vx * dt * (State.MoveMultiplier - 1f);
			if (Math.Abs(extra) > 0.0001f) move(p, worlds[p.World], extra, 0f, p.OnGround);
		}
		if (State.InfiniteHover) p.JetFlightUsedSeconds = 0f;
	}

	// ---- 設置・研究・資源 ----

	private static void ActPrefix(Simulation __instance, int __0, GameCommand __1, out Placement.Before? __state)
	{
		__state = null;
		if (!State.InfinitePlacement || !Entry.Host || __instance != Entry.Sim || Entry.Player!.Id != __0 || !Placement.Places(__1.Kind)) return;
		Placement.Before? before = null;
		Entry.Try(Feature.Placement, () => before = Placement.Remember(Entry.Player, Entry.World));
		__state = before;
	}

	private static void ActPostfix(Placement.Before? __state)
	{
		if (__state != null) Entry.Try(Feature.Placement, __state.Restore);
	}

	private static bool StartResearchPrefix(Simulation __instance, PlayerData __0, ResearchKind __1, ref string __result)
	{
		if (!State.ResearchControl || !Entry.Host || !Entry.IsLocal(__instance, __0)) return true;
		string? result = null;
		Entry.Try(Feature.Research, () => result = Research.Complete(__instance.Data, __1));
		if (result == null) return true;
		__result = result;
		// ゲームはコマンドの返事を画面に出さないことがあるので、自分で知らせる
		Entry.Notice(result);
		return false;
	}

	private static void AddNodePostfix(IndustryResearchTreeUi __instance, ResearchDefinition __0) => Entry.Try(Feature.Research, () => Research.AttachNode(__instance, __0.Kind));

	private static void CanBuildPostfix(WorldData __0, int __2, int __3, ref bool __result)
	{
		if (__result && ResourceNodeRules.FindAt(__0, __2, __3) is { } node && CreativeNodes.IsEmpty(__0, node)) __result = false;
	}

	private static void NodeRefreshPostfix(ResourceNodeUi __instance) => Entry.Try(Feature.Nodes, () => NodePicker.ShowEmpty(__instance));
}
