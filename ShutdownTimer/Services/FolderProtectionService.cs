using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FolderGuard;
using FolderGuard.Core;
using Microsoft.UI.Dispatching;

namespace ShutdownTimer.Services
{
    /// <summary>
    /// ShutdownTimer 内置的文件夹访问保护宿主。
    /// 它把原先独立的 MEIMAO-A FolderGuard 保护引擎、加密配置仓库与录屏检测
    /// 运行在 ShutdownTimer 主进程内，三个版本共用同一套实现。
    /// </summary>
    public sealed class FolderProtectionService
    {
        private static readonly object Gate = new();
        private static FolderProtectionService? _current;
        private static bool _initializationAttempted;

        private readonly DispatcherQueue _dispatcher;
        private readonly GuardEngine _engine;
        private System.Threading.Timer? _recordingTimer;
        private RecordingNoticeWindow? _recordingNotice;
        private volatile bool _recordingActive;
        private IReadOnlyList<string> _recordingProcesses = Array.Empty<string>();
        private bool _disposed;
        private volatile bool _accessUnlocked;
        private volatile byte[]? _vaultKey;
        private System.Threading.Timer? _autoRelockTimer;

        public static FolderProtectionService? Current
        {
            get { lock (Gate) return _current; }
        }

        /// <summary>保护状态、受保护文件夹或密码发生变化时在 UI 线程触发。</summary>
        public event Action? StateChanged;

        public ConfigStore Store { get; }
        public bool IsRecordingActive => _recordingActive;
        public IReadOnlyList<string> RecordingProcesses => _recordingProcesses;

        private FolderProtectionService(DispatcherQueue dispatcher)
        {
            _dispatcher = dispatcher;
            // 可选：自动化测试时用独立配置文件，不触碰正式用户受保护的配置和加密目录。
            string? testConfig = Environment.GetEnvironmentVariable("SHUTDOWNTIMER_FOLDERGUARD_CONFIG");
            Store = string.IsNullOrWhiteSpace(testConfig) ? new ConfigStore() : new ConfigStore(testConfig);
            _engine = new GuardEngine(Store);
        }

        /// <summary>在 ShutdownTimer 的主 UI 线程调用（守护子进程不调用）。</summary>
        public static FolderProtectionService? Initialize()
        {
            lock (Gate)
            {
                if (_current is not null) return _current;
                if (_initializationAttempted) return null;
                _initializationAttempted = true;

                try
                {
                    DispatcherQueue? dispatcher = DispatcherQueue.GetForCurrentThread();
                    if (dispatcher is null)
                    {
                        Log.Warn("文件夹保护未启动：无法取得 UI 调度队列");
                        return null;
                    }

                    var service = new FolderProtectionService(dispatcher);
                    service.Start();
                    _current = service;
                    Log.Info($"ShutdownTimer 内置文件夹保护已启动（{service.Store.FolderCount} 个受保护文件夹）");
                    return service;
                }
                catch (Exception ex)
                {
                    Log.Error("启动内置文件夹保护失败", ex);
                    return null;
                }
            }
        }

        private void Start()
        {
            Store.Load();

            // 与独立版 FolderGuard 相同：默认配置目录 / 配置副本加 ACL。
            if (Store.UsesProtectedStorage)
            {
                ConfigProtector.ProtectDirectory(AppPaths.ConfigDir);
                ConfigProtector.ProtectFile(AppPaths.DefaultConfigPath);
                ConfigProtector.ProtectFile(AppPaths.DefaultBackupPath);
            }

            _engine.Start();

            // 启动即硬锁定（移除当前用户 ACL）。EFS + ACL 状态是持久的；
            // 已锁定的文件夹不能再调用 Enable（icacls 会因为 ACL 已移除而失败/卡住）。
            List<string> protectedFolders = Store.Config.ProtectedFolders.ToList();
            if (protectedFolders.Count > 0)
            {
                _ = System.Threading.Tasks.Task.Run(() =>
                {
                    foreach (string folder in protectedFolders)
                    {
                        try
                        {
                            if (!Directory.Exists(folder)) continue;
                            if (!FolderProtectionEnhancer.LockAccess(folder, out string lockError) && !string.IsNullOrEmpty(lockError))
                                Log.Warn($"启动时锁定访问失败（{folder}）：{lockError}");
                        }
                        catch (Exception ex)
                        {
                            Log.Warn($"启动时锁定访问异常（{folder}）：{ex.Message}");
                        }
                    }
                });
            }

            // 录屏软件检测：发现 OBS 等录制软件时扩大保护范围并显示顶部提示。
            _recordingTimer = new System.Threading.Timer(_ => CheckRecordingState(), null,
                TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(2));
        }

