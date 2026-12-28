using Godot;
using TerraMachina;
using TerraMachina.Core;
using Material = TerraMachina.Core.Material;

namespace TerraMachinaWiki;

/// <summary>お気に入りの星。右クリックで書き出し対象にし、対象の星を青くする</summary>
internal static class StarUi
{
	private const string Group = "terramachina_wiki_star";
	private const string PlantMeta = "terramachina_wiki_plant";
	private const string BlueMeta = "terramachina_wiki_blue";
	private static readonly Color Gold = new("d4b580");
	private static readonly Color Blue = new("4db8ff");
	private static readonly string[] Others = ["font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color"];

	public static void Attach(TerraMachina.Game game, Button star, Material plant, Action? changed)
	{
		star.AddToGroup(Group);
		star.SetMeta(PlantMeta, (int)plant);
		star.GuiInput += input =>
		{
			if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Right } mouse) return;
			star.AcceptEvent();
			if (mouse.Pressed) WikiMod.Try("select", () => Select(game, plant, changed));
		};
		// ゲームが左クリックの処理を終えたあとに塗り直す
		star.Pressed += () => WikiMod.Try("star", () => PaintAll(game));
		Paint(game, star, plant);
	}

	public static void Paint(TerraMachina.Game game, Button star, Material plant)
	{
		bool favorite = IsFavorite(game, plant);
		bool target = favorite && IsTarget(game, plant);
		star.TooltipText = Texts.StarTip(favorite, target);
		if (star.HasMeta(BlueMeta) == target) return;
		star.AddThemeColorOverride("font_color", target ? Blue : Gold);
		foreach (string color in Others)
		{
			if (target) star.AddThemeColorOverride(color, Blue);
			else star.RemoveThemeColorOverride(color);
		}
		if (target) star.SetMeta(BlueMeta, true);
		else star.RemoveMeta(BlueMeta);
	}

	private static void PaintAll(TerraMachina.Game game)
	{
		foreach (Button star in game.GetTree().GetNodesInGroup(Group).OfType<Button>())
		{
			if (star.IsQueuedForDeletion()) continue;
			Material plant = (Material)star.GetMeta(PlantMeta).AsInt32();
			bool favorite = IsFavorite(game, plant);
			star.Text = favorite ? "★" : "☆";
			star.SetPressedNoSignal(favorite);
			Paint(game, star, plant);
		}
	}

	private static void Select(TerraMachina.Game game, Material plant, Action? changed)
	{
		SessionData data = game.Session.Data;
		if (WorldOf(game, plant) is not { } world) return;
		int variety = PlantGenetics.Variety(plant);
		string name = Localization.Text(PlantGenetics.Varieties[variety].Name);
		PlantTarget next = PlantTarget.From(world, plant, Localization.WorldName(world));
		PlantTarget? now = Current(game, variety);
		game.Sounds.Play("click");
		if (now == null) Set();
		else if (now.Same(data, next)) Finish(PlantTargets.Remove(data.WorldId, variety));
		else SwitchDialog.Show(game, name, now, next, () =>
		{
			// 確認の間にセーブが変わっていたら何もしない
			if (game.Session.Running && game.Session.Data.WorldId == data.WorldId) Set();
		});

		void Set()
		{
			// 先にお気に入りへ入れる (お気に入りでない個体は対象にできない)
			Finish((IsFavorite(game, plant) || game.Settings.PlantFavorites.SetFavorite(data.WorldId, next.Plant, true)) && PlantTargets.Set(data.WorldId, next));
		}

		// 設定・解除は星の色で分かるので、知らせるのは失敗だけ (倉庫などの大きい画面では、通知は隠れて閉じたあとに出る)
		void Finish(bool saved)
		{
			if (!saved) game.Ui.ShowNotice(Texts.SaveFailed);
			PaintAll(game);
			changed?.Invoke();
		}
	}

	/// <summary>品種の書き出し対象。MOD を外している間にお気に入りから外した個体は、ここで対象からも外す</summary>
	public static PlantTarget? Current(TerraMachina.Game game, int variety)
	{
		string save = game.Session.Data.WorldId;
		PlantTarget? target = PlantTargets.Get(save, variety);
		if (target == null || IsFavorite(game, target.Plant)) return target;
		PlantTargets.Remove(save, variety);
		return null;
	}

	private static bool IsTarget(TerraMachina.Game game, Material plant)
	{
		PlantTarget? target = Current(game, PlantGenetics.Variety(plant));
		if (target == null || target.Plant != PlantResearchRules.IndividualIdentity(plant)) return false;
		return WorldOf(game, plant) is { } world && target.Same(game.Session.Data, PlantTarget.From(world, plant, ""));
	}

	private static bool IsFavorite(TerraMachina.Game game, Material plant)
	{
		Material identity = PlantResearchRules.IndividualIdentity(plant);
		return game.Settings.PlantFavorites.ForWorld(game.Session.Data.WorldId).Materials.Any(m => PlantResearchRules.IndividualIdentity(m) == identity);
	}

	/// <summary>星の出る画面は、どれもプレイヤーのいるディメンションの植物を出す</summary>
	private static WorldData? WorldOf(TerraMachina.Game game, Material plant) =>
		PlantGenetics.IsPlant(plant) && game.Session.LocalPlayer is { } player ? game.Session.Data.Worlds[player.World] : null;
}
