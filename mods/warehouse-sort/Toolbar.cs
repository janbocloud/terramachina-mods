using Godot;
using TerraMachina;
using TerraMachina.Core;
using GameMaterial = TerraMachina.Core.Material;
using Vector2 = Godot.Vector2;

namespace WarehouseSort;

/// <summary>検索欄の右の「並び順」「絞り込み」のボタンと、押したときに開く一覧</summary>
internal sealed class Toolbar
{
	private const float Left = 28f, Right = 1412f, Top = 149f, Height = 36f, Gap = 8f;
	private const float SortWidth = 230f, FilterWidth = 170f, PanelWidth = 900f;

	private readonly LineEdit search;
	private readonly float searchWidth;
	private readonly Button sort, filter;
	private readonly PanelContainer sortPanel, bioPanel, filterPanel;
	private readonly VBoxContainer sortRows, bioRows, filterRows;
	private readonly Label shown;
	private string category = "";
	private bool open;

	public WarehouseUi Screen { get; }

	public Toolbar(WarehouseUi screen, LineEdit search)
	{
		Screen = screen;
		this.search = search;
		searchWidth = search.Size.X;
		sort = Opener("WarehouseSortButton", SortWidth);
		filter = Opener("WarehouseFilterButton", FilterWidth);
		(sortPanel, sortRows) = Panel("WarehouseSortPanel", SortWidth);
		(bioPanel, bioRows) = Panel("WarehouseBioSortPanel", PanelWidth);
		bioPanel.Position = new Vector2(Right - PanelWidth, Top + Height + 4f);
		(filterPanel, filterRows) = Panel("WarehouseFilterPanel", PanelWidth);
		filterPanel.Position = new Vector2(Right - PanelWidth, Top + Height + 4f);
		shown = new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		sort.Pressed += () => Toggle(category == "bio" ? bioPanel : sortPanel);
		filter.Pressed += () => Toggle(filterPanel);
	}

	public bool BelongsTo(WarehouseUi screen) => Screen == screen && GodotObject.IsInstanceValid(sort);

	public void Remove()
	{
		if (!GodotObject.IsInstanceValid(sort)) return;
		sort.Hide();
		filter.Hide();
		ClosePanels();
		search.Size = new Vector2(searchWidth, search.Size.Y);
	}

	public void Update()
	{
		if (!Screen.IsVisibleInTree())
		{
			if (!open) return;
			open = false;
			ClosePanels();
			if (Arrange.Conditions == 0) return;
			Arrange.Clear();
			Entry.Rebuild(Screen);
			return;
		}
		open = true;
		string now = Entry.Category(Screen);
		// 分解の確認画面などが出ている間は、その上に重ねない
		if (now != category) ClosePanels();
		category = now;
		sort.Visible = category.Length > 0;
		filter.Visible = category == "raw";
		float right = Right;
		if (filter.Visible) right = Place(filter, right);
		if (sort.Visible) right = Place(sort, right);
		search.Size = new Vector2(Math.Min(searchWidth, right - Left), search.Size.Y);
		bool bio = category == "bio";
		if (sort.Visible) Set(sort, bio ? Texts.BioButton(BioSort.Rules.Count) : Texts.SortButton(Arrange.Effective(category)));
		if (filter.Visible)
		{
			Set(filter, Texts.FilterButton(Arrange.Conditions));
			filter.SetPressedNoSignal(filterPanel.Visible || Arrange.Conditions > 0);
		}
		// 選択肢の折り返しは、幅が決まったあとに直る。その前の高さのまま残らないように、中身に合わせ続ける
		Fit(filterPanel);
		Fit(bioPanel);
		sort.SetPressedNoSignal(sortPanel.Visible || bioPanel.Visible || (sort.Visible && (bio ? BioSort.Rules.Count > 0 : Arrange.Effective(category) != Order.Standard)));
	}

	private static void Fit(PanelContainer panel)
	{
		if (panel.Visible && panel.Size.Y > panel.GetCombinedMinimumSize().Y) panel.ResetSize();
	}

	private static void Set(Button button, string text)
	{
		if (button.Text != text) button.Text = text;
	}

	private static float Place(Button button, float right)
	{
		button.Position = new Vector2(right - button.Size.X, Top);
		return button.Position.X - Gap;
	}

	/// <summary>一覧の中身が変わったときに、選べる項目を合わせる</summary>
	public void ListChanged()
	{
		if (GodotObject.IsInstanceValid(filterPanel) && filterPanel.Visible) FillFilter();
		if (GodotObject.IsInstanceValid(bioPanel) && bioPanel.Visible) FillBio();
	}

	private void Toggle(PanelContainer panel)
	{
		bool show = !panel.Visible;
		ClosePanels();
		if (!show) return;
		if (panel == sortPanel)
		{
			sortPanel.Position = new Vector2(sort.Position.X, Top + Height + 4f);
			FillSort();
		}
		else if (panel == bioPanel) FillBio();
		else FillFilter();
		panel.Show();
		panel.ResetSize();
	}

