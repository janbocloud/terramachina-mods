using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace ModManager.Core
{
	/// <summary>管理ツール自身の exe の入れ替え。実行中の exe は消せないが、名前は変えられる</summary>
	public static class SelfUpdate
	{
		public static string NewFile(string exe) => exe + ".new";
		public static string OldFile(string exe) => exe + ".old";

		/// <summary>NewFile を exe にする。今の exe は OldFile に残す。失敗したら元に戻して例外を出す</summary>
		public static void Swap(string exe)
		{
			File.Delete(OldFile(exe));
			File.Move(exe, OldFile(exe));
			try
			{
				File.Move(NewFile(exe), exe);
			}
			catch
			{
				File.Move(OldFile(exe), exe);
				throw;
			}
		}

		/// <summary>Swap の前に戻す</summary>
		public static void Undo(string exe)
		{
			if (!File.Exists(OldFile(exe))) return;
			// 開けなかった exe は、終わりかけのプロセスが使っていて消せないことがある。名前を変えてどかす
			File.Delete(NewFile(exe));
			File.Move(exe, NewFile(exe));
			File.Move(OldFile(exe), exe);
			Clean(exe, 4);
		}

		/// <summary>入れ替えの残りを消す。前の版が終わるまでは消せないので、少し待ちながら試す</summary>
		public static void Clean(string exe, int tries = 20)
		{
			foreach (string path in new[] { NewFile(exe), OldFile(exe) })
			{
				for (int n = 0; n < tries; n++)
				{
					try
					{
						File.Delete(path);
						break;
					}
					catch (Exception error) when (error is IOException or UnauthorizedAccessException)
					{
						Thread.Sleep(500);
					}
				}
			}
		}

		/// <summary>開き直すときの引数。「"」の前の「\」は 2 つ重ねる決まり</summary>
		public static string Arguments(IEnumerable<string> args)
			=> string.Join(" ", args.Select(a => "\"" + a + new string('\\', a.Length - a.TrimEnd('\\').Length) + "\""));
	}
}
