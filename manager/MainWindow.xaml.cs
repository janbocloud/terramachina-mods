using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;
using ModManager.Core;

namespace ModManager
{
	public partial class MainWindow : Window
	{
		internal const string SteamId = "5339480";
		private const string SteamLink = "steam://rungameid/" + SteamId, AuthorPage = "https://janbocloud.com/";
		private readonly ModStore store;
		private readonly Source source;
		private readonly string languageFile, skipFile, exe;
		private readonly Func<bool> restart;
		private Catalog? catalog;
		private Func<string> footer = () => "";
		private Func<string>? notice;
		private string noticeBrush = "Teal";
		private bool busy, running, updateFailed;
		private string reportTarget = "";
		private List<InstalledMod> reportMods = new List<InstalledMod>();
		private TaskCompletionSource<bool>? answer;

		public MainWindow(string mods, string data, string repository, string? catalogFolder, string? language, string? steam, string exe, Func<bool> restart, bool updated)
		{
			this.exe = exe;
			this.restart = restart;
			skipFile = Path.Combine(data, "skipped-manager.txt");
			if (updated) Say("Teal", () => Texts.Get("DoneManager", ManagerVersion()));
			languageFile = Path.Combine(data, "language.txt");
			language ??= Try(() => File.Exists(languageFile) ? File.ReadAllText(languageFile).Trim() : null);
			Texts.Use(language);
			InitializeComponent();
			// ここで選んでも PickLanguage は何もしない (メニューを開いているときだけ記録する)
			(language == "ja" ? LanguageJa : language == "en" ? LanguageEn : LanguageAuto).IsChecked = true;
			Logo.Source = SteamLogo.Load(steam);
			bool logo = Logo.Source != null;
			Logo.Visibility = logo ? Visibility.Visible : Visibility.Collapsed;
			Heading.Visibility = logo ? Visibility.Collapsed : Visibility.Visible;
			store = new ModStore(mods, GameRunning, path => FileSystem.DeleteDirectory(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin));
			source = new Source(repository, Path.Combine(data, "catalog.json"), catalogFolder);
			running = GameRunning();
			catalog = source.Cached();
			YesButton.Click += (_, _) => answer?.TrySetResult(true);
			NoButton.Click += (_, _) => answer?.TrySetResult(false);
			DragOver += (_, e) => { e.Effects = !busy && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
			Drop += DropZip;
			Loaded += async (_, _) =>
			{
				await Run(null, () => { store.Recover(); return ""; });
				bool loaded = await Reload(false);
				// ほかの操作やお知らせの途中では聞かない (ボタンは出る)
				if (loaded && !busy && notice == null && OfferManager()) Work(UpdateManager);
			};
			var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
			timer.Tick += (_, _) =>
			{
				bool now = GameRunning();
				if (now == running) return;
				running = now;
				if (!busy) Render();
			};
			timer.Start();
			Render();
		}

		private static bool GameRunning()
		{
			Process[] found = Process.GetProcesses();
			bool on = found.Any(p => p.ProcessName.Equals("TerraMachina", StringComparison.OrdinalIgnoreCase) || p.ProcessName.Equals("TerraMachina.console", StringComparison.OrdinalIgnoreCase));
			foreach (Process p in found) p.Dispose();
			return on;
		}

		protected override void OnClosing(CancelEventArgs e)
		{
			// 入れ替えの途中では閉じない
			if (busy && answer == null) e.Cancel = true;
			base.OnClosing(e);
		}

		/* ---- 表示 ---- */

		private void Render()
		{
			Heading.Text = Title = Texts.Get("Heading");
			Subheading.Text = Texts.Get(Logo.Source != null ? "SubheadingLogo" : "Subheading");
			System.Windows.Automation.AutomationProperties.SetName(Logo, Texts.Get("Heading"));
			MenuButton.Content = MenuTitle.Text = Texts.Get("Menu");
			PlayButton.Content = Texts.Get("Play");
			PlayButton.IsEnabled = !running;
			RefreshButton.Content = Texts.Get("Refresh");
			AddButton.Content = Texts.Get("Add");
			AddButton.IsEnabled = !running;
			FolderButton.Content = Texts.Get("Folder");
			Footer.Text = footer();
			bool update = NewManager();
			VersionText.Text = "v" + ManagerVersion();
			ManagerButton.Visibility = update ? Visibility.Visible : Visibility.Collapsed;
			if (update) ManagerButton.Content = Texts.Get(CanUpdateManager() ? "UpdateManager" : "GetManager", catalog!.ManagerVersion);

			string text = running ? Texts.Get("Running") : notice?.Invoke() ?? "";
			Notice.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
			NoticeText.Text = text;
			Notice.BorderBrush = (Brush)FindResource(running ? "Amber" : noticeBrush);

			List<InstalledMod> mods = Try(store.List) ?? new List<InstalledMod>();
			var cards = (catalog?.Mods ?? new List<CatalogMod>()).SelectMany(c =>
			{
				var own = mods.Where(m => m.Id == c.Id).ToList();
				return own.Count > 0 ? own.Select(m => new Card(c, m, mods, running)) : new[] { new Card(c, null, mods, running) };
			}).ToList();
			cards.AddRange(mods.Where(m => catalog?.Mods.Any(c => c.Id == m.Id) != true).Select(m => new Card(null, m, mods, running)));
			Cards.ItemsSource = cards;
			Empty.Text = Texts.Get("Empty");
			Empty.Visibility = cards.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
		}

		private void RenderMenu()
		{
			BackButton.Content = Texts.Get("Back");
			SettingsTab.Content = Texts.Get("Settings");
			HelpTab.Content = Texts.Get("HelpTitle");
			ReportTab.Content = Texts.Get("ReportTitle");
			LinkTab.Content = Texts.Get("LinkTitle");
			CreditTab.Content = Texts.Get("CreditTitle");
			PanelTitle.Text = (string)MenuTabs.Children.OfType<RadioButton>().First(t => t.IsChecked == true).Content;

			LanguageTitle.Text = Texts.Get("LanguageTitle");
			LanguageAuto.Content = Texts.Get("LanguageAuto");
			HelpPanel.ItemsSource = new[] { "HelpInstall", "HelpSwitch", "HelpRemove", "HelpZip", "HelpGame", "HelpMulti" }.Select(k => new KeyValuePair<string, string>(Texts.Get(k + "Name"), Texts.Get(k))).ToList();
			RenderReport();
			WikiButton.Content = Texts.Get("Wiki");
			WikiText.Text = Texts.Get("WikiText");
			SourceButton.Content = Texts.Get("Source");
			SourceButton.Visibility = source.Page.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
			CreditText.Text = Texts.Get("Credit", ManagerVersion());
		}

		// 選べるのは、この管理ツールと、配布の一覧にあって入っている MOD だけ (ほかの人の MOD の報告は受けられないため)
		private void RenderReport()
		{
			// 公開先が決まっていないビルドには、報告先もない
			ReportTab.Visibility = source.Page.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
			ReportText.Text = Texts.Get("ReportText");
			ReportTargetTitle.Text = Texts.Get("ReportTarget");
			ReportInfoTitle.Text = Texts.Get("ReportInfo");
			ReportButton.Content = Texts.Get("ReportOpen");
			IssuesButton.Content = Texts.Get("ReportList");
			ReportNote.Text = Texts.Get("ReportNote");

			reportMods = Try(store.List) ?? new List<InstalledMod>();
			var targets = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(Texts.Get("Heading"), "manager " + ManagerVersion()) };
			foreach (CatalogMod mod in catalog?.Mods ?? new List<CatalogMod>())
			{
				InstalledMod? own = reportMods.FirstOrDefault(m => m.Id == mod.Id);
				if (own != null) targets.Add(new KeyValuePair<string, string>(Texts.Pick(mod.Name), mod.Folder + " " + own.Version));
			}
			if (targets.All(t => t.Value != reportTarget)) reportTarget = targets[0].Value;
			ReportTargets.Children.Clear();
			foreach (KeyValuePair<string, string> target in targets)
			{
				var choice = new RadioButton { Style = (Style)FindResource("Choice"), GroupName = "Report", Content = target.Key, IsChecked = target.Value == reportTarget };
				choice.Checked += (_, _) => reportTarget = target.Value;
				ReportTargets.Children.Add(choice);
			}
			ReportInfo.Text = string.Join("\n", Report.Lines(ManagerVersion(), reportMods, Texts.Get));
		}

