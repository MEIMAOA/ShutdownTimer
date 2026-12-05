using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace ShutdownTimer.Services
{
    public sealed class FolderGuardRelease
    {
        public string Version { get; set; } = "";
        public string ZipUrl { get; set; } = "";
        public string HtmlUrl { get; set; } = "";
    }

    /// <summary>
    /// 在 ShutdownTimer 内下载 / 更新 FolderGuard：
    /// 查询 GitHub 最新 Release → 用户选择下载位置 → 下载 ZIP → 解压 → 运行 FolderGuard.exe。
    /// </summary>
    public static class FolderGuardUpdateService
    {
        private const string ApiUrl = "https://api.github.com/repos/MEIMAO-A/FolderGuard/releases/latest";
        private static readonly HttpClient Http = CreateHttpClient();

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ShutdownTimer/2.0");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            return client;
        }

        public static async Task<FolderGuardRelease?> GetLatestAsync(CancellationToken ct = default)
        {
            try
            {
                string json = await Http.GetStringAsync(ApiUrl, ct);
                ReleaseDto? dto = JsonSerializer.Deserialize<ReleaseDto>(
                    json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (dto is null || string.IsNullOrWhiteSpace(dto.TagName)) return null;

                string version = dto.TagName!.Trim().TrimStart('v', 'V');
                string? zip = dto.Assets?
                    .FirstOrDefault(a => a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    ?.BrowserDownloadUrl;
                if (string.IsNullOrWhiteSpace(zip)) return null;

                return new FolderGuardRelease
                {
                    Version = version,
                    ZipUrl = zip,
                    HtmlUrl = dto.HtmlUrl ?? "https://github.com/MEIMAO-A/FolderGuard/releases"
                };
            }
            catch
            {
                return null;
            }
        }

        public static string? GetInstalledVersion()
        {
            try
            {
                string? exe = FolderGuardLocator.FindExe();
                return exe is null ? null : FolderGuardLocator.GetVersion(exe);
            }
            catch
            {
                return null;
            }
        }

        public static bool IsNewerInstalled(string latestVersion, string? installedVersion)
        {
            if (!Version.TryParse(latestVersion, out Version? latest)) return false;
            if (!Version.TryParse(installedVersion, out Version? installed)) return true;
            return latest > installed;
        }

        /// <summary>下载并解压到目标目录，返回解压后的 FolderGuard.exe 路径。</summary>
        public static async Task<string> DownloadAndExtractAsync(
            FolderGuardRelease release,
            string downloadRoot,
            IProgress<double>? progress,
            CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(downloadRoot)) throw new ArgumentException("下载目录为空");

            string targetDir = Path.Combine(downloadRoot, $"FolderGuard-{release.Version}");
            if (Directory.Exists(targetDir))
            {
                targetDir = Path.Combine(downloadRoot, $"FolderGuard-{release.Version}-{DateTime.Now:HHmmss}");
            }
            Directory.CreateDirectory(targetDir);

            string zipPath = Path.Combine(targetDir, "FolderGuard-win-x64.zip");
            using (HttpResponseMessage resp = await Http.GetAsync(
                       release.ZipUrl, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                resp.EnsureSuccessStatusCode();
                long total = resp.Content.Headers.ContentLength ?? -1;
                await using Stream src = await resp.Content.ReadAsStreamAsync(ct);
                await using FileStream fs = File.Create(zipPath);

                byte[] buffer = new byte[81920];
                long read = 0;
                int n;
                while ((n = await src.ReadAsync(buffer, ct)) > 0)
                {
                    await fs.WriteAsync(buffer.AsMemory(0, n), ct);
                    read += n;
                    if (total > 0) progress?.Report((double)read / total);
                }
            }

            ZipFile.ExtractToDirectory(zipPath, targetDir, overwriteFiles: true);

            string? exe = Directory.EnumerateFiles(targetDir, "FolderGuard.exe", SearchOption.AllDirectories)
                .FirstOrDefault(p => string.Equals(Path.GetFileName(p), "FolderGuard.exe", StringComparison.OrdinalIgnoreCase));
            if (exe is null) throw new InvalidOperationException("下载包中未找到 FolderGuard.exe");
            return exe;
        }

        public static bool Run(string exe)
        {
            try
            {
                Process.Start(new ProcessStartInfo(exe)
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(exe)
                });
                return true;
            }
            catch
            {
                return false;
            }
        }

        private sealed class ReleaseDto
        {
            [JsonPropertyName("tag_name")]
            public string? TagName { get; set; }

            [JsonPropertyName("html_url")]
            public string? HtmlUrl { get; set; }

            [JsonPropertyName("assets")]
            public AssetDto[]? Assets { get; set; }
        }

        private sealed class AssetDto
        {
            [JsonPropertyName("name")]
            public string Name { get; set; } = "";

            [JsonPropertyName("browser_download_url")]
            public string? BrowserDownloadUrl { get; set; }
        }
    }
}
