using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using TerraMachina.Core;

namespace BlueprintShare;

/// <summary>取り込めない理由。画面に出す文は Texts が持つ</summary>
internal sealed class ShareException(string reason) : Exception(reason)
{
	public string Reason { get; } = reason;
}

internal sealed class Envelope
{
	[JsonPropertyName("type")] public string Type { get; set; } = "";
	[JsonPropertyName("version")] public int Version { get; set; }
	[JsonPropertyName("game")] public string Game { get; set; } = "";

	/// <summary>元のワールドの照合用の値 (ワールドの ID のハッシュ)。鉱石の番号はワールドごとに意味が違うため</summary>
	[JsonPropertyName("world")] public string World { get; set; } = "";
	[JsonPropertyName("blueprint")] public ConstructionBlueprint? Blueprint { get; set; }
}

/// <summary>設計図と、ファイル (JSON)・文字列 (TMBP1: + deflate-raw + base64url) の変換</summary>
internal static class Codec
{
	public const string FileType = "terra-machina-blueprint";
	public const string Prefix = "TMBP1:";
	public const int MaxText = 4 * 1024 * 1024;
	public const int MaxJson = 48 * 1024 * 1024;

	public static string WorldKey(SessionData data)
		=> Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("blueprint-share:" + data.WorldId)))[..16].ToLowerInvariant();

	public static string ToJson(SessionData data, ConstructionBlueprint blueprint, string game)
		=> JsonSerializer.Serialize(new Envelope { Type = FileType, Version = 1, Game = game, World = WorldKey(data), Blueprint = blueprint }, SaveCodec.Options);

	public static string ToText(string json)
	{
		using MemoryStream output = new();
		using (DeflateStream deflate = new(output, CompressionLevel.SmallestSize, leaveOpen: true))
		{
			deflate.Write(Encoding.UTF8.GetBytes(json));
		}
		return Prefix + Convert.ToBase64String(output.GetBuffer(), 0, (int)output.Length).TrimEnd('=').Replace('+', '-').Replace('/', '_');
	}

	/// <summary>文字列でも、ファイルの中身 (JSON) でも読む</summary>
	public static Envelope Read(string? source)
	{
		string text = (source ?? "").Trim().TrimStart('\uFEFF');
		if (text.Length == 0) throw new ShareException("empty");
		Envelope? envelope;
		try
		{
			if (text.StartsWith(Prefix, StringComparison.Ordinal))
			{
				if (text.Length > MaxText) throw new ShareException("large");
				envelope = JsonSerializer.Deserialize<Envelope>(Inflate(text[Prefix.Length..]), SaveCodec.Options);
			}
			else if (text[0] == '{')
			{
				if (text.Length > MaxJson) throw new ShareException("large");
				envelope = JsonSerializer.Deserialize<Envelope>(text, SaveCodec.Options);
			}
			else
			{
				throw new ShareException("format");
			}
		}
		catch (Exception error) when (error is JsonException or FormatException or InvalidDataException or NotSupportedException)
		{
			throw new ShareException("broken");
		}
		if (envelope?.Type != FileType || envelope.Blueprint == null) throw new ShareException("format");
		if (envelope.Version != 1) throw new ShareException("version");
		return envelope;
	}

	private static byte[] Inflate(string text)
	{
		// 改行の入った文字列 (チャットなどからのコピー) も読む
		string base64 = string.Concat(text.Where(c => !char.IsWhiteSpace(c))).Replace('-', '+').Replace('_', '/');
		byte[] packed = Convert.FromBase64String(base64.PadRight((base64.Length + 3) / 4 * 4, '='));
		using DeflateStream deflate = new(new MemoryStream(packed), CompressionMode.Decompress);
		using MemoryStream output = new();
		byte[] buffer = new byte[65536];
		for (int read; (read = deflate.Read(buffer)) > 0;)
		{
			if (output.Length + read > MaxJson) throw new ShareException("large");
			output.Write(buffer, 0, read);
		}
		return output.ToArray();
	}
}
