using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

namespace ModManager.Core
{
	/// <summary>.NET Framework に入っている部品だけで読む JSON (exe を 1 つにするため)</summary>
	internal static class Json
	{
		public static Dictionary<string, object?> Object(string text)
		{
			try
			{
				return new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024, RecursionLimit = 32 }.DeserializeObject(text.TrimStart('\uFEFF')) as Dictionary<string, object?>
					?? throw new FormatException("JSON is not an object.");
			}
			catch (Exception error) when (error is ArgumentException or InvalidOperationException)
			{
				throw new FormatException(error.Message, error);
			}
		}

		// ゲームと同じく、名前の大文字・小文字を区別しない
		public static object? Get(this Dictionary<string, object?> map, string key)
			=> map.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase)).Value;

		public static string Text(this Dictionary<string, object?> map, string key, string fallback = "")
			=> map.Get(key) switch { null => fallback, string s => s, _ => throw new FormatException(key + " is not a string.") };

		public static bool Flag(this Dictionary<string, object?> map, string key, bool fallback)
			=> map.Get(key) switch { null => fallback, bool b => b, _ => throw new FormatException(key + " is not a boolean.") };

		public static List<string> Texts(this Dictionary<string, object?> map, string key)
			=> map.Get(key) switch
			{
				null => new List<string>(),
				IEnumerable list and not string => list.Cast<object?>().Select(x => x as string ?? throw new FormatException(key + " has a non-string.")).ToList(),
				_ => throw new FormatException(key + " is not a list.")
			};

		/// <summary>{ "ja": …, "en": … }</summary>
		public static Dictionary<string, string> Languages(this Dictionary<string, object?> map, string key)
			=> (map.Get(key) as Dictionary<string, object?> ?? new Dictionary<string, object?>()).Where(p => p.Value is string).ToDictionary(p => p.Key, p => (string)p.Value!);
	}
}
