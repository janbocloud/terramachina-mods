using TerraMachina.Core;

namespace BlueprintShare;

/// <summary>
/// 取り込みのコマンド。ゲームはマルチプレイの参加者のコマンドを 1 回 1,024 文字までしか受け取らないので、
/// 参加者は文字列を分けて送り、ホストがつなぎ直す。
/// Target 送信の番号・Value 何番目か・Count 全部の数・Text 中身。
/// </summary>
internal static class Transfer
{
	public const string Command = "import";
	public const int Part = 600;
	public const int MaxParts = 500;

	private sealed class Pending
	{
		public int Token;
		public string[] Parts = Array.Empty<string>();
		public int Received;
	}

	private static readonly Dictionary<int, Pending> pending = new();
	private static Simulation? owner;

	/// <summary>この PC で最後に取り込んだ結果 (ホスト・シングルプレイの画面に出す)</summary>
	public static (Prepared? Done, string Reason) Last { get; private set; }

	public static string[] Split(string text) => text.Chunk(Part).Select(c => new string(c)).ToArray();

	/// <summary>例外を外へ出すと、ゲームが MOD を止めてしまうので、すべてここで受ける</summary>
	public static string Receive(Simulation simulation, int playerId, GameCommand command)
	{
		Last = (null, "invalid");
		try
		{
			if (owner != simulation)
			{
				owner = simulation;
				pending.Clear();
			}
			PlayerData? player = simulation.Player(playerId);
			if (player == null || !player.Active || player.Bag.ActiveKind != ItemKind.BlueprintTool) throw new ShareException("tool");
			string? text = Join(playerId, command);
			if (text == null) return "";
			Prepared prepared = Importer.Prepare(simulation.Data, Codec.Read(text));
			Importer.Save(simulation.Data, player, prepared);
			Last = (prepared, "");
		}
		catch (ShareException error)
		{
			Last = (null, error.Reason);
		}
		catch (Exception)
		{
			Last = (null, "invalid");
		}
		return "";
	}

	private static string? Join(int playerId, GameCommand c)
	{
		if (c.Count == 1) return c.Text;
		if (c.Count is < 1 or > MaxParts || c.Value < 0 || c.Value >= c.Count || c.Text is not { Length: > 0 and <= Part }) throw new ShareException("broken");
		if (!pending.TryGetValue(playerId, out Pending? p) || p.Token != c.Target || p.Parts.Length != c.Count)
		{
			pending[playerId] = p = new Pending { Token = c.Target, Parts = new string[c.Count] };
		}
		if (p.Parts[c.Value] == null) p.Received++;
		p.Parts[c.Value] = c.Text;
		if (p.Received < p.Parts.Length) return null;
		pending.Remove(playerId);
		return string.Concat(p.Parts);
	}
}