		private static string ManagerVersion() => Assembly.GetExecutingAssembly().GetName().Version.ToString(3);

		private void Say(string brush, Func<string>? text)
		{
			noticeBrush = brush;
			notice = text;
		}

		private static T? Try<T>(Func<T?> read) where T : class
		{
			try
			{
				return read();
			}
			catch (Exception error) when (error is IOException or UnauthorizedAccessException)
			{
				return null;
			}
		}

		private async Task<bool> Ask(string title, string text, string yes)
		{
			ShowOverlay(title, text);
			Progress.Visibility = Visibility.Collapsed;
			AskButtons.Visibility = Visibility.Visible;
			YesButton.Content = yes;
			NoButton.Content = Texts.Get("Cancel");
			// 押し間違えで進まないように、はじめは「キャンセル」を選んでおく
			NoButton.Focus();
			answer = new TaskCompletionSource<bool>();
			try
			{
				return await answer.Task;
			}
			finally
			{
				answer = null;
				HideOverlay();
			}
		}

		private void ShowOverlay(string title, string text)
		{
			AskTitle.Text = title;
			AskText.Text = text;
			AskText.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
			Overlay.Visibility = Visibility.Visible;
			Page.IsEnabled = false;
		}

		private void HideOverlay()
		{
			Overlay.Visibility = Visibility.Collapsed;
			Page.IsEnabled = true;
		}

