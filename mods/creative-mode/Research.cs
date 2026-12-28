using System.Reflection;
using System.Text.Json;
using Godot;
using TerraMachina;
using TerraMachina.Core;

namespace CreativeMode;

/// <summary>研究の全解放と、1 つずつの完了・取り消し</summary>
internal static class Research
{
	/// <summary>全解放の前の状態。セーブデータの ModState に入れる (ゲームが MOD のために用意している場所)</summary>
	private sealed class Snapshot
	{
		public ResearchKind[] Completed { get; set; } = [];
		public ResearchKind[] Queue { get; set; } = [];
		public bool Battery { get; set; }
		public bool Separation { get; set; }
		/// <summary>全解放で達成になったクエスト。戻すときに外す</summary>
		public string[] Quests { get; set; } = [];
	}

	private const string StateKey = "research";
	private static readonly MethodInfo Prune = Reflect.Method(typeof(ResearchRules), "PruneWaiting");
	private static readonly MethodInfo QuestCompleted = Reflect.Method(typeof(QuestBookRules), "ResearchCompleted");
	private static readonly FieldInfo Popup = Reflect.Field(typeof(GameUi), "researchCompletion");
	private static readonly FieldInfo Tracker = Reflect.Field(typeof(ResearchCompletionPopupUi), "tracker");
	private static readonly FieldInfo Costumes = Reflect.Field(typeof(ResearchCompletionPopupUi), "costumes");
	private static readonly FieldInfo SeenQuests = Reflect.Field(typeof(BetaUiAlerts), "seenQuestIds");
	private static readonly FieldInfo Nodes = Reflect.Field(typeof(IndustryResearchTreeUi), "nodes");

	public static IEnumerable<ResearchDefinition> All => ResearchRules.CurrentNodes.Concat(ResearchRules.IndustrialNodes).Concat(ResearchRules.ExplorationNodes)
		.Where(n => !ResearchRules.IsRetired(n.Kind)).DistinctBy(n => n.Kind);

	public static bool Everything(SessionData data) => All.All(n => ResearchRules.IsComplete(data, n.Kind));

	/// <summary>一時的な全解放の間か (ゲームを終了すると元に戻る)</summary>
	public static bool Temporary(SessionData data) => data.ModState.TryGetValue(Entry.Id, out var state) && state.ContainsKey(StateKey);

	/// <summary>1 回目：今の状態を覚えて、全部完了にする</summary>
	public static void UnlockAll(TerraMachina.Game game, SessionData data)
	{
		if (Temporary(data)) return;
		Snapshot before = new()
		{
			Completed = [.. data.Technology.CompletedResearch],
			Queue = [.. ResearchRules.QueuedResearch(data)],
			Battery = data.BatteryResearched,
			Separation = data.Technology.SeparationComplete,
		};
		// 進行中の研究は取り消す。渡した素材は倉庫に戻る
		if (data.Technology.ActiveResearch.HasValue) ResearchRules.Cancel(data, promoteNext: false);
		data.Technology.ResearchQueue.Clear();
		HashSet<string> quests = [.. data.CompletedQuestIds];
		ResearchKind[] added = All.Select(n => n.Kind).Where(k => !data.Technology.CompletedResearch.Contains(k)).ToArray();
		foreach (ResearchKind kind in added) Finish(data, kind);
		QuestBookRules.Observe(data);
		before.Quests = [.. data.CompletedQuestIds.Where(q => !quests.Contains(q))];
		if (!data.ModState.TryGetValue(Entry.Id, out var state)) data.ModState[Entry.Id] = state = new(StringComparer.Ordinal);
		state[StateKey] = JsonSerializer.Serialize(before);
		Quiet(game, data);
	}

	/// <summary>数百件の「研究完了」「クエスト達成」の通知を出さない</summary>
	public static void Quiet(TerraMachina.Game game, SessionData data)
	{
		((HashSet<string>)SeenQuests.GetValue(game.Ui.BetaAlerts)!).UnionWith(data.CompletedQuestIds);
		if (Popup.GetValue(game.Ui) is { } popup)
		{
			foreach (FieldInfo field in new[] { Tracker, Costumes })
			{
				object tracker = field.GetValue(popup)!;
				tracker.GetType().GetMethod("Observe")!.Invoke(tracker, [null]);
			}
		}
	}

	/// <summary>2 回目：戻すための記録を消して、固定する</summary>
	public static void Keep(SessionData data)
	{
		if (!data.ModState.TryGetValue(Entry.Id, out var state)) return;
		state.Remove(StateKey);
		if (state.Count == 0) data.ModState.Remove(Entry.Id);
	}

