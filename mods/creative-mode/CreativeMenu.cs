using Godot;
using TerraMachina;
using TerraMachina.Core;
using Vector2 = Godot.Vector2;

namespace CreativeMode;

/// <summary>クリエイティブメニュー。左に機能、右にアイテムの取り出し</summary>
internal sealed class CreativeMenu
{
	private static readonly Color Gold = new("d4b580");
	private static readonly Color Muted = new("9bb0b8");
	private static readonly int[] Counts = { 1, 10, 100, 999 };
	private const float LeftWidth = 350f;
	private const float RightWidth = 400f;

	private readonly TerraMachina.Game game;
	private readonly CanvasLayer layer = new() { Name = "CreativeMenuLayer", Layer = 95, Visible = false };
	private readonly PanelContainer panel;
	private readonly VBoxContainer right;
	private readonly Label title;
	private readonly List<(CheckButton Button, bool HostOnly, string[] Features, Func<string> Text, Func<bool> Get)> toggles = new();
	private readonly Label moveValue;
	private readonly Button slower, faster;
	private readonly Button unlock, reveal, ore, geyser;
	private readonly Label status;
	private readonly LineEdit search;
	private readonly ItemList list;
	private readonly Button give;
	private readonly Label result;

	private int count = Counts[0];
	private List<ItemEntry>? entries;
	private readonly List<ItemEntry> shown = new();

	public bool Visible => layer.Visible;
	public bool TextFocused => Visible && search.HasFocus();

	public CreativeMenu(TerraMachina.Game game)
	{
		this.game = game;
		panel = new() { Name = "CreativeMenu", Position = new Vector2(16f, 72f), MouseFilter = Control.MouseFilterEnum.Stop, AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled };
		panel.Theme = Reflect.Field(typeof(GameUi), "root").GetValue(game.Ui) is Control { Theme: { } theme } ? theme : new Theme { DefaultFont = Localization.Font, DefaultFontSize = 18 };
		panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
		{
			BgColor = new Color("10232ef5"), BorderColor = new Color("71918c"),
			BorderWidthLeft = 2, BorderWidthTop = 2, BorderWidthRight = 2, BorderWidthBottom = 2,
			ContentMarginLeft = 16, ContentMarginRight = 16, ContentMarginTop = 10, ContentMarginBottom = 12,
		});
		layer.AddChild(panel);
		VBoxContainer body = Column(panel, 0f, 8);
		title = new Label();
		title.AddThemeColorOverride("font_color", Gold);
		body.AddChild(title);
		HBoxContainer columns = new();
		columns.AddThemeConstantOverride("separation", 26);
		body.AddChild(columns);

		// ---- 左：機能 ----
		VBoxContainer left = Column(columns, LeftWidth, 2);
		HostToggle(left, () => Texts.Invincible, Texts.InvincibleTip, () => State.Invincible, v => State.Invincible = v, Feature.Invincible);
		Toggle(left, () => Texts.InfiniteHover, "", () => State.InfiniteHover, v => State.InfiniteHover = v, Feature.Step);
		Toggle(left, () => Texts.FreeFlight, Texts.FlightTip, () => State.FreeFlight, v => State.FreeFlight = v, Feature.Step);
		Toggle(left, () => Texts.FreeCamera, Texts.CameraTip, () => State.FreeCamera, v => State.FreeCamera = v, Feature.Step, Feature.Camera);
		HostToggle(left, () => Texts.InfinitePower, Texts.PowerTip, () => State.InfinitePower, v => State.InfinitePower = v, Feature.Power);
		HostToggle(left, () => Texts.InfinitePlacement, Texts.PlacementTip, () => State.InfinitePlacement, v => State.InfinitePlacement = v, Feature.Placement);
		HostToggle(left, () => Texts.ResearchControl, Texts.ResearchTip, () => State.ResearchControl, v => State.ResearchControl = v, Feature.Research);
		HostToggle(left, () => Texts.Demolish(Bindings.Label(game.Controls, Bindings.Demolish)), Texts.DemolishTip, () => Entry.Overlay?.Demolishing == true, _ =>
		{
			Entry.Overlay?.ToggleDemolition();
			if (Entry.Overlay?.Demolishing == true) Close();
		}, Feature.Demolition);