		/// <summary>時間のかかる作業を、画面を止めずに行う。失敗したら理由を出して null を返す</summary>
		private async Task<T?> Run<T>(Func<string>? title, Func<T> work, Action<ModException>? failed = null) where T : class
		{
			if (title != null)
			{
				ShowOverlay(title(), "");
				AskButtons.Visibility = Visibility.Collapsed;
				Progress.Visibility = Visibility.Visible;
				Progress.IsIndeterminate = true;
			}
			try
			{
				return await Task.Run(work);
			}
			catch (ModException error)
			{
				failed?.Invoke(error);
				Say("Red", () => Texts.Get(error));
			}
			catch (Exception error) when (error is IOException or UnauthorizedAccessException)
			{
				Say("Red", () => Texts.Get("FileError", error.Message));
			}
			finally
			{
				if (title != null) HideOverlay();
			}
			return null;
		}

		// 1 つずつ行う。終わったら表示し直す
		private async void Work(Func<Task> work)
		{
			if (busy) return;
			busy = true;
			try
			{
				Say("Teal", null);
				await work();
			}
			finally
			{
				busy = false;
				running = GameRunning();
				Render();
			}
		}

		/* ---- 操作 ---- */

		private async Task<bool> Reload(bool asked)
		{
			footer = () => Texts.Get("Loading");
			Footer.Text = footer();
			RefreshButton.IsEnabled = false;
			bool loaded = false;
			try
			{
				catalog = await source.Load();
				string time = DateTime.Now.ToString("HH:mm");
				footer = () => Texts.Get("Loaded", time);
				loaded = true;
			}
			catch (Exception error) when (error is ModException or IOException or UnauthorizedAccessException)
			{
				var reason = error as ModException ?? new ModException("FileError", error.Message);
				footer = () => catalog != null ? Texts.Get("OldList") : "";
				if (asked || notice == null) Say(reason.Reason == "NoSource" ? "Amber" : "Red", () => Texts.Get(reason));
			}
			RefreshButton.IsEnabled = true;
			if (!busy) Render();
			return loaded;
		}

