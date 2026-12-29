using Strata;
using TerraMachina.Core;

namespace WarehouseSort;

internal enum RawKind { MetalPowder, Ore, CrushedOre, Rock, RockPowder, Residue, Other }

/// <summary>原料 1 種類の分類。Metal は主な金属の番号で、画面の名前から分からないものは 0</summary>
internal readonly record struct Raw(RawKind Kind, int Metal, Origin? Origin)
{
	/// <summary>種類と金属は、ゲームが付ける名前 (OreProfileNames.DisplayName) と同じ決め方にする</summary>
	public static Raw Of(Material material, SessionData data, StrataMap map)
	{
		int id = (int)material;
		if (IndustrialIdentity.IsComponentPowder(id)) return new Raw(RawKind.MetalPowder, IndustrialIdentity.ComponentOriginalId(id), null);
		if (!IndustrialIdentity.TryProfileMaterial(id, out int profileId, out int stage) || !data.Profiles.TryGetValue(profileId, out ResourceProfile? profile)) return new Raw(RawKind.Other, 0, null);
		bool residue = stage == 2 || (stage == 1 && profile.SourceProfileId > 0);
		RawKind kind = residue ? RawKind.Residue : (profile.Ore, stage) switch
		{
			(true, 0) => RawKind.Ore,
			(true, _) => RawKind.CrushedOre,
			(false, 0) => RawKind.Rock,
			_ => RawKind.RockPowder,
		};
		int metal = 0;
		if (profile.Ore)
		{
			int extracted = stage == 2 ? Entry.LegacyExtracted(id, data.Profiles) : 0;
			if (!residue || profile.SourceProfileId > 0 || extracted > 0) OreProfileNames.TryPrimaryComponent(profile, out metal, extracted);
		}
		return new Raw(kind, metal, map.Find(material));
	}
}
