using System.Text.Json;
using Godot;
using TerraMachina.Core;

namespace InventoryRefill;

/// <summary>ロックしたアイテムと個数。ゲームの「倉庫の非表示」と同じく、セーブの外に、ワールドごとに分けて保存する</summary>
internal static class Locks
{
	private const string FileName = "inventory-refill.json";
	private static Dictionary<string, Dictionary<int, long>>? worlds;

	private static string FilePath
	{
		get
		{
			string folder = OS.GetEnvironment("TERRAMACHINA_SAVE_DIR");
			return Path.Combine(string.IsNullOrWhiteSpace(folder) ? ProjectSettings.GlobalizePath("user://") : folder, FileName);
		}
	}

	private static Dictionary<string, Dictionary<int, long>> Worlds => worlds ??= Load();

	/// <summary>ロックした個数。ロックしていなければ 0</summary>
	public static long Target(string world, ItemKind kind) => Worlds.TryGetValue(world, out Dictionary<int, long>? items) ? items.GetValueOrDefault((int)kind) : 0;

	public static (ItemKind Kind, long Count)[] All(string world) => Worlds.TryGetValue(world, out Dictionary<int, long>? items) ? items.Select(p => ((ItemKind)p.Key, p.Value)).ToArray() : [];

	/// <summary>count が 0 以下ならロックを外す。保存できなかったときは false</summary>
	public static bool Set(string world, ItemKind kind, long count)
	{
		if (Target(world, kind) == Math.Max(0, count)) return true;
		if (!Worlds.TryGetValue(world, out Dictionary<int, long>? items)) Worlds[world] = items = [];
		if (count > 0) items[(int)kind] = count;
		else items.Remove((int)kind);
		if (items.Count == 0) Worlds.Remove(world);
		return Save();
	}

	private static Dictionary<string, Dictionary<int, long>> Load()
	{
		try
		{
			if (File.Exists(FilePath) && JsonSerializer.Deserialize<Dictionary<string, Dictionary<int, long>?>>(File.ReadAllText(FilePath)) is { } stored)
			{
				return stored.Where(p => p.Value != null).ToDictionary(p => p.Key, p => p.Value!);
			}
		}
		catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
		{
			GD.PushError($"[inventory-refill] ロックを読み込めませんでした: {error.Message}");
		}
		return [];
	}

	private static bool Save()
	{
		try
		{
			// 書いている途中で終了しても、前の内容が残るようにする
			string temporary = FilePath + ".tmp";
			File.WriteAllText(temporary, JsonSerializer.Serialize(Worlds));
			File.Move(temporary, FilePath, overwrite: true);
			return true;
		}
		catch (Exception error) when (error is IOException or UnauthorizedAccessException)
		{
			GD.PushError($"[inventory-refill] ロックを保存できませんでした: {error.Message}");
			return false;
		}
	}
}
