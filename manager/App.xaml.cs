using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;

namespace ModManager
{
	public partial class App : Application
	{
		private Mutex? single;

		protected override void OnStartup(StartupEventArgs e)
		{
			base.OnStartup(e);
			// 動作を確かめるときだけ使う指定。--mods MOD のフォルダ / --catalog catalog.json と zip のあるフォルダ / --data 記録の場所 / --lang ja か en / --steam Steam のフォルダ (ロゴを読む場所)
			var options = new Dictionary<string, string>();
			for (int n = 0; n + 1 < e.Args.Length; n += 2) options[e.Args[n]] = e.Args[n + 1];
			string? Option(string name) => options.TryGetValue(name, out string? value) ? value : null;

			string mods = Option("--mods") ?? Environment.GetEnvironmentVariable("TERRAMACHINA_MODS_DIR") ?? "";
			if (mods.Trim().Length == 0) mods = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Godot", "app_userdata", "TerraMachina", "mods");
			string data = Option("--data") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TerraMachinaModManager");

			// 2 つ同時に動かすと入れ替えがぶつかるので、1 つだけにする
			single = new Mutex(true, "TerraMachinaModManager", out bool first);
			if (!first)
			{
				MessageBox.Show(Texts.Japanese ? "MOD 管理ツールは、すでに開いています。" : "The MOD manager is already open.", "TerraMachina MOD Manager");
				Shutdown();
				return;
			}
			DispatcherUnhandledException += (_, error) =>
			{
				error.Handled = true;
				MessageBox.Show(error.Exception.Message, "TerraMachina MOD Manager", MessageBoxButton.OK, MessageBoxImage.Error);
			};
			string repository = Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "Repository")?.Value ?? "";
			new MainWindow(mods, data, repository, Option("--catalog"), Option("--lang"), Option("--steam")).Show();
		}
	}
}
