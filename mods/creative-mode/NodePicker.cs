using System.Reflection;
using Godot;
using TerraMachina;
using TerraMachina.Core;

namespace CreativeMode;

/// <summary>この MOD で置いた大鉱脈・間欠泉を右クリックしたときに、ゲームの画面の横に出す成分の一覧</summary>
internal static class NodePicker
{
	private const string PanelName = "CreativeNodePicker";
	private static readonly FieldInfo NodeUi = Reflect.Field(typeof(GameUi), "resourceNode");
	private static readonly FieldInfo ResourceLabel = Reflect.Field(typeof(ResourceNodeUi), "resource");
	private static readonly FieldInfo ResourceIcon = Reflect.Field(typeof(ResourceNodeUi), "resourceIcon");
	private static readonly FieldInfo RateLabel = Reflect.Field(typeof(ResourceNodeUi), "rate");

	private static List<CreativeNodes.Choice> choices = [];
	private static string shownFor = "";

	private static ResourceNodeData? Current(ResourceNodeUi ui) =>
		Entry.Usable && ui.IsVisibleInTree() && ui.MachineId < 0 && Entry.World is { } world && world.ResourceNodes.FirstOrDefault(n => n.Id == ui.NodeId) is { } node && CreativeNodes.IsMine(world, node) && !CreativeNodes.HasCollector(world, node) ? node : null;

	public static void Update(TerraMachina.Game game)
	{
		if (NodeUi.GetValue(game.Ui) is not ResourceNodeUi ui) return;
		Panel? panel = ui.GetNodeOrNull<Panel>(PanelName);
		if (Current(ui) is not { } node)
		{
			if (panel != null) panel.Visible = false;
			shownFor = "";
			return;
		}
		panel ??= Create(game, ui);
		// ゲームの画面の左右の、空いているほうに出す
		Rect2 rect = ui.GetGlobalRect();
		float width = panel.Size.X + 8f;
		panel.Position = new Vector2(rect.Position.X >= width ? -width : ui.Size.X + 8f, 0f);
		string key = $"{Entry.World!.Id}:{node.Id}";
		if (key != shownFor)
		{
			shownFor = key;
			Fill(panel, node);
		}
		panel.Visible = true;
	}

	private static Panel Create(TerraMachina.Game game, ResourceNodeUi ui)
	{
		// ゲームの画面の子にして、クリックがワールドに抜けないようにする
		Panel panel = new() { Name = PanelName, Size = new Vector2(390f, 440f), MouseFilter = Control.MouseFilterEnum.Stop };
		panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color("10242f"), BorderColor = new Color("d4b580"), BorderWidthLeft = 2, BorderWidthTop = 2, BorderWidthRight = 2, BorderWidthBottom = 2 });
		Label title = new() { Name = "Title", Position = new Vector2(14f, 8f), Size = new Vector2(362f, 32f), AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled };
		title.AddThemeColorOverride("font_color", new Color("d4b580"));
		title.AddThemeFontSizeOverride("font_size", 18);
		panel.AddChild(title);
		ItemList list = new() { Name = "List", Position = new Vector2(14f, 44f), Size = new Vector2(362f, 320f), FixedIconSize = new Vector2I(28, 28), FocusMode = Control.FocusModeEnum.None, AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled };
		list.ItemSelected += index => Entry.Try(Feature.Nodes, () =>
		{
			if (Current(ui) is not { } node || index >= choices.Count) return;
			if (!CreativeNodes.Choose(Entry.Sim!.Data, Entry.World!, node, choices[(int)index])) Entry.Notice(Texts.ChooseFailed);
			ui.Refresh();
			game.Sounds.Play("click");
		});
		panel.AddChild(list);
		Label note = new() { Name = "Note", Position = new Vector2(14f, 368f), Size = new Vector2(362f, 66f), AutowrapMode = TextServer.AutowrapMode.WordSmart, AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled };
		note.AddThemeFontSizeOverride("font_size", 14);
		note.AddThemeColorOverride("font_color", new Color("9bb0b8"));
		panel.AddChild(note);
		ui.AddChild(panel);
		return panel;
	}

	private static void Fill(Panel panel, ResourceNodeData node)
	{
		SessionData data = Entry.Sim!.Data;
		WorldData world = Entry.World!;
		bool ore = node.Kind == ResourceNodeKind.Ore;
		choices = CreativeNodes.Choices(data, world, node.Kind);
		panel.GetNode<Label>("Title").Text = Texts.ChooseTitle(ore);
		panel.GetNode<Label>("Note").Text = ore ? choices.Count == 0 ? Texts.NoOres : Texts.OreNote : Texts.GeyserNote;
		ItemList list = panel.GetNode<ItemList>("List");
		list.Clear();
		bool empty = CreativeNodes.IsEmpty(world, node);
		foreach (CreativeNodes.Choice choice in choices)
		{
			int index = list.AddItem(Localization.Text(Catalog.Name(choice.Material, data.Profiles)), UiIcons.Resource(choice.Material));
			list.SetItemTooltip(index, ore ? ComponentDiscoveryRules.Describe(data, choice.Material) : "");
			if (!empty && choice.Material == node.OutputMaterial) list.Select(index);
		}
		// 選んである成分が見えるところまで送る
		if (list.IsAnythingSelected()) list.CallDeferred(ItemList.MethodName.EnsureCurrentIsVisible);
	}

	/// <summary>成分を選ぶまでは、仮に入れてある成分を見せない</summary>
	public static void ShowEmpty(ResourceNodeUi ui)
	{
		if (Current(ui) is not { } node || !CreativeNodes.IsEmpty(Entry.World!, node)) return;
		((Label)ResourceLabel.GetValue(ui)!).Text = Texts.EmptyResource;
		((Label)ResourceLabel.GetValue(ui)!).TooltipText = "";
		((TextureRect)ResourceIcon.GetValue(ui)!).Texture = null;
		((Label)RateLabel.GetValue(ui)!).Text = "—";
	}
}
