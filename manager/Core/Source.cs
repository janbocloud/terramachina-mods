using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace ModManager.Core
{
	/// <summary>配布元 (GitHub のリポジトリ)。テストでは、catalog.json のあるフォルダに差し替える</summary>
	public sealed class Source : IDisposable
	{
		private const long MaxCatalog = 4 * 1024 * 1024, MaxZip = 256L * 1024 * 1024;
		private readonly HttpClient http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
		private readonly string repository, cache;
		private readonly string? folder;

		public Source(string repository, string cache, string? folder = null)
		{
			this.repository = repository;
			this.cache = cache;
			this.folder = folder == null ? null : Path.GetFullPath(folder);
			http.DefaultRequestHeaders.UserAgent.ParseAdd("TerraMachinaModManager");
		}

		public bool Configured => folder != null || repository.Length > 0;
		public string Page => repository.Length > 0 ? "https://github.com/" + repository : "";

		private bool Allowed(string url)
			=> Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
				&& (folder != null || (uri.Scheme == Uri.UriSchemeHttps && uri.AbsoluteUri.StartsWith(Page + "/", StringComparison.OrdinalIgnoreCase)));

		/// <summary>前に読めた一覧 (通信できないとき用)</summary>
		public Catalog? Cached()
		{
			try
			{
				return File.Exists(cache) ? Catalog.Parse(File.ReadAllText(cache), Allowed) : null;
			}
			catch (Exception error) when (error is ModException or IOException or UnauthorizedAccessException)
			{
				return null;
			}
		}

		public async Task<Catalog> Load()
		{
			if (!Configured) throw new ModException("NoSource");
			string temp = cache + ".tmp";
			Directory.CreateDirectory(Path.GetDirectoryName(cache)!);
			await Fetch(folder != null ? Path.Combine(folder, "catalog.json") : $"https://raw.githubusercontent.com/{repository}/main/catalog.json", temp, MaxCatalog, 20, null).ConfigureAwait(false);
			Catalog catalog = Catalog.Parse(File.ReadAllText(temp), Allowed);
			File.Copy(temp, cache, true);
			File.Delete(temp);
			return catalog;
		}

		/// <summary>zip を取り、SHA-256 が一覧と同じときだけ残す</summary>
		public async Task Download(CatalogMod mod, string path, IProgress<double>? progress)
		{
			string from = folder != null ? Path.Combine(folder, Path.GetFileName(new Uri(mod.Url).LocalPath)) : mod.Url;
			await Fetch(from, path, MaxZip, 300, progress).ConfigureAwait(false);
			string found;
			using (var sha = SHA256.Create())
			using (FileStream file = File.OpenRead(path)) found = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
			if (found == mod.Sha256) return;
			File.Delete(path);
			throw new ModException("BadHash");
		}

		private async Task Fetch(string from, string to, long limit, int seconds, IProgress<double>? progress)
		{
			using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
			try
			{
				long? length;
				using HttpResponseMessage? response = from.StartsWith("https://", StringComparison.Ordinal)
					? await http.GetAsync(from, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false) : null;
				if (response != null && !response.IsSuccessStatusCode) throw new ModException("HttpError", (int)response.StatusCode);
				using Stream input = response != null ? await response.Content.ReadAsStreamAsync().ConfigureAwait(false) : File.OpenRead(from);
				length = response != null ? response.Content.Headers.ContentLength : input.Length;
				using var output = new FileStream(to, FileMode.Create);
				byte[] buffer = new byte[81920];
				long total = 0;
				// .NET Framework の通信は、読んでいる途中の中止が効かないので、時間切れで閉じて止める
				using (timeout.Token.Register(input.Dispose))
				{
					for (int read; (read = await input.ReadAsync(buffer, 0, buffer.Length, timeout.Token).ConfigureAwait(false)) > 0;)
					{
						if ((total += read) > limit) throw new ModException("LargeZip");
						output.Write(buffer, 0, read);
						if (length > 0) progress?.Report(Math.Min(1.0, (double)total / length.Value));
					}
				}
				if (length != null && total != length && response?.Content.Headers.ContentEncoding.Count == 0) throw new ModException("Offline");
			}
			catch (Exception error) when (error is HttpRequestException or OperationCanceledException or IOException or ObjectDisposedException)
			{
				throw new ModException("Offline");
			}
		}

		public void Dispose() => http.Dispose();
	}
}
