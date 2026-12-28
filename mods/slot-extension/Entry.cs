using Godot;
using TerraMachina;
using TerraMachina.Core;

namespace SlotExtension;

/// <summary>MOD の本体。キーを受け取ってページを切り替え、毎フレーム、ホットバーの表示をいまのページに合わせる</summary>
public static class Entry
{
	internal const string Id = "slot.extension";

	private static SceneTree tree = null!;
	private static TerraMachina.Game? current;
	private static HotbarView? view;
	private static bool stopped;

	public static void Start(ModContext context)
	{
		tree = (SceneTree)Engine.GetMainLoop();
		try
		{
			Patches.Apply();
		}
		catch (Exception error)
		{
			GD.PushError($"[slot-extension] この版のゲームでは使えません: {error}");
			return;
		}
		tree.ProcessFrame += Update;
		tree.Root.WindowInput += OnInput;
	}

	private static void Update()
	{
		if (stopped) return;
		try
		{
			if (tree.CurrentScene is not TerraMachina.Game { Ui: { } ui } game) return;
			if (game != current)
			{
				current = game;
				// 言語を変えるとゲームの画面が作り直される。操作の設定が読み込まれる前に、この MOD の分を外しておく
				game.TreeExiting += Bindings.Remove;
			}
			if (view == null || !view.BelongsTo(ui)) view = new HotbarView(ui);
			view.Show(Pages.Of(game.Session.LocalPlayer?.Bag), game.Settings.HotbarPosition == HotbarPlacement.LeftVertical);
		}
		catch (Exception error)
		{
			stopped = true;
			GD.PushError($"[slot-extension] {error}");
		}
	}

	private static void OnInput(InputEvent input)
	{
		if (stopped || input is not (InputEventKey or InputEventMouseButton) || !input.IsPressed() || input.IsEcho()) return;
		try
		{
			if (tree.CurrentScene is not TerraMachina.Game { Ui: { } ui, CinematicMode: false } game || ui.BlocksGameplay || game.Session.LocalPlayer?.Bag is not { } bag) return;
			if (game.GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit) return;
			string[] actions = game.Controls.ActionsFor(input);
			int step = actions.Contains(Bindings.Next) ? 1 : actions.Contains(Bindings.Previous) ? -1 : 0;
			if (step != 0) Patches.SelectPage(game, bag, Pages.Move(Pages.Of(bag), step));
		}
		catch (Exception error)
		{
			GD.PushError($"[slot-extension] input: {error}");
		}
	}
}
