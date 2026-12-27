using System;

namespace ModManager.Core
{
	/// <summary>利用者に知らせる理由。画面の文は Texts が持つ (Reason が文の名前、Args が埋め込む値)</summary>
	public sealed class ModException : Exception
	{
		public ModException(string reason, params object[] args) : base(reason + (args.Length > 0 ? ": " + string.Join(", ", args) : ""))
		{
			Reason = reason;
			Args = args;
		}

		public string Reason { get; }
		public object[] Args { get; }
	}
}
