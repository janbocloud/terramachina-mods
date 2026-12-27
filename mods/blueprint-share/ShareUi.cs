using System.Reflection;
using Godot;
using TerraMachina;
using TerraMachina.Core;

namespace BlueprintShare;

/// <summary>ブループリントツールの画面 (ConstructionUi) に、共有と取り込みのボタンを足す</summary>
internal static class ShareUi
{
	private const BindingFlags Members = BindingFlags.NonPublic | BindingFlags.Instance;
	private const int PartsPerFrame = 4;
	private const double ReplySeconds = 15;

	private static readonly FieldInfo? Entries = typeof(ConstructionUi).GetField("entries", Members);
	private static readonly FieldInfo? Signature = typeof(ConstructionUi).GetField("signature", Members);

	/// <summary>コントローラーで選んでいる場所を移す (非公開。無ければ移さない)</summary>
	private static readonly MethodInfo? SelectForController = typeof(GameUi).GetMethods(Members | BindingFlags.Public)
		.FirstOrDefault(m => m.Name == "SelectControllerTarget" && m.GetParameters() is [{ } a] && a.ParameterType.IsAssignableFrom(typeof(Button)));

	private sealed class Upload
	{
		public required SessionController Session;
		public required string[] Parts;
		public required string Name;
		public required int Token;
		public required int Reset;
		public required HashSet<int> Before;
		public int Sent;
		public ulong SentAt;
	}

	private static Upload? upload;

	public static void Check()
	{
		if (Entries?.FieldType != typeof(VBoxContainer) || Signature?.FieldType != typeof(string)) throw new MissingFieldException("ConstructionUi", "entries / signature");
	}

	// ---- 画面 ----

