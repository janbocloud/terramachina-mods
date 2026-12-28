using System.Reflection;
using TerraMachina.Core;

namespace CreativeMode;

/// <summary>
/// 大鉱脈・間欠泉を置く・消す・成分を変える。
/// ゲームはセーブデータを読むときに資源 (ResourceNodes) を検査し、合わないものがあると読み込みを止める。
/// そのため、置ける場所と選べる成分はゲームの検査に通るものだけにし、変えるたびに検査を通す
/// </summary>
internal static class CreativeNodes
{
	private static readonly MethodInfo Bounds = Reflect.Method(typeof(UndergroundStructureRules), "ContainsBounds", typeof(WorldData), typeof(int), typeof(int), typeof(int), typeof(int));
	private static readonly MethodInfo Excavation = Reflect.Method(typeof(Simulation), "ExcavationProtected");

	// ---- 印：この MOD が置いた資源。値は「空」か「済」 ----

	private const string Prefix = "node:";
	private const string Empty = "empty";
	private const string Chosen = "chosen";

	private static string Key(WorldData world, ResourceNodeData node) => $"{Prefix}{world.Id}:{world.Seed}:{node.Id}:{node.X}:{node.Y}";

	private static Dictionary<string, string>? Marks => Entry.Host && Entry.Sim is { } sim && sim.Data.ModState.TryGetValue(Entry.Id, out var state) ? state : null;

	public static bool IsMine(WorldData world, ResourceNodeData node) => Marks?.ContainsKey(Key(world, node)) == true;

	public static bool IsEmpty(WorldData world, ResourceNodeData node) => Marks is { } marks && marks.TryGetValue(Key(world, node), out string? value) && value == Empty;

	private static void Mark(WorldData world, ResourceNodeData node, string value)
	{
		var states = Entry.Sim!.Data.ModState;
		if (!states.TryGetValue(Entry.Id, out var state)) states[Entry.Id] = state = new(StringComparer.Ordinal);
		state[Key(world, node)] = value;
	}

	private static void Forget(WorldData world, ResourceNodeData node)
	{
		if (Marks is not { } marks) return;
		marks.Remove(Key(world, node));
		if (marks.Count == 0) Entry.Sim!.Data.ModState.Remove(Entry.Id);
	}

	public static bool Protected(WorldData world, int x, int y) => (bool)Excavation.Invoke(null, [world, x, y])!;

	// ---- 置く ----

	/// <summary>置けない理由。置けるなら空</summary>
	public static string Check(WorldData world, int x, int y)
	{
		if (world.Id <= 0 || world.Facility != null || world.DungeonSlot || world.IsMicroverse || world.ResourceNodeGenerationVersion != ResourceNodeRules.GenerationVersion) return Texts.NodeWorld;
		if (world.ResourceNodes.Count >= 4096) return Texts.NodeWorld;
		if (x < 1 || x > world.Width - ResourceNodeRules.Width - 1 || y >= world.Height - ResourceNodeRules.Height - 1) return Texts.NodeEdge;
		if (y < world.SurfaceY + ResourceNodeRules.MinimumUndergroundDepth) return Texts.NodeDepth;
		int right = x + ResourceNodeRules.Width, floor = y + ResourceNodeRules.Height;
		if (world.ResourceNodes.Any(n => x < n.X + ResourceNodeRules.Width && right > n.X && y < n.Y + ResourceNodeRules.Height && floor > n.Y)) return Texts.NodeBlocked;
		if (world.Machines.Any(m => x < m.X + m.W && right > m.X && y < m.Y + m.H && floor > m.Y)) return Texts.NodeBlocked;
		if (world.Decorations.Any(d => ConstructionCatalog.Size(d.Kind) is var (w, h) && x < d.X + w && right > d.X && y < d.Y + h && floor > d.Y)) return Texts.NodeBlocked;
		if ((bool)Bounds.Invoke(null, [world, x, y, ResourceNodeRules.Width, ResourceNodeRules.Height + 1])!) return Texts.NodeBlocked;
		for (int fy = y; fy < floor; fy++)
		{
			for (int fx = x; fx < right; fx++)
			{
				int cell = world.Index(fx, fy);
				if (world.Pipes.Contains(cell) || world.IndustrialFluidDucts.Contains(cell) || world.Rails.ContainsKey(cell) || world.Plants.Contains(cell) || world.ItemPipeBridges.ContainsKey(cell) || world.FluidDuctBridges.ContainsKey(cell)) return Texts.NodeBlocked;
			}
		}
		int scale = world.TerrainScale;
		if (!world.IsTerrainRegionLoaded(x * scale, y * scale, ResourceNodeRules.Width * scale, ResourceNodeRules.Height * scale + 1)) return Texts.NodeBlocked;
		for (int ty = y * scale; ty <= floor * scale; ty++)
		{
			for (int tx = x * scale; tx < right * scale; tx++)
			{
				// 建てたブロックは壊さない。境界・ゲート・巣の足場なども避ける
				if (ty < floor * scale && (world.Tile(tx, ty) == Ground.Built || Protected(world, tx, ty) || MythicRelicRules.At(world, tx, ty) != null)) return Texts.NodeBlocked;
			}
		}
		return "";
	}