		HBoxContainer speed = new();
		speed.AddThemeConstantOverride("separation", 6);
		speed.AddChild(new Label { Text = Texts.MoveSpeed, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
		slower = Small("−", () => Speed(-1));
		moveValue = new Label { HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(72f, 0f) };
		faster = Small("＋", () => Speed(1));
		speed.AddChild(slower);
		speed.AddChild(moveValue);
		speed.AddChild(faster);
		left.AddChild(speed);
		left.AddChild(new HSeparator());

		reveal = Action(left, Texts.RevealMap, Feature.Map, RevealMap);
		unlock = Action(left, Texts.UnlockAll, Feature.Research, UnlockResearch);
		unlock.TooltipText = Texts.UnlockAllTip;
		ore = Action(left, Texts.PlaceOre, Feature.Nodes, () => PlaceNode(ResourceNodeKind.Ore));
		geyser = Action(left, Texts.PlaceGeyser, Feature.Nodes, () => PlaceNode(ResourceNodeKind.Geyser));
		status = Note(left, LeftWidth);

		// ---- 右：アイテムの取り出し ----
		right = Column(columns, RightWidth, 6);
		right.AddChild(new Label { Text = Texts.Items });
		search = new LineEdit { PlaceholderText = Texts.Search, ClearButtonEnabled = true };
		search.TextChanged += _ => Filter();
		search.TextSubmitted += _ => search.ReleaseFocus();
		right.AddChild(search);
		list = new ItemList { CustomMinimumSize = new Vector2(RightWidth, 300f), SizeFlagsVertical = Control.SizeFlags.ExpandFill, FixedIconSize = new Vector2I(24, 24), FocusMode = Control.FocusModeEnum.None };
		list.ItemActivated += index => Give((int)index);
		right.AddChild(list);
		HBoxContainer amounts = new();
		amounts.AddThemeConstantOverride("separation", 6);
		amounts.AddChild(new Label { Text = Texts.Count });
		ButtonGroup group = new();
		foreach (int value in Counts)
		{
			Button button = new() { Text = value.ToString(), ToggleMode = true, ButtonGroup = group, ButtonPressed = value == count, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(56f, 0f) };
			button.Pressed += () => count = value;
			amounts.AddChild(button);
		}
		right.AddChild(amounts);
		give = Action(right, Texts.Give, Feature.Items, () =>
		{
			int[] selected = list.GetSelectedItems();
			if (selected.Length == 0) result!.Text = Texts.PickFirst;
			else Give(selected[0]);
		});
		result = Note(right, RightWidth);

		game.GetTree().Root.CallDeferred(Node.MethodName.AddChild, layer);
		Refresh();
	}

	private static VBoxContainer Column(Control parent, float width, int separation)
	{
		VBoxContainer column = new() { CustomMinimumSize = new Vector2(width, 0f) };
		column.AddThemeConstantOverride("separation", separation);
		parent.AddChild(column);
		return column;
	}

	private static Label Note(Control parent, float width)
	{
		// 文が出たり消えたりしても、ほかの部品が動かないように、3 行分の高さを取っておく
		Label label = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(width, 68f) };
		label.AddThemeColorOverride("font_color", Muted);
		label.AddThemeFontSizeOverride("font_size", 15);
		parent.AddChild(label);
		return label;
	}

	private void Toggle(Control parent, Func<string> text, string tip, Func<bool> get, Action<bool> set, params string[] features) => AddToggle(parent, false, text, tip, get, set, features);

	/// <summary>ワールドやほかの人に影響するので、マルチプレイの参加者には出さない機能</summary>
	private void HostToggle(Control parent, Func<string> text, string tip, Func<bool> get, Action<bool> set, params string[] features) => AddToggle(parent, true, text, tip, get, set, features);

	private void AddToggle(Control parent, bool hostOnly, Func<string> text, string tip, Func<bool> get, Action<bool> set, string[] features)
	{
		CheckButton button = new() { FocusMode = Control.FocusModeEnum.None, TooltipText = tip };
		button.Toggled += on =>
		{
			set(on);
			Refresh();
		};
		parent.AddChild(button);
		toggles.Add((button, hostOnly, features, text, get));
	}

	private static Button Small(string text, Action pressed)
	{
		Button button = new() { Text = text, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(40f, 0f) };
		button.Pressed += pressed;
		return button;
	}

	private static Button Action(Control parent, string text, string feature, Action pressed)
	{
		Button button = new() { Text = text, FocusMode = Control.FocusModeEnum.None };
		button.Pressed += () => Entry.Try(feature, pressed);
		parent.AddChild(button);
		return button;
	}

	public bool BelongsTo(TerraMachina.Game current) => game == current && GodotObject.IsInstanceValid(layer);

	public void Free()
	{
		if (GodotObject.IsInstanceValid(layer)) layer.QueueFree();
	}

	public void Open()
	{
		if (!Entry.Usable) return;
		layer.Visible = true;
		status.Text = Entry.Host ? "" : Texts.GuestNote;
		result.Text = "";
		Refresh();
		if (!Entry.Host || entries != null) return;
		entries = ItemCatalog.Build(game);
		Filter();
	}

	public void Close()
	{
		if (!Visible) return;
		search.ReleaseFocus();
		layer.Visible = false;
	}

