using System.Reflection;
using System.Text.Json;
using BlueprintShare;
using TerraMachina.Core;

int failed = 0;
void Check(string name, bool ok)
{
	Console.WriteLine((ok ? "OK  " : "NG  ") + name);
	if (!ok) failed++;
}
string Reason(Action action)
{
	try { action(); return "(通った)"; }
	catch (ShareException error) { return error.Reason; }
}
string Json(object value) => JsonSerializer.Serialize(value, SaveCodec.Options);

Importer.Check();
if (args is ["--planner", string folder]) return Planner(folder);
SessionData world = SessionData.Create(false, 12345);
SessionData other = SessionData.Create(false, 999);
world.WorldId = Guid.NewGuid().ToString("N");
other.WorldId = Guid.NewGuid().ToString("N");

ConstructionBlueprint Blocks(string name) => new()
{
	Id = 7, Name = name, Width = 4, Height = 2, TerrainScale = 2,
	Blocks = { new BlueprintCell { X = 0, Y = 0, Item = ItemKind.Block }, new BlueprintCell { X = 1, Y = 0, Item = ItemKind.Block } }
};
string text = Codec.ToText(Codec.ToJson(world, Blocks("試し"), "1.0.5"));
Check("文字列の往復", Json(Codec.Read(text).Blueprint!) == Json(Blocks("試し")));
Check("改行の入った文字列", Codec.Read(" " + text.Insert(40, "\r\n") + "\n").Blueprint!.Name == "試し");
Check("JSON の往復 (BOM あり)", Codec.Read("\uFEFF" + Codec.ToJson(world, Blocks("試し"), "1.0.5")).Blueprint!.Blocks.Count == 2);

foreach ((string label, string? source, string expected) in new (string, string?, string)[]
{
	("空", "  ", "empty"), ("null", null, "empty"), ("ただの文", "こんにちは", "format"),
	("途中で切れた文字列", text[..(text.Length / 2)], "broken"), ("base64 でない", "TMBP1:あいう", "broken"), ("中身なし", "TMBP1:", "broken"),
	("別の JSON", "{\"type\":\"x\"}", "format"), ("壊れた JSON", "{\"type\":", "broken"), ("型の違う JSON", "{\"type\":\"terra-machina-blueprint\",\"version\":1,\"blueprint\":[]}", "broken"),
	("新しい形式", "{\"type\":\"terra-machina-blueprint\",\"version\":2,\"blueprint\":{}}", "version"),
	("展開すると大きすぎる", Codec.ToText(new string(' ', Codec.MaxJson + 1)), "large")
})
{
	string got = Reason(() => Codec.Read(source));
	Check($"断る: {label} → {got}", got == expected);
}

string Try(Action<ConstructionBlueprint> edit)
{
	ConstructionBlueprint b = Blocks("x");
	edit(b);
	return Reason(() => Importer.Prepare(world, new Envelope { Blueprint = b, World = Codec.WorldKey(world) }));
}
Check("断る: 空の設計図", Try(b => b.Blocks.Clear()) == "invalid");
Check("断る: 範囲の外", Try(b => b.Blocks[0].X = 99) == "invalid");
Check("断る: 大きすぎる幅", Try(b => b.Width = 1024) == "invalid");
Check("断る: null の並び", Try(b => b.Pipes = null!) == "invalid" && Try(b => b.Machines = null!) == "invalid" && Try(b => b.Machines.Add(null!)) == "invalid");
Check("断る: 知らない設備", Try(b => b.Machines.Add(new BlueprintMachine { Item = (ItemKind)123456789 })) == "invalid");
Check("断る: マイクロバース", Try(b => b.MicroverseLayout = true) == "microverse");
Check("名前の整形 (改行・長さ)", Importer.Prepare(world, new Envelope { Blueprint = Blocks("a\nb" + new string('c', 90)) }).Blueprint.Name is { Length: 48 } n && !n.Contains('\n'));

