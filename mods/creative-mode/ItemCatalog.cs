using Godot;
using TerraMachina;
using TerraMachina.Core;
using Material = TerraMachina.Core.Material;

namespace CreativeMode;

internal sealed record ItemEntry(string Name, string Search, ItemKind Item, Material Material, Texture2D? Icon)
{
	public bool IsMaterial => Material != 0;
}

/// <summary>取り出せるアイテムの一覧</summary>
internal static class ItemCatalog
{
	/// <summary>
	/// 持ち物に入るアイテム (ItemKind) と、倉庫に入る素材 (Material)。
	/// ゲームの列挙・レシピに加え、すべての研究を終えた状態の図鑑 からも集める。
	/// </summary>
	public static List<ItemEntry> Build(TerraMachina.Game game)
	{
		HashSet<ItemKind> items = new();
		List<ItemKind> itemOrder = new();
		HashSet<Material> materials = new();
		List<Material> materialOrder = new();
		void AddItem(ItemKind kind)
		{
			if (kind != ItemKind.None && items.Add(kind))
			{
				itemOrder.Add(kind);
			}
		}
		void AddMaterial(Material material)
		{
			if (material != 0 && materials.Add(material))
			{
				materialOrder.Add(material);
			}
		}
		Try(() => { foreach (ItemKind kind in Enum.GetValues<ItemKind>()) AddItem(kind); });
		Try(() => { foreach (ItemKind kind in Items.CraftableRecipes) AddItem(kind); });
		Try(() => { foreach (ItemKind kind in Items.Recipes) AddItem(kind); });
		Try(() => { foreach (ItemKind kind in Items.OriginalRecipeKinds) AddItem(kind); });
		Try(() => { foreach (Material material in Enum.GetValues<Material>()) AddMaterial(material); });
		Try(() =>
		{
			foreach (CodexPage page in FullCodex().Pages.Values)
			{
				if (page.Target.Kind == CodexIconKind.Item)
				{
					AddItem((ItemKind)page.Target.Value);
				}
				else if (page.Target.Kind == CodexIconKind.Resource)
				{
					AddMaterial((Material)page.Target.Value);
				}
			}
		});

		IReadOnlyDictionary<int, ResourceProfile> profiles = game.Session.Data.Profiles;
		UiIcons.Profiles = profiles;
		List<ItemEntry> result = new();
		HashSet<string> names = new(StringComparer.Ordinal);
		foreach (ItemKind kind in itemOrder)
		{
			try
			{
				if (!Items.IsPortable(kind))
				{
					continue;
				}
				string name = Localization.Text(Items.Name(kind));
				if (string.IsNullOrWhiteSpace(name) || !names.Add("i:" + name))
				{
					continue;
				}
				result.Add(new ItemEntry(name, (name + " " + kind).ToLowerInvariant(), kind, 0, Icon(() => UiIcons.Item(kind))));
			}
			catch (Exception)
			{
				// 名前の取れない内部用の値は一覧に出さない
			}
		}
		foreach (Material material in materialOrder)
		{
			try
			{
				string name = Localization.Text(Catalog.Name(material, profiles));
				if (string.IsNullOrWhiteSpace(name) || !names.Add("m:" + name))
				{
					continue;
				}
				result.Add(new ItemEntry(name, (name + " " + material).ToLowerInvariant(), ItemKind.None, material, Icon(() => UiIcons.Resource(material))));
			}
			catch (Exception)
			{
			}
		}
		return result;
	}

	private static void Try(Action action)
	{
		try
		{
			action();
		}
		catch (Exception error)
		{
			GD.PushWarning("[creative-mode] アイテムの一覧の一部が作れません: " + error.Message);
		}
	}

	private static Texture2D? Icon(Func<Texture2D> get)
	{
		try
		{
			return get();
		}
		catch (Exception)
		{
			return null;
		}
	}

	/// <summary>すべての研究を終えた状態の図鑑</summary>
	private static CodexCatalog FullCodex()
	{
		SessionData data = new();
		ResearchDefinition[] nodes = ResearchRules.CurrentNodes.Concat(ResearchRules.IndustrialNodes).Concat(ResearchRules.ExplorationNodes)
			.Where(node => !ResearchRules.IsRetired(node.Kind)).DistinctBy(node => node.Kind).ToArray();
		data.Technology.CompletedResearch.UnionWith(nodes.Select(node => node.Kind));
		for (int variety = 0; variety < PlantGenetics.Varieties.Length; variety++)
		{
			data.AcquiredResourceIds.Add((int)PlantGenetics.Create(variety, 0));
		}
		return CodexCatalog.Build(data);
	}
}