        private void CheckRecordingState()
        {
            if (_disposed) return;
            try
            {
                RecordingDetection detection = RecordingDetector.Detect();
                bool changed = detection.Active != _recordingActive ||
                               !detection.Processes.SequenceEqual(_recordingProcesses, StringComparer.OrdinalIgnoreCase);
                if (!changed) return;

                _recordingProcesses = detection.Processes.ToList();
                _dispatcher.TryEnqueue(() => ApplyRecordingState(detection));
            }
            catch (Exception ex)
            {
                Log.Warn($"录屏软件检测失败：{ex.Message}");
            }
        }

        private void ApplyRecordingState(RecordingDetection detection)
        {
            if (_disposed) return;
            try
            {
                _recordingActive = detection.Active;
                _engine.SetRecordingActive(detection.Active);
                if (detection.Active)
                {
                    _recordingNotice ??= new RecordingNoticeWindow();
                    _recordingNotice.ShowNotice(
                        string.Format(Loc.T("录制进程：{0} · 保护已扩大到受保护文件夹的上级目录"), string.Join("、", detection.Processes)));
                }
                else
                {
                    _recordingNotice?.HideNotice();
                }
                StateChanged?.Invoke();
            }
            catch (Exception ex)
            {
                Log.Error("应用录屏状态失败", ex);
            }
        }

        /// <summary>配置写入成功后调用：刷新保护引擎并通知界面。</summary>
        public void NotifyChanged()
        {
            if (_disposed) return;
            _engine.Refresh();
            StateChanged?.Invoke();
        }

        /// <summary>保存配置并立即生效；失败时抛出 ConfigSaveException 供页面提示。</summary>
        public void SaveAndRefresh()
        {
            Store.Save();
            NotifyChanged();
        }

        public bool VerifyPassword(string? password) => Store.VerifyPassword(password);

        /// <summary>清除所有资源管理器窗口的临时解锁状态，下一次打开受保护目录需重新输入密码。</summary>
        public void RelockAll()
        {
            if (_disposed) return;
            _engine.ForceRelock();
            StateChanged?.Invoke();
        }

        // ==================== A + B：硬锁定 + 密码派生密钥加密 ====================

        public bool IsAccessUnlocked => _accessUnlocked;

        private byte[] GetOrCreateVaultSalt()
        {
            byte[]? salt = null;
            try
            {
                if (!string.IsNullOrEmpty(Store.Config.VaultSalt))
                    salt = Convert.FromBase64String(Store.Config.VaultSalt);
            }
            catch { salt = null; }

            if (salt is null || salt.Length != VaultCrypto.SaltSize)
            {
                salt = VaultCrypto.NewSalt();
                Store.Config.VaultSalt = Convert.ToBase64String(salt);
                try { Store.Save(); } catch { }
            }
            return salt;
        }

        public byte[] DeriveVaultKey(string password) => VaultCrypto.DeriveKey(password, GetOrCreateVaultSalt());

        /// <summary>页面验证访问密码通过后调用：把密码派生密钥缓存在内存中（尚未解锁访问）。</summary>
        public void SetSessionPassword(string password)
        {
            try { _vaultKey = DeriveVaultKey(password); } catch { }
        }

        /// <summary>用已缓存的密码派生密钥解密所有受保护文件夹并恢复 ACL（解锁访问）。</summary>
        public async Task<(bool ok, string error)> UnlockAccessAsync()
        {
            byte[]? key = _vaultKey;
            if (key == null) return (false, "尚未验证访问密码，请重新进入文件夹保护页面。");
            if (_accessUnlocked) return (true, "");

            // 按路径长度升序：先解锁父目录，子目录才可访问。
            var folders = Store.Config.ProtectedFolders.OrderBy(x => x.Length).ToList();
            var result = await Task.Run(() =>
            {
                foreach (string folder in folders)
                {
                    try
                    {
                        // 先恢复 ACL（硬锁定的文件夹 Directory.Exists 会返回 false，不能据此跳过）
                        if (!FolderProtectionEnhancer.UnlockAccess(folder, out string e))
                        {
                            if (!Directory.Exists(folder)) continue;   // 文件夹已不存在 → 跳过
                            return (false, e);
                        }
                        if (!Directory.Exists(folder)) continue;
                        var d = VaultCrypto.DecryptFolder(folder, key);
                        if (d.Failed > 0) return (false, d.LastError ?? "解密失败");
                    }
                    catch (Exception ex) { return (false, ex.Message); }
                }
                return (true, "");
            });

            if (!result.Item1) return result;

            _accessUnlocked = true;
            try { _engine.Stop(); } catch { }
            StartAutoRelock();
            StateChanged?.Invoke();
            Log.Info("已用密码派生密钥解锁访问");
            return result;
        }

