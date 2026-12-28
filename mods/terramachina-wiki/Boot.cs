using System.Reflection;
using System.Runtime.Loader;
using TerraMachina.Core;

namespace TerraMachinaWiki;

/// <summary>
/// MOD の入口。ここでは Godot の型に触れない。
/// MOD ローダーのコンテキストでは GodotSharp が別のコピーとして読み込まれるため、
/// ゲームと同じ GodotSharp・TerraMachina を使うコンテキストに、自分を読み込み直してから始める。
/// </summary>
public sealed class Boot : IModEntryPoint
{
	private sealed class SharedContext(string entry, Assembly host, Assembly godot) : AssemblyLoadContext(isCollectible: false)
	{
		private readonly AssemblyDependencyResolver resolver = new(entry);

		protected override Assembly? Load(AssemblyName name)
		{
			if (name.Name == host.GetName().Name) return host;
			if (name.Name == godot.GetName().Name) return godot;
			string? path = resolver.ResolveAssemblyToPath(name);
			if (path != null) return LoadFromAssemblyPath(path);
			// System.Text.Json なども、ゲームが使っているものと同じにする (別のコピーになると、ゲームの関数・値の型が合わない)
			try
			{
				return GetLoadContext(host)?.LoadFromAssemblyName(name);
			}
			catch (FileNotFoundException)
			{
				return null;
			}
		}
	}

	public void Initialize(ModContext context)
	{
		Assembly host = typeof(IModEntryPoint).Assembly;
		Assembly godot = typeof(TerraMachina.Game).BaseType!.Assembly;
		string path = typeof(Boot).Assembly.Location;
		Assembly mod = new SharedContext(path, host, godot).LoadFromAssemblyPath(path);
		mod.GetType("TerraMachinaWiki.WikiMod", throwOnError: true)!
			.GetMethod("Start", BindingFlags.Public | BindingFlags.Static)!
			.Invoke(null, new object[] { context });
	}
}
