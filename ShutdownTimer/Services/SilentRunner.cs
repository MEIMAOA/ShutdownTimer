using System;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace ShutdownTimer.Services
{
    /// <summary>
    /// 静默模式：创建一个隐藏窗口用于维持消息循环和托盘图标，
    /// 并在进程内启动自定时调度器（关机/重启/休眠由程序自己计时）。
    /// </summary>
    public static class SilentRunner
    {
        private static Window? _holderWindow;
        private static DispatcherQueueTimer? _timer;

        public static void Run()
        {
            // 创建一个隐藏窗口，保证 WinUI 消息循环不退出、托盘图标可用
            _holderWindow = new Window
            {
                Title = "ShutdownTimer Background"
            };
            // 不调用 Activate()；再显式强制隐藏，防止被意外显示
            HiddenWindowHelper.EnsureHidden(_holderWindow);

            StartScheduleTimer(_holderWindow.DispatcherQueue);

            // 教育分支版/定制版：启动软件拦截
            try { SoftwareBlocker.Start(); } catch { }

            // 教育分支版/定制版：全局 Alt+L 退出（静默模式也要可用）
            if (BuildInfo.HasEduFeatures)
            {
                try
                {
                    IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(_holderWindow);
                    GlobalHotkey.Register(hwnd,
                        () => _holderWindow?.DispatcherQueue.TryEnqueue(() => ProcessGuard.ExitGracefully()));
                }
                catch { }
            }

            // 开机自启动（/silent）后：若开启了「静默更新」，在后台检查更新，检测到就后台更新
            StartSilentUpdateCheck(_holderWindow.DispatcherQueue);
        }

        /// <summary>开机自启动后的后台更新检查：检测到新版本时在后台下载并静默安装。</summary>
        private static void StartSilentUpdateCheck(DispatcherQueue dispatcher)
        {
            _ = System.Threading.Tasks.Task.Run(async () =>
            {
                try
                {
                    await System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(20));
                    if (!AppConfig.Load().SilentUpdate) return;

                    var update = await UpdateService.CheckForUpdateAsync();
                    if (update == null || !update.HasUpdate || !string.IsNullOrEmpty(update.ErrorMessage)) return;

                    bool launched = await UpdateService.RunSilentUpdateAsync(update);
                    if (!launched)
                    {
                        NotificationService.Show(Loc.T("更新失败"), Loc.T("静默更新失败，已回退到手动更新提示。"));
                        return;
                    }

                    try { LinkedGuard.MarkExited(); } catch { }
                    dispatcher.TryEnqueue(() =>
                    {
                        try { Application.Current.Exit(); } catch { }
                    });
                }
                catch { }
            });
        }

        private static void StartScheduleTimer(DispatcherQueue dispatcher)
        {
            try
            {
                _timer = dispatcher.CreateTimer();
                _timer.Interval = TimeSpan.FromSeconds(10);
                _timer.IsRepeating = true;
                _timer.Tick += (s, e) =>
                {
                    try { ShutdownScheduler.Tick(); } catch { }
                    try { SoftwareBlocker.Tick(); } catch { }
                    try { ProcessGuard.MainTick(); } catch { }
                };
                _timer.Start();
            }
            catch { }
        }
    }
}
