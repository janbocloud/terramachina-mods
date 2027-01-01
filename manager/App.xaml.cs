using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using ModManager.Core;

namespace ModManager
{
	public partial class App : Application
	{
		private const string SingleName = "TerraMachinaModManager";
		private Mutex? single;

		protected override void OnStartup(StartupEventArgs e)
		{
			base.OnStartup(e);
			// 動作を確かめるときだけ使う指定。--mods MOD のフォルダ / --catalog catalog.json と zip のあるフォルダ / --data 記録の場所 / --lang ja か en / --steam Steam のフォルダ (ロゴを読む場所)。--updated は、更新して開き直したときに付く
			var options = new Dictionary<string, string>();
			for (int n = 0; n + 1 < e.Args.Length; n += 2) options[e.Args[n]] = e.Args[n + 1];
			string? Option(string name) => options.TryGetValue(name, out string? value) ? value : null;

			string mods = Option("--mods") ?? Environment.GetEnvironmentVariable("TERRAMACHINA_MODS_DIR") ?? "";
			if (mods.Trim().Length == 0) mods = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Godot", "app_userdata", "TerraMachina", "mods");
			string data = Option("--data") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TerraMachinaModManager");

			// 2 つ同時に動かすと入れ替えがぶつかるので、1 つだけにする
			single = new Mutex(true, SingleName, out bool first);
			if (!first)
			{
				MessageBox.Show(Texts.Japanese ? "MOD 管理ツールは、すでに開いています。" : "The MOD manager is already open.", "TerraMachina MOD Manager");
				Shutdown();
				return;
			}
			string exe = Assembly.GetExecutingAssembly().Location;
			Task.Run(() => SelfUpdate.Clean(exe));
			DispatcherUnhandledException += (_, error) =>
			{
				error.Handled = true;
				MessageBox.Show(error.Exception.Message, "TerraMachina MOD Manager", MessageBoxButton.OK, MessageBoxImage.Error);
			};
			string repository = Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "Repository")?.Value ?? "";
			new MainWindow(mods, data, repository, Option("--catalog"), Option("--lang"), Option("--steam"), exe, () => Restart(exe, options), Option("--updated") != null).Show();
		}

		/// <summary>入れ替えた exe を開く。開けなかったら false</summary>
		private bool Restart(string exe, Dictionary<string, string> options)
		{
			var args = options.Where(o => o.Key != "--updated").SelectMany(o => new[] { o.Key, o.Value }).Concat(new[] { "--updated", "1" });
			// 新しいほうが「すでに開いています」にならないように、先に放す
			single?.Dispose();
			try
			{
				using Process? started = Process.Start(new ProcessStartInfo(exe, SelfUpdate.Arguments(args)) { UseShellExecute = false });
				if (started != null)
				{
					// 画面が出る前に終わったら、ここで例外になるか HasExited になる
					started.WaitForInputIdle(15000);
					if (!started.HasExited) return true;
				}
			}
			catch (Exception error) when (error is Win32Exception or InvalidOperationException)
			{
			}
			single = new Mutex(true, SingleName);
			return false;
		}
	}
}