	/// <summary>表示を、いまの状態に合わせる</summary>
	public void Refresh()
	{
		if (!GodotObject.IsInstanceValid(layer)) return;
		title.Text = Texts.MenuHeading(Bindings.Label(game.Controls, Bindings.Menu));
		foreach ((CheckButton button, bool hostOnly, string[] features, Func<string> text, Func<bool> get) in toggles)
		{
			bool available = features.All(State.Available);
			button.Visible = Entry.Host || !hostOnly;
			button.SetPressedNoSignal(available && get());
			button.Disabled = !available;
			button.Text = text() + (available ? "" : Texts.Unavailable);
		}
		bool move = State.Available(Feature.Move) && State.Available(Feature.Step);
		moveValue.Text = "×" + State.MoveMultiplier.ToString("0.##");
		slower.Disabled = !move || State.MoveIndex == 0;
		faster.Disabled = !move || State.MoveIndex == State.MoveSteps.Length - 1;
		reveal.Disabled = !State.Available(Feature.Map) || (!Entry.Host && !State.Available(Feature.Guests));
		if (right.Visible != Entry.Host)
		{
			right.Visible = unlock.Visible = ore.Visible = geyser.Visible = Entry.Host;
			// 出す部品が変わったので、大きさを中身に合わせ直す
			panel.CallDeferred(Control.MethodName.ResetSize);
		}
		give.Disabled = !State.Available(Feature.Items);
		ore.Disabled = geyser.Disabled = !State.Available(Feature.Nodes);
		SessionData? data = Entry.Sim?.Data;
		bool temporary = data != null && Research.Temporary(data);
		bool everything = data != null && !temporary && Research.Everything(data);
		unlock.Text = temporary ? Texts.KeepAll : everything ? Texts.AllUnlocked : Texts.UnlockAll;
		unlock.Disabled = data == null || everything || !State.Available(Feature.Research);
	}

	private void Speed(int change)
	{
		State.MoveIndex = Math.Clamp(State.MoveIndex + change, 0, State.MoveSteps.Length - 1);
		Refresh();
	}

	/// <summary>探索済みの印 (1 マス 1 ビット) を全部立てる。地図は MapExplorationRevision が変わると描き直す</summary>
	private void RevealMap()
	{
		if (Entry.World is not { } world) return;
		if (!Entry.Host)
		{
			Guests.RequestMap(game);
			status.Text = Texts.MapRequested;
			return;
		}
		int cells = checked(world.TerrainWidth * world.TerrainHeight);
		byte[] explored = new byte[(cells + 7) / 8];
		Array.Fill(explored, (byte)0xFF);
		// 最後の 1 バイトは、地形の外のビットを立てない (ゲームと同じ)
		if (cells % 8 != 0) explored[^1] = (byte)((1 << (cells % 8)) - 1);
		// ふだんの探索と同じように、マルチプレイの参加者にも届くようにする
		if (game.Session.Networked)
		{
			for (int i = 0; i < explored.Length; i++)
			{
				if (i >= world.MapExplored.Length || world.MapExplored[i] != explored[i]) world.ChangedMapBytes[i] = explored[i];
			}
		}
		world.MapExplored = explored;
		world.MapExplorationRevision++;
		status.Text = Texts.MapRevealed;
	}

	private void UnlockResearch()
	{
		if (Entry.Sim?.Data is not { } data) return;
		if (Research.Temporary(data))
		{
			Research.Keep(data);
			status.Text = Texts.Kept;
		}
		else
		{
			Research.UnlockAll(game, data);
			status.Text = Texts.Unlocked;
		}
		Refresh();
	}

	private void PlaceNode(ResourceNodeKind kind)
	{
		Close();
		Entry.Overlay?.PlaceNode(kind);
	}

	private void Filter()
	{
		if (entries == null) return;
		string[] words = search.Text.ToLowerInvariant().Split([' ', '　'], StringSplitOptions.RemoveEmptyEntries);
		list.Clear();
		shown.Clear();
		foreach (ItemEntry entry in entries.Where(e => words.All(w => e.Search.Contains(w, StringComparison.Ordinal))))
		{
			shown.Add(entry);
			list.SetItemTooltipEnabled(list.AddItem(entry.IsMaterial ? entry.Name + Texts.Warehouse : entry.Name, entry.Icon), false);
		}
	}

	private void Give(int index)
	{
		if (index < 0 || index >= shown.Count || Entry.Player is not { } p || Entry.World is not { } world) return;
		ItemEntry entry = shown[index];
		try
		{
			if (entry.IsMaterial)
			{
				p.Receive(world, entry.Material, count);
				result.Text = Texts.GaveMaterial(entry.Name, count);
				return;
			}
			int added = p.Bag.Add(entry.Item, count) ? count : 0;
			// 入りきらないときは入るだけ (装備・武器は 1 マスに 1 個)
			while (added < count && p.Bag.Add(entry.Item, 1)) added++;
			result.Text = added == count ? Texts.GaveItem(entry.Name, count) : added > 0 ? Texts.GavePart(entry.Name, added) : Texts.BagFull;
		}
		catch (Exception error)
		{
			result.Text = Texts.GiveFailed;
			GD.PushError($"[creative-mode] items: {error}");
		}
	}
}
