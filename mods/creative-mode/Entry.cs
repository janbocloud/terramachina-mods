using System.Diagnostics;
using Godot;
using TerraMachina;
using TerraMachina.Core;
using Vector2 = Godot.Vector2;

namespace CreativeMode;

/// <summary>
/// MOD の本体。MOD の型は Godot のノードのサブクラスにできないので、
/// SceneTree の ProcessFrame (描画の前) と PhysicsFrame (ゲームの進行の前) の信号で毎フレームの処理をする
/// </summary>
public static class Entry
{
	internal const string Id = "creative.mode";

	private static SceneTree tree = null!;
	private static CreativeMenu? menu;
	private static Overlay? overlay;
	private static string session = "";
	private static long lastFrame;

	internal static TerraMachina.Game? Game { get; private set; }

	/// <summary>
	/// いまの Simulation と自分のプレイヤー (パッチから見る)。
	/// 参加者の画面では、ホストからデータが届くたびに別のものに入れ替わるので、覚えずに毎回ゲームから取る
	/// </summary>
	internal static Simulation? Sim => Usable ? Game?.Session.Sim : null;
	internal static PlayerData? Player => Usable ? Game?.Session.LocalPlayer : null;

	/// <summary>機能が効く状態か (クリエイティブモードのセーブデータで遊んでいる)</summary>
	internal static bool Usable { get; private set; }

	/// <summary>全機能を使えるか (シングルプレイか、マルチプレイのホスト)。参加者は、自分だけで完結する機能だけを使える</summary>
	internal static bool Host { get; private set; }

	internal static WorldData? World => Player is { } p && Sim is { } sim && p.World >= 0 && p.World < sim.Data.Worlds.Length ? sim.Data.Worlds[p.World] : null;

	internal static CreativeMenu? Menu => menu;
	internal static Overlay? Overlay => overlay;

	public static void Start(ModContext context)
	{
		tree = (SceneTree)Engine.GetMainLoop();
		Patches.Apply();
		Guests.Register(context);
		tree.PhysicsFrame += OnPhysicsFrame;
		tree.ProcessFrame += OnProcessFrame;
	}

	/// <summary>その機能だけを止めて、ログに残す。ゲームは止めない</summary>
	internal static void Fail(string feature, Exception error)
	{
		if (State.Unavailable.Add(feature)) GD.PushError($"[creative-mode] {feature}: {error}");
		State.TurnOff(feature);
		menu?.Refresh();
	}

	internal static void Try(string feature, Action action)
	{
		if (!State.Available(feature)) return;
		try
		{
			action();
		}
		catch (Exception error)
		{
			Fail(feature, error);
		}
	}

	internal static bool IsLocal(Simulation sim, PlayerData p) => Usable && Game?.Session is { } session && p.Id == session.LocalId && sim == session.Sim;

	/// <summary>ゲームの画面の通知に出す</summary>
	internal static void Notice(string text)
	{
		if (text.Length > 0) Game?.Ui?.ShowNotice(text);
	}

	private static void Refresh()
	{
		Game = tree.CurrentScene as TerraMachina.Game;
		SessionController? controller = Game?.Session;
		Usable = controller is { Running: true, LocalPlayer: not null } && (controller.Client ? Guests.HostIsCreative(controller.Data) : SlotMark.Enabled(controller.Saves, controller.SelectedSaveId));
		Host = Usable && !controller!.Client;
		// セーブデータを開き直したら、全部 OFF から始める
		string current = !Usable ? "" : Host ? $"{controller!.SelectedSaveId}:{controller.Networked}" : "guest";
		if (current != session)
		{
			session = current;
			State.Reset();
			overlay?.Stop();
			MapTeleport.Cancel();
			Guests.Reset();
			menu?.Close();
			menu?.Refresh();
		}
	}

	private static void OnPhysicsFrame()
	{
		try
		{
			Refresh();
			if (Host) Patches.KeepEnergy();
		}
		catch (Exception error)
		{
			Fail(Feature.Step, error);
		}
	}

