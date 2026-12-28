using System.Reflection;
using TerraMachina.Core;

namespace CreativeMode;

/// <summary>破壊モード：オールリムーバーの撤去 (ゲームの処理) に、岩などの地形と、大鉱脈・間欠泉を足したもの</summary>
internal static class Demolition
{
	private static readonly MethodInfo RemoveAll = Reflect.Method(typeof(Simulation), "RemoveAllConstruction");
	private static readonly MethodInfo Harvest = Reflect.Method(typeof(Simulation), "HarvestPlantAbove");
	private static readonly MethodInfo NearProp = Reflect.Method(Reflect.GameType("TerraMachina.Core.MiningQueryCache"), "HasPropNearTerrain");

	/// <summary>範囲 (地形のマス) を壊す。返り値は画面に出す文 (問題が無ければ空)</summary>
	public static string Run(Simulation sim, PlayerData player, WorldData world, int x, int y, int width, int height)
	{
		if (!player.Active || player.Transferring) return Texts.DemolishBusy;
		if (DungeonRules.IsDungeonWorld(world)) return Texts.NotInDungeon;
		int left = Math.Clamp(x, 0, world.TerrainWidth), top = Math.Clamp(y, 0, world.TerrainHeight);
		int right = Math.Clamp(x + width, 0, world.TerrainWidth), bottom = Math.Clamp(y + height, 0, world.TerrainHeight);
		if (left >= right || top >= bottom) return "";
		string message = Clear(sim, player, world, left, top, right - left, bottom - top, walls: true);
		// マイクロバースの回収の開始は、失敗ではない
		if (message.Length > 0 && !world.Machines.Any(m => m.MicroverseDismantle != null)) return message;

		int scale = world.TerrainScale;
		foreach (ResourceNodeData node in world.ResourceNodes.ToArray())
		{
			if (left >= (node.X + ResourceNodeRules.Width) * scale || right <= node.X * scale || top >= (node.Y + ResourceNodeRules.Height) * scale || bottom <= node.Y * scale) continue;
			foreach (MachineData machine in world.Machines.Where(m => m.ResourceNodeId == node.Id || m.NodeAnalysisNodeId == node.Id).ToArray())
			{
				string error = Clear(sim, player, world, machine.X * scale, machine.Y * scale, machine.W * scale, machine.H * scale, walls: false);
				if (error.Length > 0) return error;
			}
			CreativeNodes.Remove(world, node);
		}

		bool relic = false;
		for (int ty = top; ty < bottom; ty++)
		{
			for (int tx = left; tx < right; tx++)
			{
				Ground ground = world.Tile(tx, ty);
				if (ground is Ground.Air or Ground.Built || CreativeNodes.Protected(world, tx, ty) || ArtificialNestRules.ProtectsFloor(world, tx, ty)) continue;
				if (MythicRelicRules.At(world, tx, ty) != null)
				{
					// ミシックコードの入った結晶は、壊すと中身ごと無くなるので残す
					relic = true;
					continue;
				}
				world.SetTile(tx, ty, Ground.Air);
				if ((bool)NearProp.Invoke(null, [world, tx, ty])!) BiomeProps.TryRemoveNearTerrain(world, world.CavityProps, tx, ty, out _, player);
				Harvest.Invoke(sim, [player, world, tx, ty]);
			}
		}
		return message.Length > 0 ? message : relic ? Texts.RelicKept : "";
	}

	/// <summary>ゲームのオールリムーバーの処理を呼ぶ。手にオールリムーバーを持っているかを見るので、その間だけ持ったことにする</summary>
	private static string Clear(Simulation sim, PlayerData player, WorldData world, int x, int y, int width, int height, bool walls)
	{
		Backpack bag = player.Bag;
		int selected = bag.Selected;
		ItemStack? held = bag.Slots[selected];
		bag.Slots[selected] = new ItemStack(ItemKind.AllRemover, 1);
		try
		{
			return (string)RemoveAll.Invoke(sim, [player, new GameCommand { Kind = walls ? "all_remove" : "all_remove_keep_walls", Target = world.Id, X = x, Y = y, Value = width, Count = height }, false])!;
		}
		finally
		{
			bag.Slots[selected] = held;
		}
	}
}
