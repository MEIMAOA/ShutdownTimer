using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ShutdownTimer.Services
{
    /// <summary>
    /// 定制版激活密钥：源码中只保存密钥的 SHA256 哈希，不保存明文
    /// （明文密钥单独分发给授权用户，因此开源代码也不会泄露密钥）。
    /// </summary>
    public static class ActivationKeyService
    {
        // SHA256(明文密钥)，此处仅为哈希，无法反推出明文
        private const string KeyHash =
            "c8f1f9d68c1f2d3f52362a4208e08e8c17a61944f2a1d8eebca1b956718b529f";

        public static bool Verify(string? key)
        {
            if (string.IsNullOrWhiteSpace(key)) return false;
            string normalized = key.Trim().ToUpperInvariant();
            return string.Equals(Hash(normalized), KeyHash, StringComparison.OrdinalIgnoreCase);
        }

        private static string Hash(string s)
        {
            using var sha = SHA256.Create();
            return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();
        }

        /// <summary>弹出激活密钥输入框并校验。</summary>
        public static async Task<bool> PromptKeyAsync(XamlRoot xamlRoot)
        {
            var box = new TextBox { PlaceholderText = Loc.T("请输入激活密钥") };
            var dialog = new ContentDialog
            {
                Title = Loc.T("切换到定制版"),
                Content = new StackPanel
                {
                    Spacing = 10,
                    Children =
                    {
                        new TextBlock { Text = Loc.T("切换为定制版需要激活密钥："), TextWrapping = TextWrapping.Wrap },
                        box
                    }
                },
                PrimaryButtonText = Loc.T("确定"),
                CloseButtonText = Loc.T("取消"),
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = xamlRoot
            };

            var result = await dialog.ShowAsync();
            if (result != ContentDialogResult.Primary) return false;

            if (Verify(box.Text)) return true;

            var err = new ContentDialog
            {
                Title = Loc.T("提示"),
                Content = Loc.T("激活密钥错误"),
                CloseButtonText = Loc.T("确定"),
                XamlRoot = xamlRoot
            };
            await err.ShowAsync();
            return false;
        }
    }
}
