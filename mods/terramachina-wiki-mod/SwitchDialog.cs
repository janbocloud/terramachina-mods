using Godot;
using TerraMachina;
using TerraMachina.Core;
using Material = TerraMachina.Core.Material;

namespace TerraMachinaWiki;

/// <summary>書き出し対象を切り替える前に、今の対象と新しい対象を並べて差を見せる</summary>
internal static class SwitchDialog
{
	private const string NodeName = "TerraMachinaWikiSwitch";
	private const int TitleHeight = 40;
	private static readonly Color Muted = new("9bb0b8");
	private static readonly Color Text = new("f0ebd6");
	private static readonly Color Heading = new("d4b580");
	private static readonly Color Up = new("81deca");
	private static readonly Color Down = new("ff9b8a");

	public static void Show(TerraMachina.Game game, string variety, PlantTarget now, PlantTarget next, Action accepted)
	{
		if (game.Ui.HasNode(NodeName)) return;
		ConfirmationDialog dialog = new() { Name = NodeName, Exclusive = true, Unresizable = true, Title = Texts.SwitchTitle, AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled };
		// フォントとボタンはゲームのテーマ、枠はゲームの確認の画面 (GameUi の Panel) と同じ色にする
		dialog.Theme = game.Ui.GetChildren().OfType<Control>().FirstOrDefault(c => c.Theme != null)?.Theme;
		StyleBoxFlat panel = new() { BgColor = new Color("10232e") };
		panel.SetContentMarginAll(12);
		panel.SetExpandMarginAll(4); // 表示倍率の端数で、端に細い線が出ないように
		dialog.AddThemeStyleboxOverride("panel", panel);
		StyleBoxFlat border = new() { BgColor = new Color("10232e"), BorderColor = Heading };
		border.SetBorderWidthAll(1);
		border.SetExpandMarginAll(8);
		border.ExpandMarginTop = TitleHeight + 4;
		foreach (string state in new[] { "embedded_border", "embedded_unfocused_border" }) dialog.AddThemeStyleboxOverride(state, border);
		dialog.AddThemeConstantOverride("title_height", TitleHeight);
		dialog.AddThemeColorOverride("title_color", Heading);
		dialog.GetOkButton().Text = Texts.Ok;
		dialog.GetCancelButton().Text = Texts.Cancel;
		dialog.AddChild(Content(game.Session.Data, variety, now, next));
		dialog.Confirmed += () =>
		{
			Close(dialog);
			WikiMod.Try("switch", accepted);
		};
		dialog.Canceled += () => Close(dialog);
		game.Ui.AddChild(dialog);
		dialog.PopupCentered();
	}

	private static void Close(ConfirmationDialog dialog)
	{
		dialog.Hide();
		// すぐ次を開けるように、名前を空けてから消す
		dialog.Name = NodeName + "Closed";
		dialog.QueueFree();
	}

	private static Control Content(SessionData data, string variety, PlantTarget now, PlantTarget next)
	{
		VBoxContainer box = new();
		box.AddThemeConstantOverride("separation", 12);
		Cell(box, Texts.SwitchText(variety), Text);
		GridContainer grid = new() { Columns = 4 };
		grid.AddThemeConstantOverride("h_separation", 24);
		grid.AddThemeConstantOverride("v_separation", 6);
		box.AddChild(grid);

		Row(grid, "", Texts.Before, Texts.After, Texts.Change, Muted, Muted);
		string from = Dimension(data, now), to = Dimension(data, next);
		Row(grid, Texts.Dimension, from, to, "", Text, Text);
		Row(grid, Texts.Plant, Localization.Text(now.Name), Localization.Text(next.Name), "", Text, Text);

		PlantGenes a = now.Genes(data), b = next.Genes(data);
		Row(grid, Texts.PressHeading, "", "", "", Text, Heading);
		int kind = PlantGenetics.Variety(now.Plant);
		foreach (((string name, long before), (_, long after)) in Products(data, kind, a).Zip(Products(data, kind, b)))
			Row(grid, name, Amount(before), Amount(after), Signed(after - before, Amount), Text, Muted, after.CompareTo(before));
		Row(grid, Texts.GeneHeading, "", "", "", Text, Heading);
		// 圧搾の量を決める 2 つ (バイオマス・副産物量) を先に出す
		foreach (int gene in new[] { 2, 3, 0, 1, 4 })
			Row(grid, Localization.Text(PlantGenetics.GeneNames[gene]), $"{a[gene]}", $"{b[gene]}", Signed(b[gene] - a[gene], v => $"{v}"), Text, Muted, b[gene].CompareTo(a[gene]));
		return box;
	}

	/// <summary>今の名前。消えたディメンション (番号が別のものに使い回された場合も) は、選んだときの名前</summary>
	private static string Dimension(SessionData data, PlantTarget target)
	{
		WorldData? world = target.World >= 0 && target.World < data.Worlds.Length ? data.Worlds[target.World] : null;
		return world is { Deleted: false } && world.Seed == target.Seed ? Localization.WorldName(world) : target.Dimension;
	}

	/// <summary>圧搾の産物 (1/1000 個)。種類と並びは品種だけで決まる</summary>
	private static List<(string Name, long Amount)> Products(SessionData data, int variety, PlantGenes genes)
	{
		List<(string, long)> products = PlantGenetics.Extracts(variety, genes).Select(p => (Localization.Text(Catalog.Name(p.Key, data.Profiles)), p.Value)).ToList();
		if (PlantGenetics.ExtractedFluid(variety, genes) is { } fluid) products.Add((Localization.Text(IndustrialFluids.FluidName(fluid.Id)), fluid.Amount));
		return products;
	}

	private static string Amount(long thousandths) => $"×{thousandths / 1000m:0.00}";

	private static string Signed(long value, Func<long, string> format) => value == 0 ? "±0" : (value > 0 ? "+" : "−") + format(Math.Abs(value)).TrimStart('×');

	private static void Row(GridContainer grid, string label, string before, string after, string change, Color values, Color labels, int sign = 0)
	{
		Cell(grid, label, labels);
		Cell(grid, before, values);
		Cell(grid, after, values);
		Cell(grid, change, sign > 0 ? Up : sign < 0 ? Down : Muted);
	}

	private static void Cell(Container parent, string text, Color color)
	{
		Label label = new() { Text = text, AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled, MouseFilter = Control.MouseFilterEnum.Ignore };
		label.AddThemeFontSizeOverride("font_size", 18);
		label.AddThemeColorOverride("font_color", color);
		parent.AddChild(label);
	}
}
