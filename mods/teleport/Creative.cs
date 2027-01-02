using TerraMachina;
using TerraMachina.Core;

namespace Teleport;

/// <summary>
/// creative-mode の MOD との重なり。クリエイティブモードのセーブデータでは、
/// 電力を使わない creative-mode のテレポートが働くので、この MOD のテレポートは止める
/// </summary>
internal static class Creative
{
	private const string Id = "creative.mode";
	private static readonly bool Installed = ModRuntime.ActiveMods.Any(mod => mod.Id == Id);
	private static string slot = "";
	private static bool marked;

	public static bool Active(SessionController session)
	{
		if (!Installed) return false;
		if (session.Client) return session.Data.ModState?.TryGetValue(Id, out var state) == true && state.ContainsKey("host");
		// 印は、セーブデータのフォルダの creative.json。選択画面でしか変わらないので、開いたときに 1 回だけ見る
		if (session.SelectedSaveId != slot)
		{
			slot = session.SelectedSaveId;
			marked = SaveSlotStore.ValidId(slot) && File.Exists(Path.Combine(Path.GetDirectoryName(session.Saves.WorldPath(slot))!, "creative.json"));
		}
		return marked;
	}

	public static void Forget() => slot = "";
}