	/// <summary>セーブデータを開くとき：一時的な全解放だったら、元に戻す</summary>
	public static void Restore(SessionData data)
	{
		if (data.ModState == null || !data.ModState.TryGetValue(Entry.Id, out var state) || !state.TryGetValue(StateKey, out string? json)) return;
		Snapshot before = JsonSerializer.Deserialize<Snapshot>(json)!;
		TechnologyData tech = data.Technology;
		if (tech.ActiveResearch.HasValue) ResearchRules.Cancel(data, promoteNext: false);
		tech.CompletedResearch = [.. before.Completed];
		tech.SeparationComplete = before.Separation;
		data.BatteryResearched = before.Battery;
		tech.ResearchQueue = [.. before.Queue.Where(k => k is not (ResearchKind.PowerSystems or ResearchKind.BiomeSelection))];
		Prune.Invoke(null, [data]);
		data.CompletedQuestIds.ExceptWith(before.Quests);
		Keep(data);
	}

	private static void Finish(SessionData data, ResearchKind kind)
	{
		data.Technology.CompletedResearch.Add(kind);
		// ゲームの完了の処理 (ResearchRules.Step) と同じ後始末
		if (kind == ResearchKind.PowerSystems)
		{
			data.BatteryResearched = true;
			data.ResearchStarted = false;
			data.ResearchProgress = 35f;
		}
		if (kind == ResearchKind.Separation)
		{
			data.Technology.SeparationComplete = true;
			data.Technology.SeparationStarted = false;
			data.Technology.SeparationProgress = 30f;
		}
		QuestCompleted.Invoke(null, [data, kind]);
	}

	private static string Name(ResearchKind kind) => Localization.Text(ResearchRules.Find(kind)?.Name ?? kind.ToString());

	/// <summary>研究操作：前提が済んでいる研究を、素材と時間なしで完了する</summary>
	public static string Complete(SessionData data, ResearchKind kind)
	{
		if (ResearchRules.Find(kind) is not { } node || ResearchRules.IsRetired(kind)) return "";
		if (ResearchRules.IsComplete(data, kind)) return "";
		if (!node.Prerequisites.All(p => ResearchRules.IsComplete(data, p))) return Texts.NeedsPrerequisites;
		if (data.Technology.ActiveResearch == kind) ResearchRules.Cancel(data, promoteNext: false);
		data.Technology.ResearchQueue.Remove(kind);
		Finish(data, kind);
		Prune.Invoke(null, [data]);
		return Texts.ResearchDone(Name(kind));
	}

	/// <summary>研究操作：完了した研究を未研究に戻す。これを前提にした研究が残っているときは戻さない</summary>
	public static string Undo(SessionData data, ResearchKind kind)
	{
		if (!ResearchRules.IsComplete(data, kind)) return "";
		if (Temporary(data)) return Texts.UndoWhileTemporary;
		if (ResearchRules.IsStartingResearch(kind)) return Texts.UndoStarting;
		ResearchKind[] waiting = [.. ResearchRules.QueuedResearch(data)];
		foreach (ResearchDefinition node in All)
		{
			if (node.Kind == kind || !(ResearchRules.Find(node.Kind)?.Prerequisites.Contains(kind) ?? false)) continue;
			if (data.Technology.CompletedResearch.Contains(node.Kind) || waiting.Contains(node.Kind)) return Texts.UndoNeeded(Name(node.Kind));
		}
		if (!data.Technology.CompletedResearch.Remove(kind)) return Texts.UndoStarting;
		if (ResearchRules.IsComplete(data, kind))
		{
			// ほかの記録から「完了」とみなされる研究 (古いセーブデータの引き継ぎなど)
			data.Technology.CompletedResearch.Add(kind);
			return Texts.UndoStarting;
		}
		return Texts.ResearchUndone(Name(kind));
	}

	/// <summary>研究ツリーのマスに、右クリックでの取り消しを足す。研究中・予約済みのマスはゲームのボタンが無効なので、左クリックも受ける</summary>
	public static void AttachNode(IndustryResearchTreeUi tree, ResearchKind kind)
	{
		if (!((Dictionary<ResearchKind, CatalogTooltipButton>)Nodes.GetValue(tree)!).TryGetValue(kind, out CatalogTooltipButton? node)) return;
		node.GuiInput += input =>
		{
			if (!Entry.Host || !State.ResearchControl || input is not InputEventMouseButton { Pressed: true } click) return;
			SessionData data = Entry.Sim!.Data;
			bool undo = click.ButtonIndex == MouseButton.Right;
			bool complete = click.ButtonIndex == MouseButton.Left && node.Disabled && ResearchRules.QueuedResearch(data).Contains(kind);
			if (!undo && !complete) return;
			node.AcceptEvent();
			Entry.Try(Feature.Research, () =>
			{
				string message = undo ? Undo(data, kind) : Complete(data, kind);
				if (message.Length == 0) return;
				Entry.Notice(message);
				tree.Game.Sounds.Play("click");
				tree.Refresh();
			});
		};
	}
}
