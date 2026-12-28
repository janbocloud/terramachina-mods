using System.Text.Json;
using TerraMachina.Core;

namespace CreativeMode;

/// <summary>
/// セーブデータがクリエイティブモードかの印。セーブデータのフォルダの creative.json に持つ。
/// ゲームのセーブ本体は書き換えない。フォルダごと消える・写されるので、削除やコピーにも付いていく
/// </summary>
internal static class SlotMark
{
	private const string FileName = "creative.json";
	private static string cachedId = "";
	private static bool cached;

	private static string PathOf(SaveSlotStore saves, string id) => Path.Combine(Path.GetDirectoryName(saves.WorldPath(id))!, FileName);

	/// <summary>毎フレーム呼べるように、最後に見たセーブデータの値を覚えておく</summary>
	public static bool Enabled(SaveSlotStore saves, string id)
	{
		if (!SaveSlotStore.ValidId(id)) return false;
		if (id != cachedId)
		{
			cached = Read(saves, id);
			cachedId = id;
		}
		return cached;
	}

	public static bool Read(SaveSlotStore saves, string id)
	{
		try
		{
			string path = PathOf(saves, id);
			if (!File.Exists(path)) return false;
			using JsonDocument json = JsonDocument.Parse(File.ReadAllText(path));
			return json.RootElement.TryGetProperty("enabled", out JsonElement enabled) && enabled.ValueKind == JsonValueKind.True;
		}
		catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
		{
			return false;
		}
	}

	public static void Write(SaveSlotStore saves, string id, bool enabled)
	{
		cachedId = "";
		string path = PathOf(saves, id);
		if (enabled) File.WriteAllText(path, "{ \"enabled\": true }\n");
		else if (File.Exists(path)) File.Delete(path);
	}
}
