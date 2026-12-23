using System;
using FolderGuard.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using ShutdownTimer.Services;
using Windows.Graphics;
using Windows.UI;
using VirtualKey = Windows.System.VirtualKey;

namespace FolderGuard;

/// <summary>
/// 每个显示器一个的全屏、亚克力模糊、置顶密码窗口。主屏窗口显示密码卡片；
/// 其他屏幕只显示“已遮挡”提示。窗口会铺满物理屏幕并定期重新断言置顶。
/// </summary>
public sealed partial class LockWindow : Window
{
    private enum StatusKind { Info, Error, Success }

    private readonly string _folderPath;
    private readonly MonitorInfo _monitor;
    private readonly bool _isCard;
    private readonly IntPtr _hwnd;
    private DispatcherQueueTimer? _topmostTimer;
    private bool _allowClose;
    private bool _busy;
    private bool _cancelRequested;

    public event Action<string>? PasswordSubmitted;
    public event Action? CancelRequested;

    public bool IsCard => _isCard;

    public LockWindow(string folderPath, MonitorInfo monitor, bool isCard)
    {
        InitializeComponent();
        _folderPath = folderPath;
        _monitor = monitor;
        _isCard = isCard;

        // 与其它界面一致：文案按当前语言显示，标题使用当前版本的显示名
        ShutdownTimer.Services.Localizer.Apply(this.Content as FrameworkElement);
        AppTitleText.Text = $"{BuildInfo.AppName} · {Loc.T("文件夹保护")}";

        FolderPathText.Text = folderPath;
        CardHost.Visibility = isCard ? Visibility.Visible : Visibility.Collapsed;
        SecondaryPanel.Visibility = isCard ? Visibility.Collapsed : Visibility.Visible;

        _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        ConfigurePresenter();
        TryEnableAcrylic();
        ApplyBounds();

        AppWindow.Closing += OnClosing;
        Activated += (_, _) => FocusPassword();
        RootGrid.Loaded += (_, _) => FocusPassword();

        _topmostTimer = DispatcherQueue.CreateTimer();
        _topmostTimer.Interval = TimeSpan.FromMilliseconds(450);
        _topmostTimer.Tick += (_, _) => Native.ReassertTopmost(_hwnd);
    }

    private void FocusPassword()
    {
        if (!_isCard) return;
        try
        {
            PasswordInput.Focus(FocusState.Programmatic);
        }
        catch
        {
            // ignore
        }
    }

