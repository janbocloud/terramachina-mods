using System.Reflection;
using System.Runtime.Loader;
using TerraMachina.Core;

namespace ModLoader;

/// <summary>
/// MOD の入口。ここでは Godot の型に触れない。
/// MOD ローダーのコンテキストでは GodotSharp が別のコピーとして読み込まれるため、
/// ゲームと同じ GodotSharp・TerraMachina を使うコンテキストに MOD の本体を読み込んで、「(本体の名前).Entry」の Start を呼ぶ。
/// 本体は、同じフォルダにただ 1 つある「(本体の名前).deps.json」で見つける。
///
/// 入口を本体と別の DLL にしているのは、本体が 2 回読み込まれないようにするため。
/// 2 つの MOD が同じ関数を Harmony でパッチすると、あとの Harmony は、先の MOD のパッチを「DLL の識別子と関数の番号」で探し直す。
/// 本体が 2 回読み込まれていると、使っていないほうのコピーにつながり、static の値が空のまま動いてしまう。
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
		const string Suffix = ".deps.json";
		string folder = Path.GetDirectoryName(typeof(Boot).Assembly.Location)!;
		string name = Path.GetFileName(Directory.GetFiles(folder, "*" + Suffix).Single())[..^Suffix.Length];
		Assembly host = typeof(IModEntryPoint).Assembly;
		Assembly godot = typeof(TerraMachina.Game).BaseType!.Assembly;
		string path = Path.Combine(folder, name + ".dll");
		Assembly mod = new SharedContext(path, host, godot).LoadFromAssemblyPath(path);
		mod.GetType(name + ".Entry", throwOnError: true)!
			.GetMethod("Start", BindingFlags.Public | BindingFlags.Static)!
			.Invoke(null, [context]);
	}
}