	private void ClosePanels()
	{
		sortPanel.Hide();
		bioPanel.Hide();
		filterPanel.Hide();
	}

	private void FillSort()
	{
		Empty(sortRows);
		foreach (Order order in Arrange.Orders(category))
		{
			Button button = Chip(sortRows, Texts.Name(order), Arrange.Effective(category) == order);
			button.Alignment = HorizontalAlignment.Left;
			button.Pressed += () =>
			{
				Arrange.Order = order;
				Entry.SaveOrder();
				ClosePanels();
				Entry.Rebuild(Screen);
			};
		}
	}

	private void FillBio()
	{
		if (Screen.Game.Session.LocalPlayer is not { } player) return;
		WorldData world = Screen.Game.Session.Data.Worlds[player.World];
		List<BioRule> rules = BioSort.Rules;
		Empty(bioRows);
		HBoxContainer head = new();
		bioRows.AddChild(head);
		head.AddChild(new Label { Text = Texts.BioHint(rules.Count), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
		Command(head, Texts.Clear, rules.Count > 0, rules.Clear);
		for (int i = 0; i < rules.Count; i++)
		{
			int at = i;
			BioRule rule = rules[i];
			HBoxContainer row = new();
			row.AddThemeConstantOverride("separation", 6);
			bioRows.AddChild(row);
			Label name = new() { Text = $"{i + 1}.  {Texts.Name(rule)}", VerticalAlignment = VerticalAlignment.Center, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true };
			name.AddThemeFontSizeOverride("font_size", 16);
			row.AddChild(name);
			Command(row, Texts.Direction(rule), true, () => rules[at] = rule with { Descending = !rule.Descending }, 150f);
			Command(row, "▲", i > 0, () => (rules[at - 1], rules[at]) = (rules[at], rules[at - 1]), 40f);
			Command(row, "▼", i < rules.Count - 1, () => (rules[at + 1], rules[at]) = (rules[at], rules[at + 1]), 40f);
			Command(row, "×", true, () => rules.RemoveAt(at), 40f);
		}
		Choices(Texts.PressTitle, BioSort.Products(Entry.Source, world).Select(p => BioRule.Default(BioKey.Press, p)), rule => rule.Product.Name);
		Choices(Texts.OtherTitle, Enum.GetValues<BioKey>().Where(k => k != BioKey.Press).Select(k => BioRule.Default(k)), rule => Texts.Name(rule.Key));
	}

	/// <summary>押すと条件を末尾に足し、もう一度押すと外す</summary>
	private void Choices(string title, IEnumerable<BioRule> choices, Func<BioRule, string> name)
	{
		BioRule[] all = choices.ToArray();
		if (all.Length == 0) return;
		HFlowContainer chips = ChipRow(bioRows, title);
		foreach (BioRule choice in all)
		{
			bool used = BioSort.Rules.Any(choice.Same);
			Button chip = Chip(chips, name(choice), used);
			chip.Disabled = !used && BioSort.Rules.Count >= BioSort.MaxRules;
			chip.Pressed += () => ChangeBio(() =>
			{
				if (BioSort.Rules.RemoveAll(choice.Same) == 0) BioSort.Rules.Add(choice);
			});
		}
	}

	private void Command(Node parent, string text, bool enabled, Action change, float width = 0f)
	{
		Button button = Chip(parent, text, false);
		button.ToggleMode = false;
		button.Disabled = !enabled;
		button.CustomMinimumSize = new Vector2(width, 32f);
		button.Pressed += () => ChangeBio(change);
	}

	private void ChangeBio(Action change)
	{
		change();
		Entry.SaveOrder();
		Entry.Rebuild(Screen);
	}

	private void FillFilter()
	{
		SessionData data = Screen.Game.Session.Data;
		Raw[] raws = Arrange.Classify(Entry.Source, data).Values.ToArray();
		if (shown.GetParent() is { } parent) parent.RemoveChild(shown);
		Empty(filterRows);
		HBoxContainer head = new();
		filterRows.AddChild(head);
		shown.Text = Texts.Shown(Entry.ShownCount, Entry.Source.Length);
		head.AddChild(shown);
		Button clear = Chip(head, Texts.Clear, false);
		clear.ToggleMode = false;
		clear.Disabled = Arrange.Conditions == 0;
		clear.Pressed += () =>
		{
			Arrange.Clear();
			Entry.Rebuild(Screen);
		};
		Group(Texts.KindTitle, raws.Select(r => r.Kind), Arrange.Kinds, k => (int)k, Texts.Name);
		Group(Texts.MetalTitle, raws.Select(r => r.Metal).Where(m => m > 0), Arrange.Metals, Arrange.MetalKey, m => Localization.Text(OriginalCatalog.DisplayName(OriginalCatalog.Component(m).Name)));
		WorldData[] worlds = raws.Where(r => r.Origin != null).Select(r => r.Origin!.Value.World).Distinct().ToArray();
		Group(Texts.WorldTitle, worlds.Select(w => w.Id), Arrange.Worlds, w => w, w => Localization.WorldName(data.Worlds[w]));
		Group(Texts.LayerTitle, raws.Where(r => r.Origin is { Layer: >= 0 }).Select(r => r.Origin!.Value.Layer), Arrange.Layers, l => l, Texts.Layer);
	}

	/// <summary>倉庫にある原料が持つ値だけを出す。選んだあとに無くなった値も、外せるように残す</summary>
	private void Group<T, TKey>(string title, IEnumerable<T> values, HashSet<T> selected, Func<T, TKey> order, Func<T, string> name)
	{
		T[] choices = values.Concat(selected).Distinct().OrderBy(order).ToArray();
		if (choices.Length == 0) return;
		HFlowContainer chips = ChipRow(filterRows, title);
		foreach (T value in choices)
		{
			Chip(chips, name(value), selected.Contains(value)).Pressed += () =>
			{
				if (!selected.Remove(value)) selected.Add(value);
				Entry.Rebuild(Screen);
			};
		}
	}

	private static HFlowContainer ChipRow(Node parent, string title)
	{
		HBoxContainer row = new();
		row.AddThemeConstantOverride("separation", 10);
		parent.AddChild(row);
		Label label = new() { Text = title, CustomMinimumSize = new Vector2(130f, 32f), VerticalAlignment = VerticalAlignment.Center, SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
		label.AddThemeColorOverride("font_color", new Color("d4b580"));
		label.AddThemeFontSizeOverride("font_size", 16);
		row.AddChild(label);
		HFlowContainer chips = new() { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		chips.AddThemeConstantOverride("h_separation", 6);
		chips.AddThemeConstantOverride("v_separation", 6);
		row.AddChild(chips);
		return chips;
	}

	private static void Empty(Node parent)
	{
		foreach (Node child in parent.GetChildren())
		{
			parent.RemoveChild(child);
			child.QueueFree();
		}
	}

	private Button Opener(string name, float width)
	{
		Button button = Styled(name, true);
		button.Size = new Vector2(width, Height);
		button.ClipText = true;
		button.Visible = false;
		Screen.AddChild(button);
		return button;
	}

	private static Button Chip(Node parent, string text, bool pressed)
	{
		Button button = Styled(text, true);
		button.Text = text;
		button.ButtonPressed = pressed;
		button.CustomMinimumSize = new Vector2(0f, 32f);
		parent.AddChild(button);
		return button;
	}

	private static Button Styled(string name, bool toggle)
	{
		Button button = new() { ToggleMode = toggle, FocusMode = Control.FocusModeEnum.None, AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled };
		if (name.StartsWith("Warehouse", StringComparison.Ordinal)) button.Name = name;
		button.AddThemeFontSizeOverride("font_size", 16);
		button.AddThemeStyleboxOverride("normal", Box("1b3a48", "63818a"));
		button.AddThemeStyleboxOverride("hover", Box("315565", "81deca"));
		button.AddThemeStyleboxOverride("pressed", Box("2f6f6a", "81deca"));
		button.AddThemeStyleboxOverride("hover_pressed", Box("3a827b", "81deca"));
		button.AddThemeStyleboxOverride("disabled", Box("16303c", "3d545c"));
		return button;
	}

	private static StyleBoxFlat Box(string background, string border) => new()
	{
		BgColor = new Color(background), BorderColor = new Color(border),
		BorderWidthLeft = 1, BorderWidthTop = 1, BorderWidthRight = 1, BorderWidthBottom = 1,
		ContentMarginLeft = 10f, ContentMarginRight = 10f, ContentMarginTop = 3f, ContentMarginBottom = 3f,
	};

	private (PanelContainer, VBoxContainer) Panel(string name, float width)
	{
		// 素材のタイルより手前、分解の確認画面 (150) より奥
		PanelContainer panel = new() { Name = name, CustomMinimumSize = new Vector2(width, 0f), MouseFilter = Control.MouseFilterEnum.Stop, ZIndex = 100, Visible = false, AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled };
		StyleBoxFlat box = Box("10232e", "71918c");
		box.BorderWidthLeft = box.BorderWidthTop = box.BorderWidthRight = box.BorderWidthBottom = 2;
		box.ContentMarginTop = box.ContentMarginBottom = 10f;
		panel.AddThemeStyleboxOverride("panel", box);
		VBoxContainer rows = new();
		rows.AddThemeConstantOverride("separation", 8);
		panel.AddChild(rows);
		Screen.AddChild(panel);
		return (panel, rows);
	}
}