    /// <summary>窗口激活后多尝试几次聚焦，确保用户可以直接键入密码。</summary>
    private void ScheduleFocus()
    {
        if (!_isCard) return;
        FocusPassword();
        foreach (int delay in new[] { 60, 180, 400 })
        {
            DispatcherQueueTimer timer = DispatcherQueue.CreateTimer();
            timer.Interval = TimeSpan.FromMilliseconds(delay);
            timer.IsRepeating = false;
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                FocusPassword();
            };
            timer.Start();
        }
    }

    private void ConfigurePresenter()
    {
        try
        {
            AppWindow.Title = $"{BuildInfo.AppName} · {Loc.T("文件夹保护")}";
            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.SetBorderAndTitleBar(false, false);
                presenter.IsResizable = false;
                presenter.IsMaximizable = false;
                presenter.IsMinimizable = false;
            }
        }
        catch (Exception ex)
        {
            Log.Error("配置遮罩窗口样式失败", ex);
        }
    }

    /// <summary>受保护界面使用亚克力模糊背景；失败时回退为不透明深色底。</summary>
    private void TryEnableAcrylic()
    {
        try
        {
            SystemBackdrop = new DesktopAcrylicBackdrop();
        }
        catch (Exception ex)
        {
            Log.Error("启用受保护界面亚克力失败，回退为不透明背景", ex);
            RootGrid.Background = new SolidColorBrush(Color.FromArgb(255, 11, 13, 20));
        }
    }

    private void ApplyBounds()
    {
        PixelRect b = _monitor.Bounds;
        try
        {
            AppWindow.MoveAndResize(new RectInt32(b.X, b.Y, b.Width, b.Height));
        }
        catch (Exception ex)
        {
            Log.Error("设置遮罩窗口位置失败", ex);
        }
    }

    public void ShowOverlay()
    {
        try
        {
            Activate();
            PixelRect b = _monitor.Bounds;
            Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, b.X, b.Y, b.Width, b.Height,
                Native.SWP_SHOWWINDOW);
            Native.MakeOverlayWindow(_hwnd);
            Native.MakeToolWindow(_hwnd);
            if (_isCard) BringToForeground();
            ScheduleFocus();
            _topmostTimer?.Start();
        }
        catch (Exception ex)
        {
            Log.Error("显示遮罩窗口失败", ex);
        }
    }

    public void BringToForeground()
    {
        try
        {
            Activate();
            Native.ForceForeground(_hwnd);
            if (_isCard)
            {
                PasswordInput.Focus(FocusState.Programmatic);
            }
        }
        catch (Exception ex)
        {
            Log.Error("激活遮罩窗口失败", ex);
        }
    }

    public void SetBusy(string message)
    {
        SetStatus(message, StatusKind.Info);
        SetControlsEnabled(false);
        _busy = true;
    }

    public void ShowError(string message)
    {
        SetStatus(message, StatusKind.Error);
        SetControlsEnabled(false);
        _busy = true;
    }

    public void ShowSuccess()
    {
        SetStatus(Loc.T("密码正确，正在解锁…"), StatusKind.Success);
        SetControlsEnabled(false);
        _busy = true;
    }

    private static Brush ThemeBrush(string key)
        => Application.Current.Resources[key] as Brush ?? new SolidColorBrush(Microsoft.UI.Colors.Gray);

    private void SetStatus(string message, StatusKind kind)
    {
        try
        {
            StatusText.Text = message;
            StatusText.Foreground = kind switch
            {
                StatusKind.Error => ThemeBrush("SystemFillColorCriticalBrush"),
                StatusKind.Success => ThemeBrush("SystemFillColorSuccessBrush"),
                _ => ThemeBrush("TextFillColorSecondaryBrush")
            };
        }
        catch
        {
            // ignore
        }
    }

    private void SetControlsEnabled(bool enabled)
    {
        PasswordInput.IsEnabled = enabled;
        UnlockButton.IsEnabled = enabled;
        CancelButton.IsEnabled = enabled;
    }

    private void Submit()
    {
        if (_busy || !_isCard) return;

        string password = PasswordInput.Password;
        if (string.IsNullOrEmpty(password))
        {
            SetStatus(Loc.T("请输入访问密码"), StatusKind.Info);
            PasswordInput.Focus(FocusState.Programmatic);
            return;
        }

        _busy = true;
        SetControlsEnabled(false);
        SetStatus(Loc.T("正在验证密码…"), StatusKind.Info);
        PasswordSubmitted?.Invoke(password);
    }

    private void RequestCancel()
    {
        if (_busy || _cancelRequested || _allowClose) return;
        _cancelRequested = true;
        _busy = true;
        SetControlsEnabled(false);
        SetStatus(Loc.T("正在返回上一级…"), StatusKind.Info);
        CancelRequested?.Invoke();
    }

    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_allowClose) return;
        args.Cancel = true;
        RequestCancel();
    }

    private void RootGrid_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            RequestCancel();
        }
    }

    private void PasswordInput_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            Submit();
        }
    }

    private void UnlockButton_Click(object sender, RoutedEventArgs e) => Submit();

    private void CancelButton_Click(object sender, RoutedEventArgs e) => RequestCancel();

    public void CloseOverlay()
    {
        try
        {
            _allowClose = true;
            _topmostTimer?.Stop();
            _topmostTimer = null;
            Close();
        }
        catch (Exception ex)
        {
            Log.Error("关闭遮罩窗口失败", ex);
        }
    }
}