	public static string Place(SessionData data, WorldData world, ResourceNodeKind kind, int x, int y)
	{
		string error = Check(world, x, y);
		if (error.Length > 0) return error;
		ResourceNodeData node = new()
		{
			Id = world.ResourceNodes.Select(n => n.Id).DefaultIfEmpty(0).Max() + 1,
			X = x,
			Y = y,
			Kind = kind,
			BaseRateThousandthsPerMinute = 1000,
		};
		// 「空」の間も、検査に通る成分を仮に入れておく
		if (Choices(data, world, kind, all: true).FirstOrDefault() is not { } first) return Texts.NodeWorld;
		first.Apply(node);
		world.ResourceNodes.Add(node);
		if (!ResourceNodeRules.Validate(data))
		{
			world.ResourceNodes.Remove(node);
			return Texts.NodeBlocked;
		}
		int scale = world.TerrainScale;
		for (int ty = y * scale; ty < (y + ResourceNodeRules.Height) * scale; ty++)
		{
			for (int tx = x * scale; tx < (x + ResourceNodeRules.Width) * scale; tx++)
			{
				if (world.Tile(tx, ty) != Ground.Air) world.SetTile(tx, ty, Ground.Air);
			}
		}
		// 足場が無いところは土で埋める
		int floor = (y + ResourceNodeRules.Height) * scale;
		for (int tx = x * scale; tx < (x + ResourceNodeRules.Width) * scale; tx++)
		{
			for (int ty = floor; ty < floor + scale; ty++)
			{
				if (world.Tile(tx, ty) == Ground.Air) world.SetTile(tx, ty, Ground.Soil);
			}
		}
		Mark(world, node, Empty);
		world.Revision++;
		return "";
	}

	// ---- 成分 ----

	public sealed record Choice(Material Material, int ProfileId, int BiomeResourceId)
	{
		public void Apply(ResourceNodeData node)
		{
			node.OutputMaterial = Material;
			node.ProfileId = ProfileId;
			node.BiomeResourceId = BiomeResourceId;
		}
	}

