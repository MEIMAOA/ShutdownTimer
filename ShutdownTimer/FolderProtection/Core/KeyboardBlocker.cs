using System;
using System.Runtime.InteropServices;

namespace FolderGuard.Core;

/// <summary>
/// 密码遮罩显示期间拦截任务切换快捷键，避免通过 Alt+Tab / Win+Tab 缩略图看到资源管理器内容。
/// 只拦截少量组合键，普通输入（包括密码）不受影响。
/// </summary>
internal static class KeyboardBlocker
{
    private static IntPtr _hook;
    private static Native.HookProc? _callback;
    private static int _installCount;

    public static void Install()
    {
        _installCount++;
        if (_hook != IntPtr.Zero) return;

        _callback = HookCallback;
        _hook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _callback,
            Native.GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero)
        {
            Log.Warn($"安装键盘钩子失败：{Marshal.GetLastWin32Error()}");
        }
    }

    public static void Uninstall()
    {
        if (_installCount > 0) _installCount--;
        if (_installCount > 0) return;
        if (_hook != IntPtr.Zero)
        {
            Native.UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
        _callback = null;
    }

    private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (nCode >= 0 && (wParam == Native.WM_KEYDOWN || wParam == Native.WM_SYSKEYDOWN))
            {
                int vk = Marshal.ReadInt32(lParam);
                bool alt = (Native.GetAsyncKeyState(Native.VK_MENU) & 0x8000) != 0;
                bool ctrl = (Native.GetAsyncKeyState(Native.VK_CONTROL) & 0x8000) != 0;
                bool win = (Native.GetAsyncKeyState(Native.VK_LWIN) & 0x8000) != 0 ||
                           (Native.GetAsyncKeyState(Native.VK_RWIN) & 0x8000) != 0;

                bool block = (alt && (vk == Native.VK_TAB || vk == Native.VK_ESCAPE)) ||
                             (win && vk == Native.VK_TAB) ||
                             (ctrl && vk == Native.VK_ESCAPE);
                if (block) return new IntPtr(1);
            }
        }
        catch
        {
            // ignore
        }
        return Native.CallNextHookEx(_hook, nCode, wParam, lParam);
    }
}
