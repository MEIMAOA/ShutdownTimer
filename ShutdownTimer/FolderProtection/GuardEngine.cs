using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using FolderGuard.Core;
using Microsoft.UI.Dispatching;

namespace FolderGuard;

/// <summary>
/// 保护引擎：轮询资源管理器窗口路径，发现打开受保护文件夹时弹出全屏密码遮罩；
/// 密码正确则解除该窗口的锁，密码错误/取消则让资源管理器返回上一级。
/// </summary>
internal sealed class GuardEngine : IDisposable
{
    private readonly ConfigStore _store;
    private readonly DispatcherQueue _dispatcher;
    private readonly ExplorerShell _shell = new();
    private readonly Dictionary<UnlockKey, DateTime> _unlocked = new();

    private DispatcherQueueTimer? _timer;
    private ExplorerWatcher? _watcher;
    private LockSession? _session;
    private bool _running;
    private bool _checking;
    private volatile bool _recordingActive;

    public GuardEngine(ConfigStore store)
    {
        _store = store;
        _dispatcher = DispatcherQueue.GetForCurrentThread()
            ?? throw new InvalidOperationException("GuardEngine 必须在 UI 线程创建。");
    }

    public bool IsRunning => _running;

    public void Start()
    {
        if (_running) return;
        _running = true;

        _timer = _dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(130);
        _timer.Tick += (_, _) => Tick();
        _timer.Start();

        _watcher = new ExplorerWatcher(_dispatcher, RequestCheck);
        _watcher.Start();

        Log.Info("保护引擎已启动");
        RequestCheck();
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;

        _timer?.Stop();
        _timer = null;
        _watcher?.Dispose();
        _watcher = null;

        if (_session is not null)
        {
            _session.Finished = true;
            _session.Overlay?.CloseAll();
            _session.Overlay?.Dispose();
            _session = null;
        }

        Log.Info("保护引擎已停止");
    }

    /// <summary>配置变化后调用：清空解锁状态并立即重新检查。</summary>
    public void Refresh()
    {
        _unlocked.Clear();
        RequestCheck();
    }

    /// <summary>录屏软件状态变化：开启后把受保护文件夹的上一级目录也纳入保护。</summary>
    public void SetRecordingActive(bool active)
    {
        if (_recordingActive == active) return;
        _recordingActive = active;
        Log.Info(active ? "检测到录屏软件：保护范围扩大到上级目录" : "录屏软件已停止：保护范围恢复");
        RequestCheck();
    }

    /// <summary>托盘“立即重新锁定”：清除所有窗口的临时解锁状态。</summary>
    public void ForceRelock()
    {
        _unlocked.Clear();
        RequestCheck();
    }

    public void RequestCheck()
    {
        if (!_running) return;
        _dispatcher.TryEnqueue(Tick);
    }

    private void Tick()
    {
        if (!_running || _session is not null || _checking) return;
        _checking = true;
        try
        {
            Evaluate();
        }
        catch (Exception ex)
        {
            Log.Error("检查受保护文件夹时出错", ex);
        }
        finally
        {
            _checking = false;
        }
    }

    private void Evaluate()
    {
        if (!_store.IsConfigured) return;

        List<ExplorerWindowInfo> windows = _shell.Snapshot();
        PruneUnlocked(windows);

        IntPtr foreground = Native.GetForegroundWindow();
        Candidate? best = null;

        foreach (ExplorerWindowInfo window in windows)
        {
            string? root = _store.FindProtectedRootForPath(window.Path, _recordingActive);
            if (root is null) continue;
            if (_unlocked.ContainsKey(new UnlockKey(window.Hwnd, root))) continue;

            bool isForeground = window.Hwnd == foreground;
            var candidate = new Candidate(window.Hwnd, window.Path, root, isForeground);
            if (best is null || (isForeground && !best.Value.IsForeground))
            {
                best = candidate;
            }
        }

        if (best is not null)
        {
            StartLock(best.Value);
        }
    }

    private void StartLock(Candidate candidate)
    {
        if (_session is not null) return;

        var session = new LockSession(candidate.Hwnd, candidate.Path, candidate.Root);
        _session = session;

        try
        {
            var overlay = new LockOverlayManager(_dispatcher);
            overlay.PasswordSubmitted += password => { _ = HandlePasswordAsync(session, password); };
            overlay.CancelRequested += () => { _ = HandleCancelAsync(session); };
            session.Overlay = overlay;
            overlay.Show(candidate.Path, candidate.Hwnd);
            Log.Info($"锁定受保护文件夹：{candidate.Path}");
        }
        catch (Exception ex)
        {
            Log.Error("显示密码窗口失败", ex);
            session.Overlay?.Dispose();
            _session = null;
        }
    }

