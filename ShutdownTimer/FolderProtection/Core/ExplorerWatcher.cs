using System;
using System.Threading;
using Microsoft.UI.Dispatching;

namespace FolderGuard.Core;

/// <summary>
/// 监听资源管理器相关窗口事件（前台切换、窗口/视图显示），用于尽快触发路径检查，
/// 让全屏遮罩在导航发生后尽可能早地出现。
/// </summary>
internal sealed class ExplorerWatcher : IDisposable
{
    private readonly DispatcherQueue _dispatcher;
    private readonly Action _activity;
    private Native.WinEventDelegate? _callback;
    private IntPtr _foregroundHook;
    private IntPtr _showHook;
    private int _scheduled;

    public ExplorerWatcher(DispatcherQueue dispatcher, Action activity)
    {
        _dispatcher = dispatcher;
        _activity = activity;
    }

    public void Start()
    {
        if (_callback is not null) return;
        _callback = OnWinEvent;
        _foregroundHook = Native.SetWinEventHook(
            Native.EVENT_SYSTEM_FOREGROUND, Native.EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero, _callback, 0, 0,
            Native.WINEVENT_OUTOFCONTEXT | Native.WINEVENT_SKIPOWNPROCESS);
        _showHook = Native.SetWinEventHook(
            Native.EVENT_OBJECT_SHOW, Native.EVENT_OBJECT_SHOW,
            IntPtr.Zero, _callback, 0, 0,
            Native.WINEVENT_OUTOFCONTEXT | Native.WINEVENT_SKIPOWNPROCESS);
    }

    private void OnWinEvent(IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
        int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        try
        {
            if (hwnd == IntPtr.Zero) return;
            if (!IsExplorerRelated(hwnd)) return;

            // 合并短时间内的重复事件，避免频繁 COM 枚举。
            if (Interlocked.Exchange(ref _scheduled, 1) != 0) return;
            _dispatcher.TryEnqueue(() =>
            {
                Volatile.Write(ref _scheduled, 0);
                try { _activity(); } catch (Exception ex) { Log.Error("资源管理器事件处理失败", ex); }
            });
        }
        catch
        {
            // 钩子回调中绝不抛出异常。
        }
    }

    private static bool IsExplorerRelated(IntPtr hwnd)
    {
        string className = Native.GetWindowClassName(hwnd);
        if (IsExplorerClass(className)) return true;

        IntPtr root = Native.GetAncestor(hwnd, Native.GA_ROOT);
        if (root == IntPtr.Zero || root == hwnd) return false;
        return IsExplorerClass(Native.GetWindowClassName(root));
    }

    private static bool IsExplorerClass(string className) =>
        className.Equals("CabinetWClass", StringComparison.OrdinalIgnoreCase) ||
        className.Equals("ExploreWClass", StringComparison.OrdinalIgnoreCase);

    public void Dispose()
    {
        if (_foregroundHook != IntPtr.Zero)
        {
            Native.UnhookWinEvent(_foregroundHook);
            _foregroundHook = IntPtr.Zero;
        }
        if (_showHook != IntPtr.Zero)
        {
            Native.UnhookWinEvent(_showHook);
            _showHook = IntPtr.Zero;
        }
        _callback = null;
    }
}