	/// <summary>
	/// 選べる成分。鉱脈は、倉庫にあるか一度でも手に入れた原鉱と、そのディメンションの固体の資源。汚染地では岩石も選べる。
	/// 間欠泉は、ゲームがそのディメンションで認めている流体だけ (種類が少ないので、持っていなくても選べる)
	/// </summary>
	public static List<Choice> Choices(SessionData data, WorldData world, ResourceNodeKind kind, bool all = false)
	{
		List<Choice> result = [];
		bool Known(Material m) => all || world.Stock.Thousandths(m) > 0 || world.AcquiredResourceIds.Contains((int)m) || data.AcquiredResourceIds.Contains((int)m);
		IEnumerable<int> biome = DimensionBiomeRules.AvailableResourceIds(world).Values;
		if (kind == ResourceNodeKind.Geyser)
		{
			int water = IndustrialIdentity.Fluid(1);
			IEnumerable<int> fluids = world.Biome == 0 ? [water] : new[] { water, IndustrialIdentity.Fluid(3), IndustrialIdentity.Fluid(10) }.Concat(biome.Where(id => IndustrialIdentity.IsFluid(id) && id != IndustrialIdentity.Fluid(2) && id != IndustrialIdentity.Fluid(4)));
			result.AddRange(fluids.Distinct().Select(id => new Choice((Material)id, 0, 0)));
			return result;
		}
		ResourceProfile[] ores = [.. data.Profiles.Values.Where(p => p.Ore && p.Valid()).OrderBy(p => p.Id)];
		if (ores.Length == 0) return result;
		result.AddRange(ores.Select(p => new Choice(Catalog.Raw(p.Id), p.Id, 0)).Where(c => Known(c.Material)));
		// 雪は、ゲームが読み込むときに氷へ直すので出さない
		IEnumerable<int> solids = world.Biome == 0 ? [(int)SteamGeneration.CoalMaterial] : biome.Where(id => !IndustrialIdentity.IsFluid(id) && !(world.Biome == 1 && id == DimensionBiomeRules.ResourceId(world, "Snow")));
		result.AddRange(solids.Distinct().Where(id => result.All(c => (int)c.Material != id)).Select(id => new Choice((Material)id, ores[0].Id, id)).Where(c => Known(c.Material)).ToArray());
		// ゲームが岩石の大鉱脈を認めるのは汚染地だけ。「残渣」は精錬で出るもので、鉱脈には無い
		if (world.Biome == (int)DimensionBiome.Contaminated) result.AddRange(data.Profiles.Values.Where(p => !p.Ore && p.SourceProfileId == 0 && p.Valid()).OrderBy(p => p.Id).Select(p => new Choice(Catalog.Raw(p.Id), p.Id, 0)).Where(c => Known(c.Material)));
		return result;
	}

	/// <summary>岩石の大鉱脈は、基礎産出量がほかの 100 倍 (ゲームの決まり。合わないと検査に通らない)</summary>
	private const int RockRate = 100;

	private static bool IsRock(SessionData data, ResourceNodeData node) => node.Kind == ResourceNodeKind.Ore && data.Profiles.TryGetValue(node.ProfileId, out ResourceProfile? profile) && !profile.Ore;

	public static bool HasCollector(WorldData world, ResourceNodeData node) => world.Machines.Any(m => m.ResourceNodeId == node.Id);

	public static bool Choose(SessionData data, WorldData world, ResourceNodeData node, Choice choice)
	{
		if (HasCollector(world, node)) return false;
		Choice before = new(node.OutputMaterial, node.ProfileId, node.BiomeResourceId);
		int rate = node.BaseRateThousandthsPerMinute;
		bool rock = IsRock(data, node);
		choice.Apply(node);
		// 分析施設で上げた分は、成分を変えても残す
		if (rock != IsRock(data, node)) node.BaseRateThousandthsPerMinute = rock ? rate / RockRate : rate * RockRate;
		if (!ResourceNodeRules.Validate(data))
		{
			before.Apply(node);
			node.BaseRateThousandthsPerMinute = rate;
			return false;
		}
		Mark(world, node, Chosen);
		world.Revision++;
		return true;
	}

	// ---- 消す ----

	/// <summary>資源を消す。つながっている採取機・分析施設は、先に撤去しておく (残っていると、セーブデータの検査に通らない)</summary>
	public static bool Remove(WorldData world, ResourceNodeData node)
	{
		if (world.Machines.Any(m => m.ResourceNodeId == node.Id || m.NodeAnalysisNodeId == node.Id)) return false;
		world.ResourceNodes.Remove(node);
		Forget(world, node);
		world.Revision++;
		return true;
	}
}
