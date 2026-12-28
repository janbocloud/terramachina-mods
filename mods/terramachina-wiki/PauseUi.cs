using System.Reflection;
using Godot;
using TerraMachina;
using TerraMachina.Core;

namespace TerraMachinaWiki;

/// <summary>一時停止画面の「植物の圧搾量を書き出す」</summary>
internal static class PauseUi
{
	private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
	private static readonly FieldInfo? Buttons = typeof(GameUi).GetField("modalButtons", Members);
	private static readonly FieldInfo? Description = typeof(GameUi).GetField("inventoryText", Members);
	private static readonly MethodInfo? AddButton = typeof(GameUi).GetMethod("ModalButton", Members, [typeof(string), typeof(Action), typeof(string)]);

	public static void Check()
	{
		if (Buttons?.FieldType != typeof(VBoxContainer) || Description?.FieldType != typeof(Label) || AddButton == null) throw new MissingMemberException("GameUi", "modalButtons / inventoryText / ModalButton");
	}

	public static void Decorate(GameUi ui)
	{
		TerraMachina.Game game = ui.Game;
		if (!game.Session.Running) return;
		VBoxContainer buttons = (VBoxContainer)Buttons!.GetValue(ui)!;
		Label description = (Label)Description!.GetValue(ui)!;
		string text = description.Text;
		Button? export = null;
		AddButton!.Invoke(ui, [Texts.Export(Targets(game).Length), (Action)(() => WikiMod.Try("export", () => Export(game, Tell))), "WikiExportButton"]);
		export = buttons.GetNode<Button>("WikiExportButton");
		export.AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled;
		export.TooltipText = Texts.ExportTip;
		// 「保存してタイトルへ」を最後のままにする
		if (buttons.GetNodeOrNull("MenuButton") is { } menu) buttons.MoveChild(export, menu.GetIndex());
		// コントローラーで上下に動く順番 (GameUi.ShowPauseMenu と同じ付け方)
		int order = 0;
		foreach (Control row in buttons.GetChildren().OfType<Control>())
		{
			Control? target = row is HBoxContainer ? row.GetChildren().OfType<Control>().FirstOrDefault(c => c is Slider or OptionButton) : row;
			if (target is BaseButton or Slider) target.SetMeta("controller_pause_order", order++);
		}

		// ゲームの通知は一時停止画面に隠れるので、画面の説明の下に出す
		void Tell(string message)
		{
			if (GodotObject.IsInstanceValid(description) && GodotObject.IsInstanceValid(export) && export.IsInsideTree()) description.Text = text + "\n\n" + message;
		}
	}

	private static PlantTarget[] Targets(TerraMachina.Game game)
	{
		string save = game.Session.Data.WorldId;
		return PlantTargets.All(save).Where(t => StarUi.Current(game, PlantGenetics.Variety(t.Plant)) != null).ToArray();
	}

	private static void Export(TerraMachina.Game game, Action<string> tell)
	{
		PlantTarget[] targets = Targets(game);
		if (targets.Length == 0)
		{
			tell(Texts.Nothing);
			return;
		}
		if (!DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
		{
			tell(Texts.NoDialog);
			return;
		}
		(string json, int count) = PlantExport.Create(game.Session.Data, targets);
		Callable callback = Callable.From((bool ok, string[] paths, int _) =>
		{
			if (!ok || paths.Length == 0) return;
			try
			{
				string path = paths[0].EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? paths[0] : paths[0] + ".json";
				File.WriteAllText(path, json);
				RememberFolder(path);
				tell(Texts.Saved(count) + (count < targets.Length ? Texts.Skipped(targets.Length - count) : ""));
			}
			catch (Exception error) when (error is IOException or UnauthorizedAccessException)
			{
				tell(Texts.FileFailed);
			}
		});
		DisplayServer.FileDialogShow(Texts.SaveTitle, LastFolder(), PlantExport.DefaultFile, false, DisplayServer.FileDialogMode.SaveFile, [$"*.json;{Texts.Filter}"], callback);
	}

	// 最後に使ったフォルダ。MOD のフォルダに置くと、マルチプレイの一致の判定が変わるので、ゲームのユーザーフォルダに置く
	private const string SettingsPath = "user://terramachina-wiki.cfg";

	private static string LastFolder()
	{
		using ConfigFile settings = new();
		string folder = settings.Load(SettingsPath) == Error.Ok ? settings.GetValue("files", "folder", "").AsString() : "";
		return Directory.Exists(folder) ? folder : OS.GetSystemDir(OS.SystemDir.Documents);
	}

	private static void RememberFolder(string path)
	{
		using ConfigFile settings = new();
		settings.SetValue("files", "folder", Path.GetDirectoryName(path) ?? "");
		// 覚えられなくても、次にドキュメントから開くだけなので知らせない
		settings.Save(SettingsPath);
	}
}