// コマンドでの取り込み (ホスト・参加者の分割送信)
Simulation sim = new(world);
PlayerData? player = world.Players.FirstOrDefault();
if (player == null) world.Players.Add(player = new PlayerData { Id = 1, Name = "test" });
player.Active = true;
GameCommand Send(string t, int token = 0, int value = 0, int count = 1) => new() { Kind = "mod:blueprint.share:import", Text = t, Target = token, Value = value, Count = count };
Transfer.Receive(sim, player.Id, Send(text));
Check("断る: ツールを持っていない", Transfer.Last.Reason == "tool" && world.Blueprints.Count == 0);
player.Bag.Slots[player.Bag.Selected] = new ItemStack { Kind = ItemKind.BlueprintTool, Count = 1 };
int next = world.NextBlueprintId;
Transfer.Receive(sim, player.Id, Send(text));
Check("ホストの取り込み", Transfer.Last.Done != null && world.Blueprints.Count == 1 && world.Blueprints[0].Id == next && world.NextBlueprintId == next + 1 && player.SelectedBlueprintId == next);
ConstructionBlueprint big = Blocks("分割");
big.Width = 200; big.Height = 200;
big.Blocks.Clear();
Random random = new(1);
for (int y = 0; y < 200; y++) for (int x = 0; x < 200; x++) if (random.Next(8) == 0) big.Blocks.Add(new BlueprintCell { X = x, Y = y, Item = ItemKind.Block });
string[] parts = Transfer.Split(Codec.ToText(Codec.ToJson(world, big, "1.0.5")));
GameCommand[] sends = parts.Select((p, i) => Send(p, 55, i, parts.Length)).ToArray();
sends[0].Sequence = long.MaxValue;
Check($"参加者の 1 回分が 1,024 文字以内 ({parts.Length} 回・最大 {sends.Max(c => Json(c).Length)} 文字)", sends.All(c => Json(c).Length <= 1024));
foreach (GameCommand c in sends[..^1]) Transfer.Receive(sim, player.Id, c);
Check("途中では保存しない", world.Blueprints.Count == 1);
Transfer.Receive(sim, player.Id, sends[^1]);
Check("参加者の分割送信", world.Blueprints.Count == 2 && world.Blueprints[1].Blocks.Count == big.Blocks.Count);
Transfer.Receive(sim, player.Id, Send("x", 1, 9, 5));
Check("断る: 分割の番号が範囲の外", Transfer.Last.Reason == "broken");
for (int i = world.Blueprints.Count; i < 32; i++) Transfer.Receive(sim, player.Id, Send(text));
Transfer.Receive(sim, player.Id, Send(text));
Check("断る: 33 件目", world.Blueprints.Count == 32 && Transfer.Last.Reason == "full");
Check("セーブの検証・読み直し", SaveCodec.Decode(SaveCodec.Encode(world)).Blueprints.Count == 32);

// 実際のセーブの設計図
if (args.Length > 0)
{
	SessionData real = SaveCodec.DecodeFile(args[0]);
	foreach (ConstructionBlueprint b in real.Blueprints.ToArray())
	{
		string json = Codec.ToJson(real, b, "1.0.5");
		string packed = Codec.ToText(json);
		string label = $"{b.Width}x{b.Height} 設備 {b.Machines.Count} 配管 {b.Pipes.Count}: 文字列 {packed.Length:#,0} / JSON {json.Length:#,0}";
		Prepared same = Importer.Prepare(real, Codec.Read(packed));
		same.Blueprint.Temporary = b.Temporary;
		Check($"同じワールド {label}", same.Reset == 0 && Json(same.Blueprint) == Json(b));
		Prepared moved = Importer.Prepare(other, Codec.Read(packed));
		Check($"別のワールド {label}・初期値に戻した数 {moved.Reset}", moved.Blueprint.Machines.Count == b.Machines.Count && moved.Blueprint.Pipes.Count == b.Pipes.Count);
	}
}
Console.WriteLine(failed == 0 ? "すべて OK" : $"{failed} 件が NG");
return failed == 0 ? 0 : 1;

// 攻略サイトの生産プランナーが作った設計図 (npm run check:planner の TM_BLUEPRINT_OUT) を、ゲームの検証に通す
int Planner(string folder)
{
	const BindingFlags members = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
	MethodInfo newMachine = typeof(ConstructionRules).GetMethod("NewMachine", members)!;
	MethodInfo current = typeof(Items).GetMethod("CurrentComponentRecipe", members)!;
	MethodInfo canCraft = typeof(Fabrication).GetMethod("CanCraft", members, new[] { typeof(MachineData), typeof(ItemKind) })!;
	SessionData data = SessionData.Create(false, 1);
	int files = 0, machines = 0, set = 0;
	foreach (string path in Directory.EnumerateFiles(folder, "*.json"))
	{
		files++;
		Envelope envelope = Codec.Read(File.ReadAllText(path));
		string error = "";
		try
		{
			Prepared prepared = Importer.Prepare(data, envelope);
			if (prepared.Reset > 0) error = $"初期値に戻した設備 {prepared.Reset}";
			foreach (BlueprintMachine entry in prepared.Blueprint.Machines)
			{
				machines++;
				MachineData m = (MachineData)newMachine.Invoke(null, new object[] { entry, 0, 0, 2 })!;
				MachineSettings s = entry.Settings;
				if (s.AutoRecipe != 0 || s.IndustrialRecipeId != 0 || s.MatterRecipe > 0 && MatterRules.IsPrinter(m)) set++;
				if (s.AutoRecipe != 0 && (!(bool)canCraft.Invoke(null, new object[] { m, s.AutoRecipe })! || (ItemKind)current.Invoke(null, new object[] { s.AutoRecipe })! != s.AutoRecipe)) error = $"組立機で作れない {s.AutoRecipe}";
				if (MatterRules.IsPrinter(m) && s.MatterRecipe != 0 && !MatterRules.CanPrint(m, s.MatterRecipe)) error = $"印刷できない {s.MatterRecipe}";
				if (s.Selected != 0 && Factory.FormerRecipe(m, s.Selected, s.PressIngot)?.OriginalId != s.IndustrialRecipeId) error = "成形機の形とレシピが違う";
			}
		}
		catch (ShareException e)
		{
			error = e.Reason;
		}
		if (error.Length == 0) continue;
		if (failed++ < 20) Console.WriteLine($"NG  {Path.GetFileName(path)} {envelope.Blueprint!.Name}: {error}");
	}
	Console.WriteLine($"設計図 {files} 件 / 設備 {machines} 台 (作るものあり {set} 台) / NG {failed} 件");
	return failed == 0 && files > 0 ? 0 : 1;
}