	public static void Decorate(ConstructionUi ui)
	{
		VBoxContainer entries = (VBoxContainer)Entries!.GetValue(ui)!;
		if (entries.GetNodeOrNull("BlueprintActions") is not VBoxContainer actions || actions.HasNode("ShareImport")) return;

		HBoxContainer row = new() { Name = "ShareImport", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		row.AddThemeConstantOverride("separation", 6);
		actions.AddChild(row);
		Label title = new() { Text = Texts.Import, MouseFilter = Control.MouseFilterEnum.Ignore, AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled };
		title.AddThemeFontSizeOverride("font_size", 17);
		title.AddThemeColorOverride("font_color", new Color("9bb0b8"));
		row.AddChild(title);
		Button(row, "SharePaste", Texts.Paste, Texts.PasteTip, () => Import(ui.Game, ReadClipboard)).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		Button(row, "ShareOpen", Texts.Open, Texts.OpenTip, () => OpenFile(ui.Game)).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

		messageLabel = new Label
		{
			Name = "ShareMessage", MouseFilter = Control.MouseFilterEnum.Ignore, AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled,
			AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Godot.Vector2(120f, 0f)
		};
		messageLabel.AddThemeFontSizeOverride("font_size", 15);
		messageLabel.AddThemeColorOverride("font_color", new Color("81deca"));
		actions.AddChild(messageLabel);
		ShowMessage();

		foreach (ConstructionBlueprint blueprint in ui.Game.Session.Data.Blueprints)
		{
			int id = blueprint.Id;
			// 並べ替えの間は、行に Delete が無い
			if (entries.GetNodeOrNull($"Blueprint{id}") is not HBoxContainer line || line.GetNodeOrNull("Delete") is not Button delete) continue;
			Button share = Button(line, "Share", Texts.Share, Texts.ShareTip, () => ShowShare(ui, line, id), 58f);
			line.MoveChild(share, delete.GetIndex());
		}
	}

	private static void ShowShare(ConstructionUi ui, HBoxContainer line, int id)
	{
		foreach (Node child in line.GetChildren())
		{
			line.RemoveChild(child);
			child.QueueFree();
		}
		Button copy = Button(line, "ShareCopy", Texts.Copy, "", () => Export(ui, id, toFile: false));
		copy.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		Button(line, "ShareSave", Texts.Save, "", () => Export(ui, id, toFile: true)).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		Button(line, "ShareBack", Texts.Back, "", () => Redraw(ui), 64f);
		if (ui.Game.Gamepad?.Active == true) SelectForController?.Invoke(ui.Game.Ui, new object[] { copy });
	}

	private static void Redraw(ConstructionUi ui)
	{
		Signature!.SetValue(ui, "");
		ui.Refresh();
	}

	private static Button Button(Node parent, string name, string text, string tip, Action action, float width = 120f)
	{
		Button button = new()
		{
			Name = name,
			Text = text,
			TooltipText = tip,
			CustomMinimumSize = new Godot.Vector2(width, 44f),
			FocusMode = Control.FocusModeEnum.All,
			ClipText = true,
			AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled
		};
		button.Pressed += action;
		parent.AddChild(button);
		return button;
	}

	// 小さい画面ではゲームの通知が設計図の画面に隠れるので、画面の中にも出す
	private const ulong MessageTime = 8000;
	private static string message = "";
	private static ulong messageUntil;
	private static Label? messageLabel;

	private static void Notice(Game game, string text)
	{
		game.Ui?.ShowNotice(text);
		message = text;
		messageUntil = Time.GetTicksMsec() + MessageTime;
		ShowMessage();
	}

	private static void ShowMessage()
	{
		if (messageLabel == null || !GodotObject.IsInstanceValid(messageLabel)) return;
		messageLabel.Text = message;
		messageLabel.Visible = message.Length > 0;
	}

	// ---- クリップボード (ほかのソフトが使っている間は失敗するので、少し待ってやり直す) ----

	private const int ClipboardTries = 6;
	private const int ClipboardWait = 40;

	private static string ReadClipboard()
	{
		for (int i = 0; i < ClipboardTries; i++)
		{
			string text = DisplayServer.ClipboardGet();
			if (text.Length > 0) return text;
			Thread.Sleep(ClipboardWait);
		}
		return "";
	}

	private static bool WriteClipboard(string text)
	{
		for (int i = 0; i < ClipboardTries; i++)
		{
			DisplayServer.ClipboardSet(text);
			Thread.Sleep(ClipboardWait);
			if (DisplayServer.ClipboardGet() == text) return true;
		}
		return false;
	}

	// ---- 書き出し ----

	private static void Export(ConstructionUi ui, int id, bool toFile)
	{
		Game game = ui.Game;
		ConstructionBlueprint? blueprint = game.Session.Data.Blueprints.FirstOrDefault(b => b.Id == id);
		if (blueprint == null)
		{
			Redraw(ui);
			return;
		}
		string name = Localization.BlueprintName(blueprint);
		string json = Codec.ToJson(game.Session.Data, blueprint, ProjectSettings.GetSetting("application/config/version").AsString());
		if (!toFile)
		{
			string text = Codec.ToText(json);
			Notice(game, WriteClipboard(text) ? Texts.Copied(name, text.Length) : Texts.Error("clipboard"));
			Redraw(ui);
			return;
		}
		char[] bad = Path.GetInvalidFileNameChars();
		string file = string.Concat(name.Select(c => bad.Contains(c) ? '_' : c)).Trim(' ', '.');
		Dialog(game, Texts.SaveTitle, (file.Length == 0 ? Texts.Untitled : file) + ".json", DisplayServer.FileDialogMode.SaveFile, path =>
		{
			File.WriteAllText(path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? path : path + ".json", json);
			Notice(game, Texts.Saved(name));
			if (GodotObject.IsInstanceValid(ui)) Redraw(ui);
		});
	}

	// ---- 取り込み ----

	private static void OpenFile(Game game) => Dialog(game, Texts.OpenTitle, "", DisplayServer.FileDialogMode.OpenFile, path => Import(game, () =>
	{
		if (new FileInfo(path).Length > Codec.MaxJson) throw new ShareException("large");
		return File.ReadAllText(path);
	}));

	private static void Import(Game game, Func<string> source)
	{
		SessionController session = game.Session;
		try
		{
			if (!session.Running || session.LocalPlayer == null) return;
			string text = source();
			if (!session.Client)
			{
				session.Command(new GameCommand { Kind = ShareMod.ImportCommand, Text = text });
				(Prepared? done, string reason) = Transfer.Last;
				Notice(game, done == null ? Texts.Error(reason) : Texts.Imported(done.Blueprint.Name, done.Reset));
				return;
			}
			// 参加者: 先に自分の側で確かめて、通るものだけを送る
			Envelope envelope = Codec.Read(text);
			string packed = Codec.ToText(System.Text.Json.JsonSerializer.Serialize(envelope, SaveCodec.Options));
			Prepared prepared = Importer.Prepare(session.Data, envelope);
			string[] parts = Transfer.Split(packed);
			if (parts.Length > Transfer.MaxParts) throw new ShareException("remote");
			upload = new Upload
			{
				Session = session, Parts = parts, Name = prepared.Blueprint.Name, Reset = prepared.Reset,
				Token = Random.Shared.Next(1, int.MaxValue), Before = session.Data.Blueprints.Select(b => b.Id).ToHashSet()
			};
			Notice(game, Texts.Sending);
		}
		catch (ShareException error)
		{
			Notice(game, Texts.Error(error.Reason));
		}
		catch (Exception error) when (error is IOException or UnauthorizedAccessException)
		{
			Notice(game, Texts.Error("file"));
		}
	}

	/// <summary>毎フレーム: 参加者の分けた文字列を送り、ホストから届いた一覧で結果を確かめる</summary>
	public static void Frame()
	{
		if (message.Length > 0 && Time.GetTicksMsec() > messageUntil)
		{
			message = "";
			ShowMessage();
		}
		Upload? u = upload;
		if (u == null) return;
		if (!GodotObject.IsInstanceValid(u.Session) || !u.Session.Running || !u.Session.Client || (Engine.GetMainLoop() as SceneTree)?.CurrentScene is not Game game)
		{
			upload = null;
			return;
		}
		for (int i = 0; i < PartsPerFrame && u.Sent < u.Parts.Length; i++, u.Sent++)
		{
			u.Session.Command(new GameCommand { Kind = ShareMod.ImportCommand, Target = u.Token, Value = u.Sent, Count = u.Parts.Length, Text = u.Parts[u.Sent] });
			u.SentAt = Time.GetTicksMsec();
		}
		if (u.Sent < u.Parts.Length) return;
		if (u.Session.Data.Blueprints.Any(b => !b.Temporary && !u.Before.Contains(b.Id) && b.Name == u.Name))
		{
			upload = null;
			Notice(game, Texts.Imported(u.Name, u.Reset));
		}
		else if (Time.GetTicksMsec() - u.SentAt > ReplySeconds * 1000)
		{
			upload = null;
			Notice(game, Texts.Error("timeout"));
		}
	}

	// ---- ファイルを選ぶ画面 (OS のもの) ----

	// 最後に使ったフォルダ。MOD のフォルダに置くと、マルチプレイの一致の判定が変わるので、ゲームのユーザーフォルダに置く
	private const string SettingsPath = "user://blueprint-share.cfg";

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

	private static void Dialog(Game game, string title, string file, DisplayServer.FileDialogMode mode, Action<string> chosen)
	{
		if (!DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
		{
			Notice(game, Texts.Error("dialog"));
			return;
		}
		Callable callback = Callable.From((bool ok, string[] paths, int _) =>
		{
			if (!ok || paths.Length == 0 || !GodotObject.IsInstanceValid(game)) return;
			try
			{
				chosen(paths[0]);
				RememberFolder(paths[0]);
			}
			catch (Exception error) when (error is IOException or UnauthorizedAccessException)
			{
				Notice(game, Texts.Error("file"));
			}
		});
		DisplayServer.FileDialogShow(title, LastFolder(), file, false, mode, new[] { $"*.json;{Texts.Filter}" }, callback);
	}
}
