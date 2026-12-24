using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ShutdownTimer.Services
{
    // ==================== GitHub API DTO ====================

    internal class GitHubReleaseInfo
    {
        public string? tag_name { get; set; }
        public string? name { get; set; }
        public string? body { get; set; }
        public bool draft { get; set; }
        public bool prerelease { get; set; }
        public string? published_at { get; set; }
        public GitHubAsset[]? assets { get; set; }
    }

    internal class GitHubAsset
    {
        public string? name { get; set; }
        public string? browser_download_url { get; set; }
        public long size { get; set; }
        public string? content_type { get; set; }
    }

    public class UpdateCheckResult
    {
        public bool HasUpdate { get; set; }
        public string? LatestVersion { get; set; }
        public string? CurrentVersion { get; set; }
        public string? ReleaseNotes { get; set; }
        public string? DownloadUrl { get; set; }
        public long FileSize { get; set; }
        public string? Sha256 { get; set; }
        public string? ReleasePageUrl { get; set; }
        public string? ErrorMessage { get; set; }

        /// <summary>是否为渠道切换（切换时允许降级）。</summary>
        public bool IsChannelSwitch { get; set; }
    }

    /// <summary>更新包下载进度：百分比、已下载/总大小与实时速度。</summary>
    public class UpdateDownloadProgress
    {
        public double Percent { get; set; }
        public long BytesReceived { get; set; }
        public long TotalBytes { get; set; }
        public double BytesPerSecond { get; set; }
    }

    /// <summary>待展示的更新内容（更新完成后弹出）。</summary>
    public class PendingUpdateNotes
    {
        public string? Version { get; set; }
        public string? Notes { get; set; }
        public DateTime SavedAt { get; set; }
    }

    public static class UpdateService
    {
        // ============================================================
        // ★ 仓库信息（按更新渠道选择）
        // ============================================================
        private const string GitHubOwner = "MEIMAO-A";

        /// <summary>正式版仓库</summary>
        private const string RepoOfficial = "ShutdownTimer";

        /// <summary>教育分支版仓库</summary>
        private const string RepoEducation = "ShutdownTimer-Edu";

        /// <summary>定制版仓库（闭源/私有）</summary>
        private const string RepoCustom = "ShutdownTimer-Custom";

        public const string ChannelOfficial = "Official";
        public const string ChannelEducation = "Education";
        public const string ChannelCustom = "Custom";

        private const string AssetNameKeyword = "ShutdownTimer";
        private const string MainExeName = "ShutdownTimer.exe";
        private const string UpdaterExeName = "ShutdownTimer.Updater.exe";

        private static readonly HttpClient _http = CreateHttpClient();

        private static HttpClient CreateHttpClient()
        {
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = true,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                UseProxy = true
            };
            var client = new HttpClient(handler) { Timeout = TimeSpan.FromMinutes(30) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ShutdownTimer-Updater/1.0");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github.v3+json");
            client.DefaultRequestHeaders.AcceptEncoding.ParseAdd("gzip");
            return client;
        }

        /// <summary>根据当前配置的更新渠道返回对应仓库名。</summary>
        public static string GetCurrentRepo()
        {
            string channel = AppConfig.Load().UpdateChannel ?? BuildInfo.DefaultChannel;
            return GetRepoForChannel(channel);
        }

        private static string GetRepoForChannel(string channel)
        {
            if (string.Equals(channel, ChannelEducation, StringComparison.OrdinalIgnoreCase))
                return RepoEducation;
            if (string.Equals(channel, ChannelCustom, StringComparison.OrdinalIgnoreCase))
                return RepoCustom;
            return RepoOfficial;
        }

        /// <summary>当前渠道的显示名。</summary>
        public static string GetChannelDisplayName()
        {
            string channel = AppConfig.Load().UpdateChannel ?? BuildInfo.DefaultChannel;
            if (string.Equals(channel, ChannelEducation, StringComparison.OrdinalIgnoreCase))
                return "教育分支版";
            if (string.Equals(channel, ChannelCustom, StringComparison.OrdinalIgnoreCase))
                return "定制版";
            return "正式版";
        }

        public static string GetReleasePageUrl()
            => $"https://github.com/{GitHubOwner}/{GetCurrentRepo()}/releases";

        // ==================== 版本 ====================

        public static Version GetCurrentVersion()
        {
            try
            {
                var fileVersion = FileVersionInfo
                    .GetVersionInfo(Assembly.GetExecutingAssembly().Location)
                    .FileVersion;
                if (!string.IsNullOrWhiteSpace(fileVersion) && Version.TryParse(fileVersion, out var v1))
                    return Normalize(v1);
            }
            catch { }

            try
            {
                var v = Assembly.GetExecutingAssembly().GetName().Version;
                if (v != null) return Normalize(v);
            }
            catch { }

            return new Version(0, 0, 0, 0);
        }

        private static Version Normalize(Version v)
            => new Version(
                Math.Max(v.Major, 0),
                Math.Max(v.Minor, 0),
                Math.Max(v.Build, 0),
                Math.Max(v.Revision, 0));

        // ==================== 检查更新 ====================

        public static async Task<UpdateCheckResult> CheckForUpdateAsync()
        {
            var result = new UpdateCheckResult
            {
                CurrentVersion = GetCurrentVersion().ToString(),
                ReleasePageUrl = GetReleasePageUrl()
            };

            try
            {
                string apiUrl = $"https://api.github.com/repos/{GitHubOwner}/{GetCurrentRepo()}/releases/latest";
                using var response = await _http.GetAsync(apiUrl).ConfigureAwait(false);

                if (!response.IsSuccessStatusCode)
                {
                    if (response.StatusCode == HttpStatusCode.NotFound)
                    {
                        // 尚无 Release，视为无更新
                        result.HasUpdate = false;
                        return result;
                    }
                    result.ErrorMessage = $"GitHub API 返回 {(int)response.StatusCode}";
                    return result;
                }

                string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                var release = JsonSerializer.Deserialize<GitHubReleaseInfo>(json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (release == null || string.IsNullOrWhiteSpace(release.tag_name))
                {
                    result.ErrorMessage = "未获取到有效的 Release 信息";
                    return result;
                }

                if (release.draft || release.prerelease)
                {
                    result.ErrorMessage = "最新 Release 为草稿或预发布，已跳过";
                    return result;
                }

                string tagClean = release.tag_name.Trim().TrimStart('v', 'V');
                var latestVersion = ParseVersion(tagClean);
                if (latestVersion == null)
                {
                    result.ErrorMessage = $"无法解析版本号: {release.tag_name}";
                    return result;
                }

                result.LatestVersion = latestVersion.ToString();
                result.ReleaseNotes = release.body ?? "";

                // 渠道切换：当前构建所属渠道 ≠ 用户选择的渠道 → 允许双向切换（含降级）
                string currentBuildChannel = BuildInfo.DefaultChannel;
                string selectedChannel = AppConfig.Load().UpdateChannel ?? BuildInfo.DefaultChannel;
                bool isChannelSwitch = !string.Equals(
                    currentBuildChannel, selectedChannel, StringComparison.OrdinalIgnoreCase);

                if (!isChannelSwitch && latestVersion <= GetCurrentVersion())
                {
                    result.HasUpdate = false;
                    return result;
                }

                result.IsChannelSwitch = isChannelSwitch;

                if (release.assets != null)
                {
                    foreach (var asset in release.assets)
                    {
                        if (string.IsNullOrEmpty(asset.name)) continue;
                        if (!asset.name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
                        if (asset.name.IndexOf(AssetNameKeyword, StringComparison.OrdinalIgnoreCase) < 0) continue;

                        result.DownloadUrl = asset.browser_download_url;
                        result.FileSize = asset.size;
                        break;
                    }
                }

                if (string.IsNullOrEmpty(result.DownloadUrl))
                {
                    result.ErrorMessage = "Release 中未找到匹配的 zip 资源";
                    return result;
                }

                if (!string.IsNullOrEmpty(result.ReleaseNotes))
                {
                    var m = Regex.Match(result.ReleaseNotes,
                        @"<!--\s*SHA256\s*:\s*([a-fA-F0-9]{64})\s*-->",
                        RegexOptions.IgnoreCase);
                    if (m.Success) result.Sha256 = m.Groups[1].Value.ToLowerInvariant();
                }

                result.HasUpdate = true;
                result.ErrorMessage = null;
                return result;
            }
            catch (TaskCanceledException)
            {
                result.ErrorMessage = "检查更新超时，请检查网络";
                return result;
            }
            catch (Exception ex)
            {
                result.ErrorMessage = $"检查更新失败: {ex.Message}";
                return result;
            }
        }

        // ==================== 下载 ====================

        /// <summary>默认加速网址（gh-proxy.com）：与 GitHub 原链接直接拼接。</summary>
        public const string DefaultAccelPrefix = "https://gh-proxy.com/";

        /// <summary>备用国内 GitHub 加速镜像前缀（第三方；仅加速下载，SHA256 仍会校验完整性）。</summary>
        private static readonly string[] GitHubMirrors =
        {
            "https://ghfast.top",
            "https://ghproxy.net"
        };

        /// <summary>读取用户设置的加速网址（为空则用默认 https://gh-proxy.com/）。</summary>
        public static string GetAccelPrefix()
        {
            try
            {
                string? p = AppConfig.Load().UpdateAccelPrefix;
                if (!string.IsNullOrWhiteSpace(p)) return p.Trim();
            }
            catch { }
            return DefaultAccelPrefix;
        }

        /// <summary>保存用户设置的加速网址，下次下载默认使用。</summary>
        public static void SaveAccelPrefix(string prefix)
        {
            try
            {
                var cfg = AppConfig.Load();
                cfg.UpdateAccelPrefix = (prefix ?? "").Trim();
                cfg.Save();
            }
            catch { }
        }

        /// <summary>把加速网址前缀与 GitHub 原链接拼成加速后的链接（前缀为空则返回原链接）。</summary>
        public static string BuildAccelUrl(string? prefix, string? githubUrl)
        {
            if (string.IsNullOrWhiteSpace(githubUrl)) return "";
            if (string.IsNullOrWhiteSpace(prefix)) return githubUrl!.Trim();
            string p = prefix!.Trim();
            if (!p.Contains("://")) p = "https://" + p;
            if (!p.EndsWith("/")) p += "/";
            return p + githubUrl.Trim();
        }

        /// <summary>按 GitHub 原始下载地址构建候选源：默认加速网址优先，备用镜像，GitHub 原链接兜底。</summary>
        private static string[] BuildDownloadCandidates(string githubUrl)
        {
            var list = new System.Collections.Generic.List<string>();
            string accel = BuildAccelUrl(GetAccelPrefix(), githubUrl);
            if (!string.IsNullOrEmpty(accel) && !string.Equals(accel, githubUrl, StringComparison.OrdinalIgnoreCase))
                list.Add(accel);
            foreach (string mirror in GitHubMirrors)
            {
                string url = mirror.TrimEnd('/') + "/" + githubUrl;
                if (!list.Contains(url)) list.Add(url);
            }
            list.Add(githubUrl);
            return list.ToArray();
        }

        private static string CreateTempZipPath()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ShutdownTimerUpdate");
            Directory.CreateDirectory(tempDir);

            try
            {
                foreach (var old in Directory.GetFiles(tempDir, "update_*.zip"))
                {
                    try { File.Delete(old); } catch { }
                }
            }
            catch { }

            return Path.Combine(tempDir,
                $"update_{DateTime.Now:yyyyMMddHHmmss}_{Guid.NewGuid().ToString("N").Substring(0, 6)}.zip");
        }

        public static async Task<string> DownloadUpdateAsync(
            string downloadUrl,
            long expectedSize,
            IProgress<UpdateDownloadProgress>? progress,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(downloadUrl))
                throw new ArgumentException("下载地址为空", nameof(downloadUrl));

            string tempPath = CreateTempZipPath();
            var candidates = BuildDownloadCandidates(downloadUrl);
            Exception? lastEx = null;

            foreach (var url in candidates)
            {
                if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);

                try
                {
                    await DownloadOneAsync(url, tempPath, expectedSize, progress, ct).ConfigureAwait(false);
                    return tempPath;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    lastEx = ex;
                    ReportDownloadProgress(progress, 0, 0, expectedSize, 0);
                    try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                }
            }

            throw new InvalidOperationException(
                $"所有下载源均失败，最后错误：{lastEx?.Message ?? "未知"}", lastEx);
        }

        /// <summary>直接用指定链接下载（“输入加速链接”对话框确认后的链接），不再走候选源。</summary>
        public static async Task<string> DownloadFromUrlAsync(
            string url,
            long expectedSize,
            IProgress<UpdateDownloadProgress>? progress,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(url))
                throw new ArgumentException("下载地址为空", nameof(url));

            string tempPath = CreateTempZipPath();
            try
            {
                await DownloadOneAsync(url.Trim(), tempPath, expectedSize, progress, ct).ConfigureAwait(false);
                return tempPath;
            }
            catch
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                throw;
            }
        }

        private static void ReportDownloadProgress(IProgress<UpdateDownloadProgress>? progress,
            double percent, long received, long total, double bytesPerSecond)
        {
            try
            {
                progress?.Report(new UpdateDownloadProgress
                {
                    Percent = percent,
                    BytesReceived = received,
                    TotalBytes = total,
                    BytesPerSecond = bytesPerSecond
                });
            }
            catch { }
        }

        /// <summary>从单个地址下载。连接/响应头阶段 20 秒超时，避免坏镜像卡住；校验文件大小；报告进度与速度。</summary>
        private static async Task DownloadOneAsync(
            string url,
            string tempPath,
            long expectedSize,
            IProgress<UpdateDownloadProgress>? progress,
            CancellationToken ct)
        {
            using var headersCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            headersCts.CancelAfter(TimeSpan.FromSeconds(20));

            using var response = await _http.GetAsync(url,
                HttpCompletionOption.ResponseHeadersRead, headersCts.Token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            long totalBytes = response.Content.Headers.ContentLength ?? -1L;

            if (expectedSize > 0 && totalBytes > 0 && totalBytes != expectedSize)
                throw new InvalidOperationException(
                    $"下载大小不符（期望 {expectedSize}，实际 {totalBytes}）");

            long reportTotal = totalBytes > 0 ? totalBytes : expectedSize;
            ReportDownloadProgress(progress, 0, 0, reportTotal, 0);

            using (var contentStream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
            using (var fileStream = new FileStream(tempPath, FileMode.Create,
                FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                byte[] buffer = new byte[81920];
                long totalRead = 0L;
                int bytesRead;
                var sw = Stopwatch.StartNew();
                double lastReportAt = 0;
                long lastReportBytes = 0;
                double smoothedSpeed = 0;

                while ((bytesRead = await contentStream.ReadAsync(buffer, 0, buffer.Length, ct)
                    .ConfigureAwait(false)) > 0)
                {
                    await fileStream.WriteAsync(buffer, 0, bytesRead, ct).ConfigureAwait(false);
                    totalRead += bytesRead;

                    double now = sw.Elapsed.TotalSeconds;
                    if (reportTotal > 0 && progress != null && (now - lastReportAt >= 0.2 || totalRead >= reportTotal))
                    {
                        double dt = now - lastReportAt;
                        double instant = dt > 0 ? (totalRead - lastReportBytes) / dt : 0;
                        smoothedSpeed = smoothedSpeed <= 0 ? instant : smoothedSpeed * 0.6 + instant * 0.4;
                        lastReportAt = now;
                        lastReportBytes = totalRead;

                        double percent = Math.Min((double)totalRead / reportTotal * 100.0, 100.0);
                        ReportDownloadProgress(progress, percent, totalRead, reportTotal, smoothedSpeed);
                    }
                }

                await fileStream.FlushAsync(ct).ConfigureAwait(false);

                if (reportTotal <= 0) reportTotal = totalRead;
                ReportDownloadProgress(progress, 100.0, totalRead, reportTotal, smoothedSpeed);
            }
        }

        // ==================== SHA256 校验 ====================

        public static bool VerifySha256(string filePath, string? expectedSha256)
        {
            if (string.IsNullOrWhiteSpace(expectedSha256)) return true;
            if (!File.Exists(filePath)) return false;

            try
            {
                using var stream = new FileStream(filePath, FileMode.Open,
                    FileAccess.Read, FileShare.Read, 81920, useAsync: false);
                using var sha = SHA256.Create();
                byte[] hashBytes = sha.ComputeHash(stream);
                string computed = BitConverter.ToString(hashBytes)
                    .Replace("-", string.Empty).ToLowerInvariant();
                return string.Equals(computed, expectedSha256.Trim().ToLowerInvariant(),
                    StringComparison.Ordinal);
            }
            catch { return false; }
        }

        // ==================== 启动 Updater ====================

        public static void LaunchUpdater(string zipPath, string version, string notes,
            bool silent = false, bool startMinimized = false)
        {
            string logPath = Path.Combine(Path.GetTempPath(), "ShutdownTimer_Update.log");
            void Log(string msg)
            {
                try
                {
                    File.AppendAllText(logPath,
                        $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {msg}{Environment.NewLine}");
                }
                catch { }
            }

            Log("=== LaunchUpdater 进入 ===");
            Log($"zipPath = {zipPath}, version = {version}");

            if (string.IsNullOrWhiteSpace(zipPath))
                throw new ArgumentException("zip 路径为空", nameof(zipPath));
            if (!File.Exists(zipPath))
                throw new FileNotFoundException("更新包不存在", zipPath);

            string appDir = AppContext.BaseDirectory.TrimEnd('\\', '/');
            Log($"appDir = {appDir}");

            string currentExeName = MainExeName;
            try
            {
                var mainModule = Process.GetCurrentProcess().MainModule;
                if (mainModule != null && !string.IsNullOrEmpty(mainModule.FileName))
                    currentExeName = Path.GetFileName(mainModule.FileName);
            }
            catch { }
            Log($"currentExeName = {currentExeName}");

            // ★ 第一步：在主程序更新前，先把更新程序替换为更新包中的最新版本
            string updaterSrcDir = Path.Combine(appDir, "Updater");
            string updaterExeInSrc = Path.Combine(updaterSrcDir, "ShutdownTimer.Updater.exe");

            Log("正在从更新包提取最新更新程序...");
            try
            {
                ExtractUpdaterFromZip(zipPath, appDir, Log);
            }
            catch (Exception ex)
            {
                Log($"!! 提取更新程序失败（将回退到现有更新程序）: {ex.Message}");
            }

            // ★ 第二步：确认更新程序存在
            Log($"替换后 updaterExeInSrc 存在 = {File.Exists(updaterExeInSrc)}");
            if (!File.Exists(updaterExeInSrc))
            {
                throw new FileNotFoundException(
                    $"更新程序不存在或不完整。\n" +
                    $"查找路径：{updaterExeInSrc}\n" +
                    "请确认更新包中包含了 Updater 子目录。", updaterExeInSrc);
            }

            // 创建临时目录
            string tempDir = Path.Combine(Path.GetTempPath(),
                "ShutdownTimerUpdater_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(tempDir);
            Log($"tempDir = {tempDir}");

            // ★ 第三步：复制最新 Updater 到 %TEMP% 并启动
            try
            {
                foreach (var file in Directory.GetFiles(updaterSrcDir, "*", SearchOption.AllDirectories))
                {
                    string rel = Path.GetRelativePath(updaterSrcDir, file);
                    string dst = Path.Combine(tempDir, rel);
                    string? dstDir = Path.GetDirectoryName(dst);
                    if (!string.IsNullOrEmpty(dstDir))
                        Directory.CreateDirectory(dstDir);
                    File.Copy(file, dst, overwrite: true);
                }
                Log($"最新 Updater 目录已复制到: {tempDir}");
            }
            catch (Exception ex)
            {
                Log($"!! 复制 Updater 目录失败: {ex}");
                throw new InvalidOperationException($"复制 Updater 目录失败: {ex.Message}", ex);
            }

            string updaterTempPath = Path.Combine(tempDir, "ShutdownTimer.Updater.exe");

            // 写更新说明到临时文件，供更新程序显示
            string notesFile = "";
            try
            {
                notesFile = Path.Combine(tempDir, "update_notes.txt");
                File.WriteAllText(notesFile, CleanReleaseNotes(notes));
                Log($"更新说明已写入: {notesFile}");
            }
            catch { notesFile = ""; }

            // 读主题
            string themeMode = "System";
            string accentColor = "#0078d4";
            try
            {
                var cfg = AppConfig.Load();
                if (cfg != null)
                {
                    if (!string.IsNullOrWhiteSpace(cfg.AppTheme)) themeMode = cfg.AppTheme;
                }
            }
            catch { }

            string arguments =
                $"--app-dir \"{appDir}\" " +
                $"--zip \"{zipPath}\" " +
                $"--exe \"{currentExeName}\" " +
                $"--temp-dir \"{tempDir}\" " +
                $"--theme \"{themeMode}\" " +
                $"--accent \"{accentColor}\" " +
                $"--version \"{version}\" " +
                $"--app-name \"{BuildInfo.AppName}\" " +
                (string.IsNullOrWhiteSpace(notesFile) ? "" : $"--notes-file \"{notesFile}\" ") +
                (silent ? "--silent " : "") +
                (startMinimized ? "--start-minimized " : "");

            Log($"启动命令: {updaterTempPath} {arguments}");

            var psi = new ProcessStartInfo
            {
                FileName = updaterTempPath,
                Arguments = arguments,
                UseShellExecute = true,
                WorkingDirectory = tempDir,
                CreateNoWindow = false
            };

            try
            {
                var proc = Process.Start(psi);
                Log($"Process.Start 返回: PID={proc?.Id}");
                if (proc == null)
                {
                    Log("!! Process.Start 返回 null");
                    throw new InvalidOperationException("Process.Start 返回 null");
                }
            }
            catch (Exception ex)
            {
                Log($"!! Process.Start 异常: {ex}");
                throw new InvalidOperationException($"启动更新程序失败: {ex.Message}", ex);
            }

            Log("LaunchUpdater 完成");
        }

        /// <summary>
        /// 静默更新：后台下载、校验并启动无声更新程序；更新完成后新版本以最小化方式启动。
        /// 返回 true 表示已启动更新程序（调用方应退出当前进程）。
        /// </summary>
        public static async Task<bool> RunSilentUpdateAsync(UpdateCheckResult update, CancellationToken ct = default)
        {
            try
            {
                if (update == null || string.IsNullOrWhiteSpace(update.DownloadUrl)) return false;

                var progress = new Progress<UpdateDownloadProgress>(_ => { });
                string zipPath = await DownloadUpdateAsync(update.DownloadUrl!, update.FileSize, progress, ct)
                    .ConfigureAwait(false);

                if (!string.IsNullOrEmpty(update.Sha256))
                {
                    bool ok = await Task.Run(() => VerifySha256(zipPath, update.Sha256)).ConfigureAwait(false);
                    if (!ok)
                    {
                        try { File.Delete(zipPath); } catch { }
                        return false;
                    }
                }

                LaunchUpdater(zipPath, update.LatestVersion ?? "", update.ReleaseNotes ?? "",
                    silent: true, startMinimized: true);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>从更新包中只提取 Updater/ 目录，用最新更新程序替换旧版本。</summary>
        private static void ExtractUpdaterFromZip(string zipPath, string appDir, Action<string> log)
        {
            using var archive = ZipFile.OpenRead(zipPath);
            int count = 0;

            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name)) continue; // 跳过目录项

                string fullName = entry.FullName.Replace('\\', '/');
                if (!fullName.StartsWith("Updater/", StringComparison.OrdinalIgnoreCase)) continue;

                string rel = fullName.Substring("Updater/".Length);
                if (string.IsNullOrWhiteSpace(rel)) continue;

                string destPath = Path.Combine(appDir, "Updater", rel.Replace('/', '\\'));
                string? destDir = Path.GetDirectoryName(destPath);
                if (!string.IsNullOrEmpty(destDir)) Directory.CreateDirectory(destDir);

                try { File.SetAttributes(destPath, FileAttributes.Normal); } catch { }
                entry.ExtractToFile(destPath, overwrite: true);
                count++;
            }

            log($"从更新包提取了 {count} 个更新程序文件到 {Path.Combine(appDir, "Updater")}");
        }

        // ==================== 清理 ====================

        public static void CleanupTempFiles()
        {
            try
            {
                string tempDir = Path.Combine(Path.GetTempPath(), "ShutdownTimerUpdate");
                if (!Directory.Exists(tempDir)) return;

                var cutoff = DateTime.Now.AddHours(-24);
                foreach (var file in Directory.GetFiles(tempDir))
                {
                    try { if (File.GetLastWriteTime(file) < cutoff) File.Delete(file); } catch { }
                }
            }
            catch { }
        }

        public static void CleanupUpdaterTempDirs()
        {
            try
            {
                string tempRoot = Path.GetTempPath();
                if (!Directory.Exists(tempRoot)) return;

                foreach (var dir in Directory.GetDirectories(tempRoot, "ShutdownTimerUpdater_*"))
                {
                    try
                    {
                        if (Directory.GetCreationTime(dir) < DateTime.Now.AddHours(-24))
                            Directory.Delete(dir, true);
                    }
                    catch { }
                }
            }
            catch { }
        }

        public static void CleanupOldBackups()
        {
            try
            {
                string appDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');

                foreach (var dir in Directory.GetDirectories(appDir, "_backup_*"))
                {
                    try
                    {
                        foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                        {
                            try { File.SetAttributes(f, FileAttributes.Normal); } catch { }
                        }
                        Directory.Delete(dir, true);
                    }
                    catch { }
                }

                foreach (var file in Directory.GetFiles(appDir, "*.old_*"))
                {
                    try { File.SetAttributes(file, FileAttributes.Normal); File.Delete(file); }
                    catch { }
                }
            }
            catch { }
        }

        // ==================== 更新完成后弹窗 ====================

        /// <summary>在启动 Updater 前记录本次更新的版本与内容，更新完成后弹出。</summary>
        public static void SavePendingUpdateNotes(string version, string notes)
        {
            try
            {
                string path = GetPendingNotesPath();
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, JsonSerializer.Serialize(new PendingUpdateNotes
                {
                    Version = version,
                    Notes = notes,
                    SavedAt = DateTime.Now
                }));
            }
            catch { }
        }

        /// <summary>读取并清除待展示的更新内容（读取后即删除，保证只弹一次）。</summary>
        public static PendingUpdateNotes? LoadAndClearPendingUpdateNotes()
        {
            try
            {
                string path = GetPendingNotesPath();
                if (!File.Exists(path)) return null;
                var notes = JsonSerializer.Deserialize<PendingUpdateNotes>(File.ReadAllText(path));
                try { File.Delete(path); } catch { }
                return notes;
            }
            catch { return null; }
        }

        /// <summary>去掉更新内容里的 SHA256 注释等非展示内容。</summary>
        public static string CleanReleaseNotes(string? notes)
        {
            if (string.IsNullOrWhiteSpace(notes)) return "";
            return Regex.Replace(notes,
                @"<!--\s*SHA256\s*:\s*[a-fA-F0-9]{64}\s*-->", "",
                RegexOptions.IgnoreCase).Trim();
        }

        private static string GetPendingNotesPath()
            => Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Chronos", "pending_update_notes.json");

        // ==================== 版本解析 ====================

        private static Version? ParseVersion(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = s.Trim();

            if (!Version.TryParse(s, out Version? v))
            {
                var m = Regex.Match(s, @"^(\d+(?:\.\d+){0,3})");
                if (!m.Success) return null;
                if (!Version.TryParse(m.Groups[1].Value, out v)) return null;
            }

            return Normalize(v);
        }
    }
}
