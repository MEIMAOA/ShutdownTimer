using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ShutdownTimer.Services
{
    /// <summary>定制版密码：首次启动设置，退出/更新时验证。</summary>
    public static class PasswordService
    {
        public static bool IsSet => !string.IsNullOrEmpty(AppConfig.Load().PasswordHash);

        public static void SetPassword(string password)
        {
            var c = AppConfig.Load();
            c.PasswordHash = Hash(password);
            c.Save();
        }

        public static bool Verify(string password)
            => !string.IsNullOrEmpty(password)
               && string.Equals(Hash(password), AppConfig.Load().PasswordHash, StringComparison.OrdinalIgnoreCase);

        private static string Hash(string password)
        {
            using var sha = SHA256.Create();
            byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(password ?? ""));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }

        /// <summary>首次启动：设置密码（两次输入一致，至少 4 位）。</summary>
        public static async Task<bool> PromptToSetAsync(XamlRoot xamlRoot)
        {
            var pwd = new PasswordBox { PlaceholderText = Loc.T("设置密码（至少 4 位）"), MaxLength = 64 };
            var confirm = new PasswordBox { PlaceholderText = Loc.T("再次输入密码"), MaxLength = 64 };
            var panel = new StackPanel { Spacing = 10 };
            panel.Children.Add(pwd);
            panel.Children.Add(confirm);

            var dialog = new ContentDialog
            {
                Title = Loc.T("设置密码"),
                Content = panel,
                PrimaryButtonText = Loc.T("确定"),
                CloseButtonText = Loc.T("取消"),
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = xamlRoot
            };

            while (true)
            {
                var result = await dialog.ShowAsync();
                if (result != ContentDialogResult.Primary) return false;

                string p1 = pwd.Password;
                string p2 = confirm.Password;
                if (p1.Length < 4)
                {
                    await ShowErrorAsync(xamlRoot, Loc.T("密码至少 4 位"));
                    continue;
                }
                if (p1 != p2)
                {
                    await ShowErrorAsync(xamlRoot, Loc.T("两次输入的密码不一致"));
                    continue;
                }

                SetPassword(p1);
                return true;
            }
        }

        /// <summary>弹出密码验证框，输入正确返回 true。</summary>
        public static async Task<bool> PromptAndVerifyAsync(XamlRoot xamlRoot)
        {
            var pwd = new PasswordBox { PlaceholderText = Loc.T("请输入密码"), MaxLength = 64 };
            var dialog = new ContentDialog
            {
                Title = Loc.T("请输入密码"),
                Content = pwd,
                PrimaryButtonText = Loc.T("确定"),
                CloseButtonText = Loc.T("取消"),
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = xamlRoot
            };

            var result = await dialog.ShowAsync();
            if (result != ContentDialogResult.Primary) return false;

            if (Verify(pwd.Password)) return true;

            await ShowErrorAsync(xamlRoot, Loc.T("密码错误"));
            return false;
        }

        private static async Task ShowErrorAsync(XamlRoot xamlRoot, string message)
        {
            var dlg = new ContentDialog
            {
                Title = Loc.T("提示"),
                Content = message,
                CloseButtonText = Loc.T("确定"),
                XamlRoot = xamlRoot
            };
            await dlg.ShowAsync();
        }
    }
}
