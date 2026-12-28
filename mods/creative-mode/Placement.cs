using TerraMachina.Core;

namespace CreativeMode;

/// <summary>無限設置：設置の前の持ち物・倉庫を覚えておき、減った分だけ戻す</summary>
internal static class Placement
{
	public static bool Places(string command) => command is "build" or "build_original" or "rail_line" or "wall_fill" or "construction_place";

	public sealed class Before(PlayerData player, WorldData world)
	{
		private readonly ItemStack?[] slots = player.Bag.Slots.Select(s => s?.Copy()).ToArray();
		private readonly ItemStack? cursor = player.Bag.Cursor?.Copy();
		private readonly int origin = player.Bag.CursorOrigin;
		private readonly Dictionary<ItemKind, long> portable = new(world.PortableStock);
		private readonly Dictionary<Material, long> stock = world.Stock.Materials.ToDictionary(m => m, m => world.Stock.Thousandths(m));

		public void Restore()
		{
			Backpack bag = player.Bag;
			for (int i = 0; i < slots.Length; i++)
			{
				if (Missing(slots[i], bag.Slots[i])) bag.Slots[i] = slots[i];
			}
			if (Missing(cursor, bag.Cursor))
			{
				bag.Cursor = cursor;
				bag.CursorOrigin = origin;
			}
			foreach ((ItemKind kind, long count) in portable)
			{
				if (world.PortableStock.GetValueOrDefault(kind) < count) world.PortableStock[kind] = count;
			}
			foreach ((Material material, long amount) in stock)
			{
				long lost = amount - world.Stock.Thousandths(material);
				if (lost > 0) world.Stock.AddFraction(material, lost);
			}
		}

		private static bool Missing(ItemStack? before, ItemStack? after) => before != null && (after == null || (after.Kind == before.Kind && after.Count < before.Count));
	}

	public static Before? Remember(PlayerData player, WorldData? world) => world == null ? null : new Before(player, world);
}