		private void Check(object sender, RoutedEventArgs e) => Work(async () =>
		{
			if (await Reload(true) && OfferManager()) await UpdateManager();
		});

		/* ---- 管理ツールの更新 ---- */

		private bool NewManager() => catalog != null && catalog.ManagerVersion.Length > 0 && Manifest.Compare(catalog.ManagerVersion, ManagerVersion()) > 0;

		// 入れ替えられなかったときは、配布ページを開くボタンに戻す
		private bool CanUpdateManager() => catalog!.ManagerUrl.Length > 0 && !updateFailed;

		// 一度キャンセルした版は、自動では聞かない
		private bool OfferManager() => NewManager() && CanUpdateManager() && Try(() => File.Exists(skipFile) ? File.ReadAllText(skipFile).Trim() : null) != catalog!.ManagerVersion;

		private async Task UpdateManager()
		{
			string version = catalog!.ManagerVersion, url = catalog.ManagerUrl, sha256 = catalog.ManagerSha256;
			if (!await Ask(Texts.Get("AskManager", version), Texts.Get("AskManagerText", ManagerVersion()), Texts.Get("Update")))
			{
				Try(() =>
				{
					Directory.CreateDirectory(Path.GetDirectoryName(skipFile)!);
					File.WriteAllText(skipFile, version);
					return "";
				});
				return;
			}
			var progress = new Progress<double>(value =>
			{
				Progress.IsIndeterminate = false;
				Progress.Value = value;
			});
			string? done = await Run(() => Texts.Get("Downloading", Texts.Get("ManagerName")), () =>
			{
				string file = SelfUpdate.NewFile(exe);
				try
				{
					source.Download(url, sha256, file, progress).GetAwaiter().GetResult();
					// 版の違う exe に入れ替えると、開くたびに更新を聞いてしまう
					if (AssemblyName.GetAssemblyName(file).Version.ToString(3) != version) throw new ModException("BadHash");
					SelfUpdate.Swap(exe);
					if (restart()) return "";
					SelfUpdate.Undo(exe);
					throw new ModException("UpdateError", "");
				}
				catch (Exception error) when (error is IOException or UnauthorizedAccessException or BadImageFormatException)
				{
					throw new ModException("UpdateError", "\n" + error.Message);
				}
				catch (ModException error) when (error.Reason != "UpdateError")
				{
					if (File.Exists(file)) File.Delete(file);
					throw;
				}
			}, error => updateFailed = error.Reason == "UpdateError");
			if (done != null) Application.Current.Shutdown();
		}

		private static Card CardOf(object sender) => (Card)((FrameworkElement)sender).DataContext;

		private void Install(object sender, RoutedEventArgs e)
		{
			Card card = CardOf(sender);
			CatalogMod mod = card.Source!;
			Work(async () =>
			{
				string file = Path.Combine(Path.GetTempPath(), "tm-mod-" + Guid.NewGuid().ToString("N") + ".zip");
				var progress = new Progress<double>(value =>
				{
					Progress.IsIndeterminate = false;
					Progress.Value = value;
				});
				string? done = await Run(() => Texts.Get("Downloading", card.Title), () =>
				{
					try
					{
						if (GameRunning()) throw new ModException("GameRunning");
						source.Download(mod.Url, mod.Sha256, file, progress).GetAwaiter().GetResult();
						using ModStore.Staged staged = store.Stage(file, mod.Folder);
						// 一覧と違う MOD が入った zip は入れない
						if (staged.Manifest.Id != mod.Id || staged.Manifest.Version != mod.Version) throw new ModException("BadHash");
						store.Install(staged);
						return "";
					}
					finally
					{
						if (File.Exists(file)) File.Delete(file);
					}
				});
				if (done != null) Say("Teal", () => Texts.Get(card.Mod == null ? "DoneInstall" : "DoneUpdate", Texts.Pick(mod.Name), mod.Version));
			});
		}

