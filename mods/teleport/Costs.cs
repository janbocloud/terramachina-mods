using Godot;
using TerraMachina.Core;

namespace Teleport;

/// <summary>
/// 消費電力。ディメンションの蓄電容量に対する割合 (%) で、画面とマップで別々に決める。
/// セーブの外 (user://teleport.cfg) に保存する
/// </summary>
internal static class Costs
{
	public const int ScreenDefault = 50, MapDefault = 90;
	private const string File = "user://teleport.cfg", Section = "power";

	public static int Screen { get; private set; } = ScreenDefault;
	public static int Map { get; private set; } = MapDefault;

	public static int Percent(bool map) => map ? Map : Screen;

	public static void Load()
	{
		using ConfigFile config = new();
		if (config.Load(File) != Error.Ok) return;
		Screen = Read(config, "screen", ScreenDefault);
		Map = Read(config, "map", MapDefault);
	}

	private static int Read(ConfigFile config, string key, int standard)
	{
		Variant value = config.GetValue(Section, key, standard);
		return value.VariantType is Variant.Type.Int or Variant.Type.Float ? Math.Clamp(value.AsInt32(), 0, 100) : standard;
	}

	/// <summary>保存できなければ false。値は、ゲームを終えるまでは変わる</summary>
	public static bool Set(bool map, int percent)
	{
		if (map) Map = percent;
		else Screen = percent;
		using ConfigFile config = new();
		config.SetValue(Section, "screen", Screen);
		config.SetValue(Section, "map", Map);
		return config.Save(File) == Error.Ok;
	}

	public static double Energy(WorldData world, int percent) => Math.Max(0f, world.Capacity) * (percent / 100.0);

	/// <summary>電力を引く。ゲームの電力の統計にも、消費として数える</summary>
	public static void Spend(WorldData world, double energy)
	{
		if (energy <= 0.0) return;
		world.Energy = (float)Math.Max(0.0, world.Energy - energy);
		PowerStatisticsRules.RecordConsumption(world, energy);
	}
}
