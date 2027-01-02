using Godot;
using TerraMachina;
using TerraMachina.Core;

namespace Teleport;

/// <summary>MOD の本体。キーを受け取り、毎フレーム、設定画面とマップに項目が付いているかを見る</summary>
public static class Entry
{
	internal const string Id = "cursor.teleport";

	private static SceneTree tree = null!;
	private static TerraMachina.Game? current;
	private static bool stopped;

	internal static TerraMachina.Game? Game => tree.CurrentScene as TerraMachina.Game;

	public static void Start(ModContext context)
	{
		tree = (SceneTree)Engine.GetMainLoop();
		tree.ProcessFrame += LeaveSave;
		try
		{
			Costs.Load();
			Bindings.Apply();
			context.OnCommand(Warp.Command, Warp.Receive);
		}
		catch (Exception error)
		{
			Log(error);
			return;
		}
		tree.ProcessFrame += () => Try(Update);
		tree.Root.WindowInput += input => Try(() => OnInput(input));
	}

	/// <summary>失敗したら、この MOD だけを止めて、ログに残す。ゲームは止めない</summary>
	internal static void Try(Action action)
	{
		if (stopped) return;
		try
		{
			action();
		}
		catch (Exception error)
		{
			stopped = true;
			Log(error);
		}
	}

	internal static void Log(Exception error) => GD.PushError($"[teleport] {error}");

	internal static bool Usable(TerraMachina.Game game) => !stopped && game.Session is { Running: true, LocalPlayer: not null } session && !Creative.Active(session);

	/// <summary>ゲームにデータを足さない MOD なので、セーブの「必要な MOD」から外す。MOD を抜いても、セーブを開けるようにする</summary>
	private static void LeaveSave()
	{
		if (Game is { Session: { Running: true, Client: false, Data.RequiredMods: { } mods } }) mods.Remove(Id);
	}

	private static void Update()
	{
		if (Game is not { Ui: not null } game) return;
		if (game != current)
		{
			current = game;
			// 言語を変えるとゲームの画面が作り直される。操作の設定が読み込まれる前に、この MOD の分を外しておく
			game.TreeExiting += Bindings.Remove;
		}
		if (!game.Session.Running) Creative.Forget();
		SettingsRows.Update(game);
		Screens.Update(game);
	}

	private static void OnInput(InputEvent input)
	{
		if (input is not (InputEventKey or InputEventMouseButton) || !input.IsPressed() || input.IsEcho()) return;
		if (Game is not { Ui: { } ui, CinematicMode: false } game || ui.MenuOpen || game.GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit) return;
		if (game.Controls.ActionsFor(input).Contains(Bindings.Teleport)) Screens.FromCursor(game);
	}
}
