using TerraMachina;
using TerraMachina.Core;

namespace Teleport;

/// <summary>
/// 電力を引いて、プレイヤーを動かす。
/// 電力はホストだけが変えられるので、参加者の分も、MOD のコマンドで頼まれたホストが行う (消費電力はホストの設定になる)
/// </summary>
internal static class Warp
{
	public const string Command = "go";

	/// <summary>参加者が着いたときの演出の長さ (秒)。ゲームのテレポーターと同じ</summary>
	private const float Arrival = 0.55f;

	/// <summary>ワールドの座標 (px) へのテレポートを頼む。シングルプレイとホストでは、その場で動く</summary>
	public static void Request(TerraMachina.Game game, float x, float y, bool map) =>
		game.Session.Command(new GameCommand { Kind = $"mod:{Entry.Id}:{Command}", X = (int)MathF.Round(x), Y = (int)MathF.Round(y), Value = map ? 1 : 0 });

	public static string Receive(Simulation sim, int playerId, GameCommand command)
	{
		// 例外を出すと、ゲームがこの MOD のコマンドを止めてしまう
		try
		{
			if (Entry.Game is not { Session: { Client: false } session } game || session.Sim != sim || sim.Player(playerId) is not { } player) return "";
			bool local = playerId == session.LocalId && !session.Dedicated;
			if (Refuse(sim, player, command, local) is not { } reason)
			{
				if (local) game.Sounds.Play("gate");
			}
			else if (local) game.Ui.ShowNotice(reason);
			else Simulation.Tell(player, reason);
		}
		catch (Exception error)
		{
			Entry.Log(error);
		}
		return "";
	}

	/// <summary>テレポートする。できないときは、何も変えずに理由を返す</summary>
	private static string? Refuse(Simulation sim, PlayerData p, GameCommand command, bool local)
	{
		if (!p.Active || p.Transferring || p.MountedVehicle || p.RailRide != null || CoilRushRules.Running(p) || BedRestRules.IsSleeping(p)) return Texts.Busy;
		WorldData world = sim.Data.Worlds[p.World];
		if (DungeonRules.IsDungeonWorld(world)) return Texts.NotInDungeon;
		if (command.X < 0 || command.Y < 0 || command.X >= world.TerrainWidth * world.CellSize || command.Y >= world.TerrainHeight * world.CellSize) return Texts.Outside;
		int percent = Costs.Percent(command.Value == 1);
		double energy = Costs.Energy(world, percent);
		if (percent > 0 && energy <= 0.0) return Texts.NoStorage;
		if (world.Energy < energy) return Texts.NoPower(energy, percent, world.Energy);
		// 岩の中なら、ゲームのテレポーターと同じく、近くの空いている場所へずらす
		if (!TeleporterRules.TryNearbyClearPosition(world, command.X, command.Y, out float x, out float y)) return Texts.Blocked;
		Costs.Spend(world, energy);
		p.X = x;
		p.Y = y;
		p.Vx = p.Vy = 0f;
		p.OnGround = false;
		// 参加者の位置は、参加者の側で決まる。到着の演出にすると、ゲームがテレポーターと同じ手順で、ホストの決めた位置を参加者に送る
		if (!local) p.ReturnArrival = Arrival;
		return null;
	}
}