	private static void OnProcessFrame()
	{
		long now = Stopwatch.GetTimestamp();
		float delta = lastFrame == 0 ? 0f : (float)Math.Min(0.1, Stopwatch.GetElapsedTime(lastFrame, now).TotalSeconds);
		lastFrame = now;
		try
		{
			Refresh();
			if (Game?.Ui == null) return;
			Try("slots", () => SlotEditor.Update(Game));
			Try("slot-tags", () => SlotTags.Update(Game));
			if (Usable && !Host) Try("quiet", () => Guests.Update(Game));
			if (menu == null || !menu.BelongsTo(Game))
			{
				// 言語を変えるとゲームの画面が作り直されるので、こちらも作り直す
				menu?.Free();
				overlay?.Free();
				menu = null;
				overlay = null;
				if (!Usable) return;
				menu = new CreativeMenu(Game);
				overlay = new Overlay(Game);
			}
			if (!Usable) menu.Close();
			State.MenuOpen = menu.Visible;
			Try(Feature.Camera, () => FreeCamera.Update(Game, delta, menu.TextFocused));
			Try(Feature.Teleport, () => MapTeleport.Update(Game));
			Try(Feature.Nodes, () => NodePicker.Update(Game));
			overlay!.Update();
		}
		catch (Exception error)
		{
			GD.PushError($"[creative-mode] {error}");
		}
	}

	/// <summary>ゲームがキーを処理する前に呼ばれる。true なら、ゲームには渡さない</summary>
	internal static bool HandleInput(TerraMachina.Game game, InputEvent input)
	{
		if (!Usable || menu == null || overlay == null || game.Ui == null) return false;
		if (input is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left } released) overlay.Release(released.Position);
		// 検索欄に打つ文字を、ゲームの操作 (M でマップなど) にしない
		bool escape = input is InputEventKey { Pressed: true, PhysicalKeycode: Key.Escape };
		if (menu.TextFocused && input is InputEventKey && !escape) return true;
		// ゲームの設定画面でキーを割り当てているとき・名前などを打っているときは、何もしない
		if ((!menu.TextFocused && game.GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit) || game.Ui.MenuOpen) return false;
		if (escape && (menu.Visible || overlay.Active))
		{
			if (menu.Visible) menu.Close();
			else overlay.Stop();
			game.GetViewport().SetInputAsHandled();
			return true;
		}
		if (Bindings.Pressed(game.Controls, input, Bindings.Menu))
		{
			if (menu.Visible) menu.Close();
			else menu.Open();
		}
		else if (Bindings.Pressed(game.Controls, input, Bindings.Demolish) && Host && State.Available(Feature.Demolition) && !game.Ui.BlocksGameplay) overlay.ToggleDemolition();
		else if (Bindings.Pressed(game.Controls, input, Bindings.Teleport) && game.Ui.MapOpen) Try(Feature.Teleport, () => MapTeleport.TeleportToMouse(game));
		else if (Bindings.Pressed(game.Controls, input, Bindings.Teleport) && !game.Ui.BlocksGameplay && !menu.Visible) Try(Feature.Teleport, () => MapTeleport.TeleportToCursor(game));
		else return false;
		game.GetViewport().SetInputAsHandled();
		return true;
	}

	/// <summary>ゲームが画面のクリックを処理する前に呼ばれる (画面の部品の上のクリックは来ない)。true なら、ゲームには渡さない</summary>
	internal static bool HandleClick(TerraMachina.Game game, InputEvent input)
	{
		if (!Usable || overlay is not { Active: true } || game.Ui.BlocksGameplay || input is not InputEventMouseButton { Pressed: true } button || button.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return false;
		overlay.Press(button);
		game.GetViewport().SetInputAsHandled();
		return true;
	}

	/// <summary>画面の点を、ワールドの座標 (px) に直す</summary>
	internal static Vector2 ToWorld(TerraMachina.Game game, Vector2 screen) => game.GetGlobalTransformWithCanvas().AffineInverse() * screen;
}
