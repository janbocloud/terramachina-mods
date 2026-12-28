using System.Collections;
using System.Reflection;
using TerraMachina;
using TerraMachina.Core;

namespace CreativeMode;

/// <summary>
/// マルチプレイの参加者への対応。
/// ワールドの本物のデータはホストだけが持ち、参加者の画面にあるのは写しなので、参加者は自分だけで完結する機能だけを使える
/// (自分の位置は参加者の側で決まり、ホストへ送られる)
/// </summary>
internal static class Guests
{
	private const string HostKey = "host";
	private const string MapCommand = "map";

	private static readonly FieldInfo Streams = Reflect.Field(typeof(SessionController), "terrainStreams");

	/// <summary>これより多くの研究が一度に終わったら、全解放とみなして通知を出さない</summary>
	private const int ManyResearch = 10;
	private static int research = -1;

	public static void Register(ModContext context) => Entry.Try(Feature.Guests, () => context.OnCommand(MapCommand, SendMap));

	public static void Reset() => research = -1;

	/// <summary>参加者へ送る写しに印を付ける。ModState を入れ替えるので、ホストのセーブには残らない</summary>
	public static void Mark(SessionData copy) => copy.ModState = new(copy.ModState, StringComparer.Ordinal) { [Entry.Id] = new(StringComparer.Ordinal) { [HostKey] = "1" } };

	public static bool HostIsCreative(SessionData? data) => data?.ModState != null && data.ModState.TryGetValue(Entry.Id, out var state) && state.ContainsKey(HostKey);

	/// <summary>ホストが研究を全解放したときに、参加者の画面に数百件の通知を出さない</summary>
	public static void Update(TerraMachina.Game game)
	{
		SessionData data = game.Session.Data;
		int now = data.Technology.CompletedResearch.Count;
		if (research >= 0 && now - research >= ManyResearch) Research.Quiet(game, data);
		research = now;
	}

	// ---- マップの全解放 ----
	// 参加者は近くの地形しか受け取っていないので、自分だけでは地図を作れない。ホストの MOD に頼んで、その人だけに送ってもらう

	public static void RequestMap(TerraMachina.Game game) => game.Session.Command(new GameCommand { Kind = $"mod:{Entry.Id}:{MapCommand}" });

	/// <summary>ホスト：いまいるディメンションの地図を全部、頼んだ人へ送る列に入れる。ホストやほかの参加者の地図は変わらない</summary>
	private static string SendMap(Simulation sim, int playerId, GameCommand command)
	{
		if (!Entry.Host || sim != Entry.Sim || sim.Player(playerId) is not { } player) return "";
		if (((IDictionary)Streams.GetValue(Entry.Game!.Session)!)[playerId] is not { } stream) return "";
		Type type = stream.GetType();
		if ((int)Member(type, "World", stream)! != player.World) return "";
		var pending = (Dictionary<int, byte>)Member(type, "PendingMapBytes", stream)!;
		WorldData world = sim.Data.Worlds[player.World];
		int cells = checked(world.TerrainWidth * world.TerrainHeight);
		int length = (cells + 7) / 8;
		// 1 度に送る量はゲームが決めていて、全部で 1 分ほどかかる。頼んだ人のいる高さに近い行から入れる
		int row = Math.Clamp((int)(player.Y / world.CellSize), 0, world.TerrainHeight - 1);
		foreach (int y in Enumerable.Range(0, world.TerrainHeight).OrderBy(y => Math.Abs(y - row)))
		{
			for (int i = y * world.TerrainWidth / 8; i <= Math.Min(length - 1, ((y + 1) * world.TerrainWidth - 1) / 8); i++)
			{
				// 最後の 1 バイトは、地形の外のビットを立てない (ゲームと同じ)
				byte all = i == length - 1 && cells % 8 != 0 ? (byte)((1 << (cells % 8)) - 1) : (byte)0xFF;
				// ホストが探索した分は、ゲームがふだんから送っている
				if (i >= world.MapExplored.Length || world.MapExplored[i] != all) pending[i] = all;
			}
		}
		return "";
	}

	private static object? Member(Type type, string name, object target) =>
		type.GetField(name, Reflect.Members)?.GetValue(target) ?? type.GetProperty(name, Reflect.Members)?.GetValue(target) ?? throw new MissingMemberException(type.Name, name);
}
