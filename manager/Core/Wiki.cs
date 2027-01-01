namespace ModManager.Core
{
	/// <summary>攻略サイト「Terra Machina Wiki」の URL</summary>
	public static class Wiki
	{
		public static string Top(bool japanese) => "https://terra-machina.janbocloud.com/" + (japanese ? "" : "en/");

		// 一覧の page は使わない。1.2.1 までの管理ツールは、page が配布元の外だと一覧全体を読み込まないので、一覧の page は GitHub のままにしている
		/// <param name="folder">MOD のフォルダ名。サイトのページのスラッグと同じ</param>
		public static string ModPage(string folder, bool japanese) => Top(japanese) + "mods/" + folder + "/";
	}
}
