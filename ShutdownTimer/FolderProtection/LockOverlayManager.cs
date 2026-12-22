using System;
using System.Collections.Generic;
using System.Linq;
using FolderGuard.Core;
using Microsoft.UI.Dispatching;

namespace FolderGuard;

/// <summary>
/// 管理当前一次“锁定会话”的所有显示器遮罩窗口。
/// </summary>
internal sealed class LockOverlayManager : IDisposable
{
    private readonly DispatcherQueue _dispatcher;
    private readonly List<LockWindow> _windows = new();
    private bool _closed;

    public event Action<string>? PasswordSubmitted;
    public event Action? CancelRequested;

    public LockOverlayManager(DispatcherQueue dispatcher)
    {
        _dispatcher = dispatcher;
    }

    public bool IsOpen => _windows.Count > 0;

    private LockWindow? CardWindow => _windows.FirstOrDefault(w => w.IsCard);

    public void Show(string folderPath, IntPtr targetHwnd)
    {
        List<MonitorInfo> monitors = Native.GetMonitors();
        MonitorInfo? target = Native.GetMonitorFromWindow(targetHwnd);
        int cardIndex = target is not null
            ? monitors.FindIndex(m => m == target)
            : -1;
        if (cardIndex < 0) cardIndex = monitors.FindIndex(m => m.IsPrimary);
        if (cardIndex < 0) cardIndex = 0;

        for (int i = 0; i < monitors.Count; i++)
        {
            var window = new LockWindow(folderPath, monitors[i], isCard: i == cardIndex);
            window.PasswordSubmitted += OnPasswordSubmitted;
            window.CancelRequested += OnCancelRequested;
            _windows.Add(window);
        }

        foreach (LockWindow window in _windows)
        {
            window.ShowOverlay();
        }

        CardWindow?.BringToForeground();
        KeyboardBlocker.Install();
        Log.Info($"显示全屏密码遮罩：{folderPath}（{_windows.Count} 块屏幕）");
    }

    private void OnPasswordSubmitted(string password) => PasswordSubmitted?.Invoke(password);

    private void OnCancelRequested() => CancelRequested?.Invoke();

    public void SetBusy(string message) => CardWindow?.SetBusy(message);

    public void ShowError(string message) => CardWindow?.ShowError(message);

    public void ShowSuccess() => CardWindow?.ShowSuccess();

    public void CloseAll()
    {
        if (_closed) return;
        _closed = true;
        foreach (LockWindow window in _windows)
        {
            try { window.CloseOverlay(); } catch { /* ignore */ }
        }
        _windows.Clear();
        KeyboardBlocker.Uninstall();
        Log.Info("已关闭密码遮罩");
    }

    public void Dispose() => CloseAll();
}
