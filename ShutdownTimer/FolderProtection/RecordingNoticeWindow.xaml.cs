using System;
using FolderGuard.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using WinRT.Interop;

namespace FolderGuard;

/// <summary>屏幕正上方的小提示条：检测到录屏软件正在运行时显示。</summary>
public sealed partial class RecordingNoticeWindow : Window
{
    private bool _visible;
    private DispatcherQueueTimer? _topmostTimer;

    public RecordingNoticeWindow()
    {
        InitializeComponent();
        Title = $"{ShutdownTimer.Services.BuildInfo.AppName} · {ShutdownTimer.Services.Loc.T("录制提示")}";
        ShutdownTimer.Services.Localizer.Apply(this.Content as FrameworkElement);

        try
        {
            SystemBackdrop = new DesktopAcrylicBackdrop();

            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.SetBorderAndTitleBar(false, false);
                presenter.IsResizable = false;
                presenter.IsMaximizable = false;
                presenter.IsMinimizable = false;
            }

            PositionAtTopCenter();
            AppWindow.Hide();

            _topmostTimer = DispatcherQueue.CreateTimer();
            _topmostTimer.Interval = TimeSpan.FromSeconds(1.5);
            _topmostTimer.Tick += (_, _) => ReassertTopmost();
            _topmostTimer.Start();
        }
        catch (Exception ex)
        {
            Log.Error("创建录制提示窗口失败", ex);
        }
    }

    public void ShowNotice(string detail)
    {
        try
        {
            DetailText.Text = detail;
            PositionAtTopCenter();
            if (!_visible)
            {
                AppWindow.Show();
                _visible = true;
            }
            ReassertTopmost();
        }
        catch (Exception ex)
        {
            Log.Error("显示录制提示失败", ex);
        }
    }

    public void HideNotice()
    {
        try
        {
            if (!_visible) return;
            AppWindow.Hide();
            _visible = false;
        }
        catch
        {
            // ignore
        }
    }

    private void PositionAtTopCenter()
    {
        try
        {
            IntPtr hwnd = WindowNative.GetWindowHandle(this);
            double scale = Math.Max(1.0, Native.GetDpiForWindow(hwnd) / 96.0);
            int width = (int)(660 * scale);
            int height = (int)(64 * scale);

            DisplayArea? area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
            if (area is null) return;

            RectInt32 work = area.WorkArea;
            int x = work.X + Math.Max(0, (work.Width - width) / 2);
            int y = work.Y + (int)(12 * scale);
            AppWindow.MoveAndResize(new RectInt32(x, y, width, height));
        }
        catch (Exception ex)
        {
            Log.Error("定位录制提示窗口失败", ex);
        }
    }

    private void ReassertTopmost()
    {
        // 录屏停止后 HideNotice 会隐藏窗口；置顶计时器不能在隐藏状态下用 SWP_SHOWWINDOW 把它重新显示。
        if (!_visible) return;
        try
        {
            IntPtr hwnd = WindowNative.GetWindowHandle(this);
            Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
        }
        catch
        {
            // ignore
        }
    }
}
