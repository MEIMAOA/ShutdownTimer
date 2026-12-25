using System;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace ShutdownTimer.Services
{
    /// <summary>
    /// Windows 通知（右下角 Toast）。优先使用 Windows App SDK 的 AppNotification；
    /// 注册 / 发送失败时回退到托盘气泡（Shell_NotifyIcon）。
    /// </summary>
    public static class NotificationService
    {
        private static readonly object Gate = new();
        private static bool _initialized;
        private static bool _appNotificationsOk;

        public static void Initialize()
        {
            if (_initialized) return;
            lock (Gate)
            {
                if (_initialized) return;
                _initialized = true;
                try
                {
                    AppNotificationManager.Default.Register();
                    _appNotificationsOk = true;
                }
                catch
                {
                    _appNotificationsOk = false;
                }
            }
        }

        /// <summary>显示一条 Windows 通知。</summary>
        public static void Show(string title, string message)
        {
            try
            {
                Initialize();
                if (_appNotificationsOk)
                {
                    var notification = new AppNotificationBuilder()
                        .AddText(title ?? "")
                        .AddText(message ?? "")
                        .BuildNotification();
                    AppNotificationManager.Default.Show(notification);
                    return;
                }
            }
            catch
            {
                _appNotificationsOk = false;
            }

            try { TrayIcon.TryShowBalloon(title ?? "", message ?? ""); } catch { }
        }
    }
}
