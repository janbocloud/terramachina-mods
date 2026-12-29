using TerraMachina.Core;

namespace Strata;

/// <summary>素材の採れる場所。Layer は 0 が地表の近く、1～10 が浅い順の階層。-1 は階層の分からないもの</summary>
internal readonly record struct Origin(WorldData World, int Layer);

/// <summary>
/// 岩石・鉱石と、それを加工した粉末・残渣が、どのディメンションのどの階層のものかを調べる。
/// ゲームは地表から底までを 10 等分し、1 つの階層に岩石と鉱石を 1 種類ずつ、続きの番号で割り当てる (ProceduralGeology)。
/// 素材の番号からその階層が決まるので、採掘を記録しておかなくても、MOD を入れる前に掘ったものまで分かる
/// </summary>
internal sealed class StrataMap
{
	public const int LayerCount = 10;

	private readonly Dictionary<int, Origin> origins = new();
	private readonly IReadOnlyDictionary<int, ResourceProfile> profiles;

	public StrataMap(SessionData data)
	{
		profiles = data.Profiles;
		WorldData[] worlds = data.Worlds.Where(w => w is { IsMicroverse: false, DungeonSlot: false }).OrderBy(w => w.Deleted).ToArray();
		foreach (WorldData world in worlds) AddLayers(world);
		// 地表の素材の番号は、階層のものと重ならない
		foreach (WorldData world in worlds)
		{
			bool layered = world.IndustrialDepthMaterialProfiles.Count > 0;
			foreach (Material surface in new[] { world.RockMaterial, world.OreMaterial })
			{
				if (IndustrialIdentity.TryProfileMaterial((int)surface, out int id, out _)) origins.TryAdd(id, new Origin(world, layered ? 0 : -1));
			}
		}
	}

	private void AddLayers(WorldData world)
	{
		// 岩石の番号ごとに、いちばん浅い行を見る。階層の境目は切り上げなので、底の行だと次の階層に数えてしまう
		Dictionary<int, int> shallowest = new();
		foreach ((int row, int rock) in world.IndustrialDepthMaterialProfiles)
		{
			if (row < shallowest.GetValueOrDefault(rock, int.MaxValue)) shallowest[rock] = row;
		}
		int scale = Math.Max(1, world.TerrainScale);
		long range = Math.Max(1, world.Height - world.SurfaceY);
		int? first = null;
		foreach ((int rock, int row) in shallowest)
		{
			int layer = Math.Clamp((int)((row - (long)world.SurfaceY * scale) * LayerCount / (range * scale)), 0, LayerCount - 1);
			Add(rock, layer, ore: false);
			Add(rock + 1, layer, ore: true);
			first ??= rock - layer * 2;
			if (first != rock - layer * 2) first = -1;
		}
		// 浅い階層が岩石の始まりより上にあると、行の表に出てこない。番号が規則どおりに並んでいれば、そこから求める
		if (first is not > 0) return;
		for (int layer = 0; layer < LayerCount; layer++)
		{
			Add(first.Value + layer * 2, layer, ore: false);
			Add(first.Value + layer * 2 + 1, layer, ore: true);
		}

		void Add(int id, int layer, bool ore)
		{
			if (profiles.TryGetValue(id, out ResourceProfile? profile) && profile.Ore == ore && profile.SourceProfileId == 0) origins.TryAdd(id, new Origin(world, layer + 1));
		}
	}

	public Origin? Find(Material material)
	{
		if (!IndustrialIdentity.TryProfileMaterial((int)material, out int id, out _)) return null;
		// 成分を分離した残りには新しい番号が付くので、元の番号で調べる
		if (profiles.TryGetValue(id, out ResourceProfile? profile) && profile.SourceProfileId > 0) id = profile.SourceProfileId;
		return origins.TryGetValue(id, out Origin origin) ? origin : null;
	}
}
