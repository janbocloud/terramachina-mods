using System.Reflection;
using TerraMachina.Core;

namespace BlueprintShare;

internal sealed record Prepared(ConstructionBlueprint Blueprint, int Reset);

/// <summary>読み込んだ設計図を、今のワールドで使える形に直して保存する。Godot には触れない</summary>
internal static class Importer
{
	private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

	private static readonly MethodInfo? ValidBlueprint = typeof(ConstructionRules).GetMethods(Members)
		.FirstOrDefault(m => m.Name == "ValidBlueprint" && m.GetParameters() is [{ } a, { } b, ..] && a.ParameterType == typeof(SessionData) && b.ParameterType == typeof(ConstructionBlueprint));
	private static readonly MethodInfo? ValidMachine = typeof(MachineSettings).GetMethods(Members)
		.FirstOrDefault(m => m.Name == "Valid" && m.GetParameters() is [{ } a, ..] && a.ParameterType == typeof(SessionData));
	private static readonly MethodInfo? CleanName = typeof(ConstructionRules).GetMethod("CleanName", Members, new[] { typeof(string), typeof(string) });

	public static void Check()
	{
		if (ValidBlueprint == null || ValidMachine == null || CleanName == null)
		{
			throw new MissingMethodException("ConstructionRules.ValidBlueprint / MachineSettings.Valid / ConstructionRules.CleanName");
		}
	}

	/// <summary>検証まで。セーブは変えない</summary>
	public static Prepared Prepare(SessionData data, Envelope envelope)
	{
		ConstructionBlueprint b = envelope.Blueprint!;
		if (b.MicroverseLayout) throw new ShareException("microverse");
		if (data.Blueprints.Count(x => !x.Temporary) >= ConstructionRules.MaxBlueprints || data.NextBlueprintId >= int.MaxValue - 1) throw new ShareException("full");
		if (b.Machines == null || b.Machines.Any(m => m?.Settings == null) || b.Decorations == null || b.Decorations.Any(d => d == null)) throw new ShareException("invalid");
		if (b.Machines.Count + (b.Pipes?.Count ?? 0) + (b.Rails?.Count ?? 0) + (b.Blocks?.Count ?? 0) + (b.Walls?.Count ?? 0) + b.Decorations.Count == 0) throw new ShareException("invalid");

		bool foreign = envelope.World != Codec.WorldKey(data);
		int reset = 0;
		foreach (BlueprintMachine m in b.Machines)
		{
			bool changed = foreign && DropWorldMaterials(m.Settings);
			if (!Valid(ValidMachine!, m.Settings, data))
			{
				m.Settings = new MachineSettings { Kind = m.Settings.Kind, IndustrialMachineId = m.Settings.IndustrialMachineId, IndustrialLarge = m.Settings.IndustrialLarge };
				changed = true;
			}
			if (changed) reset++;
		}
		foreach (BlueprintDecoration d in b.Decorations)
		{
			if (d.SignIcon != default && ((foreign && d.SignIcon.Id < 0) || !SignRules.ValidSettings(data, d.Kind, d.SignText, d.SignIcon, d.ShowStockQuantity)))
			{
				d.SignIcon = default;
				reset++;
			}
		}
		b.Temporary = false;
		b.Name = (string)CleanName!.Invoke(null, new object?[] { b.Name, "建築図" })!;
		if (!Valid(ValidBlueprint!, null, data, b)) throw new ShareException("invalid");
		return new Prepared(b, reset);
	}

	/// <summary>保存して、そのプレイヤーの選んでいる設計図にする</summary>
	public static ConstructionBlueprint Save(SessionData data, PlayerData player, Prepared prepared)
	{
		ConstructionBlueprint b = prepared.Blueprint;
		b.Id = data.NextBlueprintId++;
		data.Blueprints.Add(b);
		data.BlueprintRevision++;
		player.SelectedBlueprintId = b.Id;
		return b;
	}

	private static bool Valid(MethodInfo method, object? target, params object?[] values)
	{
		object?[] arguments = method.GetParameters().Select((p, i) => i < values.Length ? values[i] : p.DefaultValue).ToArray();
		try
		{
			return (bool)method.Invoke(target, arguments)!;
		}
		catch (TargetInvocationException)
		{
			return false; // null など、ゲームの検証が想定していない値
		}
	}

	/// <summary>鉱石など、ワールドごとに意味の違う素材 (番号が負) を設定から外す。外したら true</summary>
	private static bool DropWorldMaterials(MachineSettings s)
	{
		MachineSettings normal = new();
		bool changed = false;
		Material Keep(Material value, Material fallback)
		{
			if (!Own((int)value)) return value;
			changed = true;
			return fallback;
		}
		s.Selected = Keep(s.Selected, 0);
		s.PressIngot = Keep(s.PressIngot, normal.PressIngot);
		s.StockItem = Keep(s.StockItem, normal.StockItem);
		s.SurplusItem = Keep(s.SurplusItem, normal.SurplusItem);
		s.MatterRecipe = Keep(s.MatterRecipe, normal.MatterRecipe);
		s.MatterFeedstock = Keep(s.MatterFeedstock, normal.MatterFeedstock);
		s.RelayMaterial = Keep(s.RelayMaterial, 0);
		s.IndustrialCultivationSpecimen = Keep(s.IndustrialCultivationSpecimen, 0);
		if (s.MicroverseIcon.Id < 0)
		{
			s.MicroverseIcon = default;
			changed = true;
		}
		changed |= s.InputFilterMaterialIds?.RemoveWhere(Own) > 0;
		changed |= s.InactiveInputFilterMaterialIds?.RemoveWhere(Own) > 0;
		return changed;
	}

	private static bool Own(int material) => material < 0 && !PlantGenetics.IsPlant((Material)material);
}