		private void AddZip(object sender, RoutedEventArgs e)
		{
			var dialog = new Microsoft.Win32.OpenFileDialog { Title = Texts.Get("PickZip"), Filter = "zip (*.zip)|*.zip" };
			if (dialog.ShowDialog(this) == true) AddFile(dialog.FileName);
		}

		private void DropZip(object sender, DragEventArgs e)
		{
			if (busy || !(e.Data.GetData(DataFormats.FileDrop) is string[] files)) return;
			ShowMenu(false);
			if (files.Length != 1 || !files[0].EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
			{
				Say("Red", () => Texts.Get("OneZip"));
				Render();
				return;
			}
			// ドラッグ元 (エクスプローラー) を待たせないように、受け取ってから始める
			Dispatcher.BeginInvoke(new Action(() => AddFile(files[0])));
		}

		private void AddFile(string file) => Work(async () =>
		{
			ModStore.Staged? staged = await Run(() => Texts.Get("Checking"), () => GameRunning() ? throw new ModException("GameRunning") : store.Stage(file));
			if (staged == null) return;
			try
			{
				InstalledMod? now = Try(store.List)?.FirstOrDefault(m => m.Id == staged.Manifest.Id);
				string text = Texts.Get("AskManualText") + (now != null ? Texts.Get("AskReplace", now.Version) : "");
				if (!await Ask(Texts.Get("AskManual", staged.Manifest.Id, staged.Manifest.Version), text, Texts.Get("Add0"))) return;
				string? done = await Run(() => Texts.Get("Working"), () => { store.Install(staged); return ""; });
				if (done != null) Say("Teal", () => Texts.Get("DoneInstall", staged.Manifest.Id, staged.Manifest.Version));
			}
			finally
			{
				await Task.Run(staged.Dispose);
			}
		});

		private void Toggle(object sender, RoutedEventArgs e)
		{
			// 表示しただけのとき (スイッチの向きが今の状態と同じ) は何もしない。Click だと、読み上げソフトなどからの操作で動かない
			if (((FrameworkElement)sender).DataContext is not Card card || ((System.Windows.Controls.CheckBox)sender).IsChecked == card.Active) return;
			bool on = !card.Active;
			Work(async () =>
			{
				if (!on && !await Confirm(card, "AskOff", "Off")) return;
				string? done = await Run(() => Texts.Get("Working"), () => { store.SetActive(card.Mod!, on); return ""; });
				if (done != null) Say("Teal", () => Texts.Get(on ? "DoneOn" : "DoneOff", card.Title));
			});
		}

		private void Remove(object sender, RoutedEventArgs e)
		{
			Card card = CardOf(sender);
			Work(async () =>
			{
				if (!await Confirm(card, "AskRemove", "Remove")) return;
				string? done = await Run(() => Texts.Get("Working"), () => { store.Remove(card.Mod!); return ""; });
				if (done != null) Say("Teal", () => Texts.Get("DoneRemove", card.Title));
			});
		}

		// なくなるとセーブに影響する MOD と、ほかの MOD が必要とする MOD は、無効にする前にも確かめる。削除は必ず確かめる
		private async Task<bool> Confirm(Card card, string title, string yes)
		{
			bool remove = yes == "Remove";
			var needs = card.Active && card.Mod!.Id.Length > 0 ? (Try(store.List) ?? new List<InstalledMod>()).Where(m => m.Active && m.Dependencies.Contains(card.Mod.Id)).Select(m => m.Id).ToArray() : Array.Empty<string>();
			bool safe = card.Source?.SaveSafe == true || card.Mod!.Problem != null;
			if (!remove && safe && needs.Length == 0) return true;
			var lines = new List<string>();
			if (card.Mod!.Problem == null) lines.Add(Texts.Get(safe ? "SaveSafe" : "SaveRisk"));
			if (remove) lines.Add(Texts.Get("Recycle"));
			return await Ask(Texts.Get(title, card.Title), string.Join("\n", lines) + (needs.Length > 0 ? Texts.Get("NeededBy", string.Join(", ", needs)) : ""), Texts.Get(remove ? "Remove" : "TurnOff"));
		}

		private void ShowMenu(bool on)
		{
			MenuPage.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
			Page.Visibility = on ? Visibility.Hidden : Visibility.Visible;
		}

		private void OpenMenu(object sender, RoutedEventArgs e)
		{
			SettingsTab.IsChecked = true;
			RenderMenu();
			ShowMenu(true);
			SettingsTab.Focus();
		}

		private void CloseMenu(object sender, RoutedEventArgs e)
		{
			ShowMenu(false);
			MenuButton.Focus();
		}

		private void PickTab(object sender, RoutedEventArgs e)
		{
			// 画面を組み立てている間は、右の中身がまだない
			if (!IsInitialized) return;
			var tab = (RadioButton)sender;
			foreach (FrameworkElement panel in MenuPanels.Children.OfType<FrameworkElement>().Where(p => p != PanelTitle)) panel.Visibility = panel == tab.Tag ? Visibility.Visible : Visibility.Collapsed;
			PanelTitle.Text = (string)tab.Content;
			MenuScroll.ScrollToTop();
		}

		private void PickLanguage(object sender, RoutedEventArgs e)
		{
			if (MenuPage.Visibility != Visibility.Visible) return;
			string language = (string)((FrameworkElement)sender).Tag;
			Texts.Use(language);
			Try(() =>
			{
				Directory.CreateDirectory(Path.GetDirectoryName(languageFile)!);
				File.WriteAllText(languageFile, language);
				return "";
			});
			Render();
			RenderMenu();
		}

		private void OpenWiki(object sender, RoutedEventArgs e) => Open(Wiki.Top(Texts.Japanese));

		private void OpenSource(object sender, RoutedEventArgs e) => Open(source.Page);

		// 送信はしない。書き込んだ状態の画面をブラウザーで開き、送るかどうかは利用者が決める
		private void OpenReport(object sender, RoutedEventArgs e) => Open(Report.Url(source.Page, reportTarget, ManagerVersion(), reportMods, Texts.Get));

		private void OpenIssues(object sender, RoutedEventArgs e) => Open(source.Page + "/issues");

		private void OpenAuthor(object sender, RoutedEventArgs e) => Open(AuthorPage);

		private void OpenFolder(object sender, RoutedEventArgs e) => Work(async () =>
		{
			await Run(null, () => Directory.CreateDirectory(store.Mods));
			if (Directory.Exists(store.Mods)) Open(store.Mods);
		});

		private void OpenPage(object sender, RoutedEventArgs e) => Open(Wiki.ModPage(CardOf(sender).Source!.Folder, Texts.Japanese));

		private void OpenManager(object sender, RoutedEventArgs e)
		{
			if (CanUpdateManager()) Work(UpdateManager);
			else Open(catalog!.ManagerPage);
		}

		private void Play(object sender, RoutedEventArgs e)
		{
			if (!SteamInstalled())
			{
				Say("Red", () => Texts.Get("PlayError"));
				Render();
				return;
			}
			if (!Open(SteamLink)) return;
			Say("Teal", null);
			Render();
		}

		// Steam がないとき、Windows は steam:// を開いてもエラーを返さない。先に、登録されている steam.exe があるか確かめる
		private static bool SteamInstalled()
		{
			using RegistryKey? key = Registry.ClassesRoot.OpenSubKey(@"steam\Shell\Open\Command");
			string[] parts = (key?.GetValue(null) as string ?? "").Split('"');
			return parts.Length > 1 && File.Exists(parts[1]);
		}

		private bool Open(string target)
		{
			try
			{
				Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
				return true;
			}
			catch (Exception error) when (error is Win32Exception or FileNotFoundException)
			{
				Say("Red", () => Texts.Get("OpenError", error.Message));
				Render();
				return false;
			}
		}
	}
}