    private async Task HandlePasswordAsync(LockSession session, string password)
    {
        if (!ReferenceEquals(_session, session) || session.Finished) return;
        session.Busy = true;

        bool ok = false;
        try
        {
            ok = await VerifyOffThreadAsync(session.Root, password);
        }
        catch (Exception ex)
        {
            Log.Error("密码验证失败", ex);
        }

        if (!ReferenceEquals(_session, session) || session.Finished) return;

        if (ok)
        {
            session.Finished = true;
            _unlocked[new UnlockKey(session.Hwnd, session.Root)] = DateTime.UtcNow;
            Log.Info($"密码验证通过，允许访问：{session.Path}");
            session.Overlay?.ShowSuccess();
            await DelayOnUiAsync(170);
            EndSession(session);
            RequestCheck();
        }
        else
        {
            Log.Info($"密码错误，返回上一级：{session.Path}");
            session.Overlay?.ShowError(ShutdownTimer.Services.Loc.T("密码错误，正在返回上一级…"));
            await DelayOnUiAsync(520);
            await ReturnToParentAsync(session);
            session.Finished = true;
            EndSession(session);
            RequestCheck();
        }
    }

    private async Task HandleCancelAsync(LockSession session)
    {
        if (!ReferenceEquals(_session, session) || session.Finished) return;
        session.Busy = true;

        Log.Info($"用户取消，返回上一级：{session.Path}");
        session.Overlay?.SetBusy(ShutdownTimer.Services.Loc.T("正在返回上一级…"));
        await DelayOnUiAsync(140);
        await ReturnToParentAsync(session);
        session.Finished = true;
        EndSession(session);
        RequestCheck();
    }

    private async Task ReturnToParentAsync(LockSession session)
    {
        string? current = _shell.FindPathByHwnd(session.Hwnd);
        if (current is null)
        {
            // 资源管理器窗口已关闭。
            return;
        }
        if (!_store.IsProtected(current))
        {
            // 用户已经自行离开受保护区域。
            return;
        }

        string? parent = PathRules.GetParent(current);
        string target = parent ?? "shell:MyComputerFolder";
        bool navigated;
        try
        {
            navigated = _shell.Navigate(session.Hwnd, target);
        }
        catch (Exception ex)
        {
            Log.Error("请求返回上一级失败", ex);
            navigated = false;
        }
        Log.Info($"返回上一级：{current} -> {target}（请求结果：{navigated}）");

        // 等待资源管理器真的离开受保护目录，期间遮罩一直显示，避免内容泄露。
        for (int i = 0; i < 40; i++)
        {
            await DelayOnUiAsync(75);
            string? now = _shell.FindPathByHwnd(session.Hwnd);
            if (now is null || !_store.IsProtected(now)) return;
        }

        // 兜底：资源管理器没有响应导航请求时，新开上一级窗口并关闭旧窗口。
        Log.Warn($"资源管理器未响应返回导航，使用兜底方案：{session.Path}");
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "explorer.exe",
                UseShellExecute = true,
                Arguments = target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)
                    ? target
                    : $"\"{target}\""
            };
            Process.Start(startInfo);
            await DelayOnUiAsync(280);
            Native.PostMessage(session.Hwnd, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        }
        catch (Exception ex)
        {
            Log.Error("兜底返回上一级失败", ex);
        }
    }

    private void PruneUnlocked(List<ExplorerWindowInfo> windows)
    {
        if (_unlocked.Count == 0) return;
        var stale = new List<UnlockKey>();
        foreach (UnlockKey key in _unlocked.Keys)
        {
            ExplorerWindowInfo? window = windows.FirstOrDefault(w => w.Hwnd == key.Hwnd);
            if (window is null || !PathRules.IsUnder(window.Path, key.Root))
            {
                stale.Add(key);
            }
        }
        foreach (UnlockKey key in stale) _unlocked.Remove(key);
    }

    private void EndSession(LockSession session)
    {
        if (!ReferenceEquals(_session, session)) return;
        session.Overlay?.CloseAll();
        session.Overlay?.Dispose();
        _session = null;
    }

    /// <summary>在 UI 线程上延时；await 后继续在 UI 线程执行。</summary>
    private Task DelayOnUiAsync(int milliseconds)
    {
        var tcs = new TaskCompletionSource<object?>();
        DispatcherQueueTimer timer = _dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(milliseconds);
        timer.IsRepeating = false;
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            tcs.TrySetResult(null);
        };
        timer.Start();
        return tcs.Task;
    }

    /// <summary>密码校验放在线程池执行，完成后回到 UI 线程。</summary>
    private Task<bool> VerifyOffThreadAsync(string root, string password)
    {
        var tcs = new TaskCompletionSource<bool>();
        Task.Run(() =>
        {
            bool ok;
            try
            {
                ok = _store.VerifyFolderPassword(root, password);
            }
            catch
            {
                ok = false;
            }
            _dispatcher.TryEnqueue(() => tcs.TrySetResult(ok));
        });
        return tcs.Task;
    }

    public void Dispose()
    {
        Stop();
        _shell.Dispose();
    }

    private sealed class LockSession
    {
        public LockSession(IntPtr hwnd, string path, string root)
        {
            Hwnd = hwnd;
            Path = path;
            Root = root;
        }

        public IntPtr Hwnd { get; }
        public string Path { get; }
        public string Root { get; }
        public LockOverlayManager? Overlay { get; set; }
        public bool Busy { get; set; }
        public bool Finished { get; set; }
    }

    private readonly record struct UnlockKey(IntPtr Hwnd, string Root);
    private readonly record struct Candidate(IntPtr Hwnd, string Path, string Root, bool IsForeground);
}
