using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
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

            // 启动时为已启用增强保护的目录重新应用 EFS + ACL（在后台线程执行，避免阻塞 UI）。
            List<string> enhanced = Store.Config.EnhancedFolders.ToList();
            if (enhanced.Count > 0)
            {
                _ = System.Threading.Tasks.Task.Run(() =>
                {
                    foreach (string folder in enhanced)
                    {
                        try
                        {
                            if (!FolderProtectionEnhancer.Enable(folder, out string error) && !string.IsNullOrEmpty(error))
                                Log.Warn($"启动时增强保护失败（{folder}）：{error}");
                        }
                        catch (Exception ex)
                        {
                            Log.Warn($"启动时增强保护异常（{folder}）：{ex.Message}");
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
