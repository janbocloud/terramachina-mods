using System.Text.Json;
using TerraMachina.Core;

namespace SaveCopy;

/// <summary>セーブデータのフォルダ (slots/ID) を複製する</summary>
internal static class SlotCopier
{
	private const string Suffix = "_copy";
	private const int MaxName = 32;
	private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

	/// <summary>元の名前 +「_copy」。同じ名前があれば「_copy2」から番号を付ける。長すぎるときは元の名前の後ろを削る</summary>
	public static string CopyName(string name, IReadOnlySet<string> used)
	{
		for (int number = 1; ; number++)
		{
			string suffix = number == 1 ? Suffix : Suffix + number;
			string head = name.Trim();
			if (head.Length + suffix.Length > MaxName)
			{
				int length = MaxName - suffix.Length;
				// 絵文字などの途中で切らない
				if (char.IsHighSurrogate(head[length - 1])) length--;
				head = head[..length].TrimEnd();
			}
			if (!used.Contains(head + suffix)) return head + suffix;
		}
	}

	public static SaveSlotInfo Copy(SaveSlotStore saves, string id)
	{
		SaveSlotInfo source = saves.TryGet(id) ?? throw new FileNotFoundException("Save slot was not found.");
		string from = Path.GetDirectoryName(saves.WorldPath(id))!;
		string newId;
		string to;
		do
		{
			newId = Guid.NewGuid().ToString("N");
			to = Path.GetDirectoryName(saves.WorldPath(newId))!;
		}
		while (Directory.Exists(to));
		SaveSlotInfo copy = new()
		{
			Id = newId,
			Name = CopyName(source.Name, saves.List().Select(s => s.Name).ToHashSet(StringComparer.Ordinal)),
			IconKey = source.IconKey,
			IconColor = source.IconColor,
			Seed = source.Seed,
			CreatedUtcTicks = DateTime.UtcNow.Ticks,
			PlayTimeSeconds = source.PlayTimeSeconds,
		};
		// 途中で失敗しても、作りかけが一覧に出ないように、ID ではない名前のフォルダに作ってから名前を変える
		string work = to + ".copying";
		try
		{
			CopyFolder(from, work);
			File.WriteAllText(Path.Combine(work, "slot.json"), JsonSerializer.Serialize(copy, Json));
			Directory.Move(work, to);
		}
		catch
		{
			try
			{
				if (Directory.Exists(work)) Directory.Delete(work, recursive: true);
			}
			catch (Exception error) when (error is IOException or UnauthorizedAccessException)
			{
			}
			throw;
		}
		return saves.TryGet(newId) ?? throw new InvalidDataException("The copied save could not be read.");
	}

	private static void CopyFolder(string from, string to)
	{
		Directory.CreateDirectory(to);
		foreach (string file in Directory.GetFiles(from))
		{
			string name = Path.GetFileName(file);
			// 使用中の印・書きかけ・元のセーブデータの名札は写さない
			if (name.EndsWith(".lock", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) || name.StartsWith("slot.json", StringComparison.OrdinalIgnoreCase)) continue;
			File.Copy(file, Path.Combine(to, name));
		}
		foreach (string folder in Directory.GetDirectories(from)) CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
	}
}
