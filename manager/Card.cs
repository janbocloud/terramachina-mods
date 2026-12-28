using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using ModManager.Core;

namespace ModManager
{
	/// <summary>一覧の 1 行。配布中の MOD と、入っている MOD を ID で合わせたもの</summary>
	public sealed class Card
	{
		public Card(CatalogMod? source, InstalledMod? mod, IReadOnlyList<InstalledMod> all, bool running)
		{
			Source = source;
			Mod = mod;
			CanChange = !running;
			string name = source != null ? Texts.Pick(source.Name) : "";
			if (name.Length == 0 && mod != null) name = Texts.Pick(mod.Name);
			Title = name.Length > 0 ? name : mod == null ? source!.Id : mod.Id.Length > 0 ? mod.Id : mod.Folder;
			HasUpdate = source != null && mod != null && mod.Problem == null && Manifest.Compare(source.Version, mod.Version) > 0;
			Version = HasUpdate ? Texts.Get("VersionChange", mod!.Version, source!.Version) : mod?.Version ?? source!.Version;
			(string badge, string brush) = mod == null ? ("BadgeNew", "Muted") : mod.Problem != null ? ("BadgeBroken", "Red") : HasUpdate ? ("BadgeUpdate", "Amber") : source == null ? ("BadgeManual", "Muted") : ("BadgeOk", "Teal");
			Badge = Texts.Get(badge);
			BadgeBrush = (Brush)Application.Current.FindResource(brush);
			Description = source != null ? Texts.Pick(source.Description) : mod != null ? Texts.Pick(mod.Description) : "";
			Meta = source == null ? (mod?.Problem == null ? Texts.Get("Unknown") : "") : source.Game.Count > 0 ? Texts.Get("Game", string.Join(", ", source.Game)) : "";
			var warnings = new List<string>();
			if (mod?.Problem != null)
			{
				warnings.Add(Texts.Get(mod.Problem));
			}
			else if (mod != null)
			{
				if (all.Count(m => m.Id == mod.Id) > 1) warnings.Add(Texts.Get("SameId"));
				if (!mod.ManifestEnabled) warnings.Add(Texts.Get("ManifestOff"));
				string[] missing = mod.Dependencies.Where(d => !all.Any(m => m.Id == d && m.Active && m.ManifestEnabled && m.Problem == null)).ToArray();
				if (mod.Active && missing.Length > 0) warnings.Add(Texts.Get("NeedsMod", string.Join(", ", missing)));
			}
			Warning = string.Join("\n", warnings);
		}

		public CatalogMod? Source { get; }
		public InstalledMod? Mod { get; }
		public bool HasUpdate { get; }
		public bool CanChange { get; }
		public string Title { get; }
		public string Version { get; }
		public string Badge { get; }
		public Brush BadgeBrush { get; }
		public string Description { get; }
		public string Meta { get; }
		public string Warning { get; }
		public bool Active => Mod?.Active == true;
		public string SwitchText => Texts.Get(Active ? "On" : "Off");
		public string InstallText => Texts.Get(Mod == null ? "Install" : "Update");
		public string RemoveText => Texts.Get("Remove");
		public string PageText => Texts.Get("Page");
		public string SwitchName => Texts.Get("ActionOf", Texts.Get("On"), Title);
		public string InstallName => Texts.Get("ActionOf", InstallText, Title);
		public string RemoveName => Texts.Get("ActionOf", RemoveText, Title);
		public Visibility DescriptionVisible => Show(Description.Length > 0);
		public Visibility MetaVisible => Show(Meta.Length > 0);
		public Visibility WarningVisible => Show(Warning.Length > 0);
		public Visibility SwitchVisible => Show(Mod != null && Mod.Problem == null);
		public Visibility InstallVisible => Show(Source != null && (Mod == null || HasUpdate));
		public Visibility RemoveVisible => Show(Mod != null);
		public Visibility PageVisible => Show(Source?.Page.Length > 0);

		private static Visibility Show(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
	}
}
