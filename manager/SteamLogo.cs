using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace ModManager
{
	/// <summary>
	/// ゲームのロゴ。配布物にゲームの画像を入れないように、この PC の Steam がライブラリ用に持っている画像を読む。
	/// 見つからないときは null (画面は文字の題名になる)
	/// </summary>
	internal static class SteamLogo
	{
		public static ImageSource? Load(string? steam)
		{
			try
			{
				steam ??= Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
				if (string.IsNullOrEmpty(steam)) return null;
				string cache = Path.Combine(steam, "appcache", "librarycache"), folder = Path.Combine(cache, MainWindow.SteamId);
				var files = new[] { Path.Combine(cache, MainWindow.SteamId + "_logo.png") }.Where(File.Exists).ToList(); // 前の Steam の置き方
				if (Directory.Exists(folder)) files.AddRange(Directory.GetFiles(folder, "logo.png", SearchOption.AllDirectories));
				string? file = files.OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
				if (file == null || new FileInfo(file).Length > 4 * 1024 * 1024) return null;
				var image = new BitmapImage();
				image.BeginInit();
				image.CacheOption = BitmapCacheOption.OnLoad;
				image.StreamSource = new MemoryStream(File.ReadAllBytes(file));
				image.EndInit();
				return Trim(new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0));
			}
			catch (Exception)
			{
				// 飾りなので、読めない理由が何でもアプリは止めない
				return null;
			}
		}

		// まわりの透明なところを落として、左端をほかの文字とそろえる
		private static ImageSource? Trim(BitmapSource image)
		{
			int w = image.PixelWidth, h = image.PixelHeight, left = w, top = h, right = -1, bottom = -1;
			byte[] pixels = new byte[w * h * 4];
			image.CopyPixels(pixels, w * 4, 0);
			for (int y = 0; y < h; y++)
			for (int x = 0; x < w; x++)
			{
				if (pixels[(y * w + x) * 4 + 3] < 16) continue;
				left = Math.Min(left, x);
				right = Math.Max(right, x);
				top = Math.Min(top, y);
				bottom = Math.Max(bottom, y);
			}
			if (right < 0) return null;
			var result = new CroppedBitmap(image, new Int32Rect(left, top, right - left + 1, bottom - top + 1));
			result.Freeze();
			return result;
		}
	}
}