        /// <summary>重新锁定：用密码派生密钥加密所有受保护文件夹，并移除当前用户的 ACL 访问。</summary>
        public async Task<(bool ok, string error)> RelockAccessAsync()
        {
            if (!_accessUnlocked) return (true, "");
            byte[]? key = _vaultKey;
            if (key == null) return (false, "缺少密钥，无法加密。");

            var folders = Store.Config.ProtectedFolders.OrderBy(x => x.Length).ToList();
            var result = await Task.Run(() =>
            {
                string firstError = "";
                bool allOk = true;
                foreach (string folder in folders)
                {
                    try
                    {
                        if (!Directory.Exists(folder)) continue;
                        var r = VaultCrypto.EncryptFolder(folder, key);
                        if (r.Failed > 0) { allOk = false; firstError = r.LastError ?? "加密失败"; }
                        if (!FolderProtectionEnhancer.LockAccess(folder, out string e)) { allOk = false; firstError = e; }
                    }
                    catch (Exception ex) { allOk = false; firstError = ex.Message; }
                }
                return (allOk, firstError);
            });

            _accessUnlocked = false;
            StopAutoRelock();
            try { _engine.Start(); _engine.ForceRelock(); } catch { }
            StateChanged?.Invoke();
            Log.Info("已重新锁定访问：" + (result.Item1 ? "加密完成" : result.Item2));
            return result;
        }

        /// <summary>
        /// 新加入的受保护文件夹：在后台用密码派生密钥加密文件内容并移除当前用户 ACL。
        /// 解锁期间跳过（保持明文可用，下次重新锁定时再加密）。
        /// </summary>
        public bool EncryptAndLockFolder(string folder, out string error)
        {
            error = "";
            if (_accessUnlocked) return true;
            byte[]? key = _vaultKey;
            if (key == null) { error = "尚未验证访问密码，无法加密。"; return false; }
            try
            {
                var r = VaultCrypto.EncryptFolder(folder, key);
                if (r.Failed > 0) { error = r.LastError ?? "加密失败"; return false; }
                if (!FolderProtectionEnhancer.LockAccess(folder, out string e)) { error = e; return false; }
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        /// <summary>移除受保护文件夹前：用内存中的密钥解密（若已加密）。</summary>
        public bool DecryptFolderWithSessionKey(string folder, out string error)
        {
            error = "";
            byte[]? key = _vaultKey;
            if (key == null) return true;
            try
            {
                var r = VaultCrypto.DecryptFolder(folder, key);
                if (r.Failed > 0) { error = r.LastError ?? "解密失败"; return false; }
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        /// <summary>修改访问密码后：用新密码重新派生密钥并重加密（已加密时）。</summary>
        public async Task<(bool ok, string error)> ReKeyVaultAsync(string newPassword)
        {
            try
            {
                byte[] newKey = DeriveVaultKey(newPassword);
                byte[]? oldKey = _vaultKey;
                if (oldKey == null || _accessUnlocked)
                {
                    _vaultKey = newKey;
                    return (true, "");
                }

                var folders = Store.Config.ProtectedFolders.OrderBy(x => x.Length).ToList();
                var result = await Task.Run(() =>
                {
                    foreach (string folder in folders)
                    {
                        try
                        {
                            if (!Directory.Exists(folder)) continue;
                            var d = VaultCrypto.DecryptFolder(folder, oldKey);
                            if (d.Failed > 0) return (false, d.LastError ?? "解密失败");
                            var e = VaultCrypto.EncryptFolder(folder, newKey);
                            if (e.Failed > 0) return (false, e.LastError ?? "加密失败");
                            FolderProtectionEnhancer.LockAccess(folder, out _);
                        }
                        catch (Exception ex) { return (false, ex.Message); }
                    }
                    return (true, "");
                });
                if (!result.Item1) return result;
                _vaultKey = newKey;
                return result;
            }
            catch (Exception ex) { return (false, ex.Message); }
        }

        private void StartAutoRelock()
        {
            StopAutoRelock();
            _autoRelockTimer = new System.Threading.Timer(_ =>
            {
                _dispatcher.TryEnqueue(async () =>
                {
                    try { if (_accessUnlocked) await RelockAccessAsync(); } catch { }
                });
            }, null, TimeSpan.FromMinutes(10), Timeout.InfiniteTimeSpan);
        }

        private void StopAutoRelock()
        {
            try { _autoRelockTimer?.Dispose(); } catch { }
            _autoRelockTimer = null;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _recordingTimer?.Dispose(); } catch { }
            try { _recordingNotice?.HideNotice(); _recordingNotice?.Close(); } catch { }
            try { _engine.Stop(); _engine.Dispose(); } catch (Exception ex) { Log.Error("停止文件夹保护引擎失败", ex); }
            lock (Gate)
            {
                if (ReferenceEquals(_current, this)) _current = null;
            }
            Log.Info("ShutdownTimer 内置文件夹保护已停止");
        }
    }
}
