using System;
using System.IO;
using System.Linq;
using ShutdownTimer.Services;

namespace ShutdownTimer
{
    public partial class App : Microsoft.UI.Xaml.Application
    {
        private Microsoft.UI.Xaml.Window? _window;
        private static App? _current;
        private static Microsoft.UI.Dispatching.DispatcherQueue? _dispatcher;

        public App()
        {
            _current = this;
            this.InitializeComponent();

            // ★ 捕获 XAML 层的未处理异常
            this.UnhandledException += (s, e) =>
            {
                try
                {
                    string logPath = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                        "ShutdownTimer_xaml_crash.log");
                    File.WriteAllText(logPath,
                        $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]\n" +
                        $"系统版本: {Environment.OSVersion}\n" +
                        $"XAML 异常: {e.Message}\n\n" +
                        $"详细: {e.Exception}");
                }
                catch { }
            };
        }

        protected override void OnLaunched(
            Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            _dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

            var cmdArgs = Environment.GetCommandLineArgs();

            bool silent = cmdArgs.Any(a => a.Equals("/silent", StringComparison.OrdinalIgnoreCase));
            bool guardian = cmdArgs.Any(a => a.Equals("--guardian", StringComparison.OrdinalIgnoreCase));

            // 守护进程模式（教育分支版）：只运行看门狗，不显示主窗口
            if (guardian)
            {
                ProcessGuard.StartAsGuardian();
                GuardianRunner.Run();
                return;
            }

            // FolderGuard 的保护引擎已内置：在主进程 UI 线程启动，守护子进程不重复启动。
            FolderProtectionService.Initialize();

            // Windows 通知（Toast）
            NotificationService.Initialize();

            // 主进程：教育分支版启动进程守护
            ProcessGuard.StartAsMain();

            if (silent)
            {
                SilentRunner.Run();
            }
            else
            {
                _window = new MainWindow();
                _window.Activate();

                // 静默更新完成后：以最小化方式启动
                if (cmdArgs.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase)))
                    ((MainWindow)_window).StartMinimized();
            }
        }

        /// <summary>其它实例请求显示主窗口（例如当前只有 /silent 后台实例时）。</summary>
        public static void RequestShowMainWindow()
        {
            var app = _current;
            var dispatcher = _dispatcher;
            if (app is null || dispatcher is null) return;
            dispatcher.TryEnqueue(() =>
            {
                try { app.ShowMainWindowCore(); } catch { }
            });
        }

        private void ShowMainWindowCore()
        {
            if (_window is MainWindow mw)
            {
                mw.RestoreWindow();
                return;
            }

            _window = new MainWindow();
            _window.Activate();
        }
    }
}
