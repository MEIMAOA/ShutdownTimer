using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ShutdownTimer.Services;

namespace ShutdownTimer.Pages
{
    /// <summary>
    /// 文件夹保护页面：检测/打开/下载 FolderGuard。
    /// </summary>
    public sealed partial class FolderProtectionPage : Page
    {
        public FolderProtectionPage()
        {
            this.InitializeComponent();
            this.Loaded += (_, _) => RefreshStatus();
        }

        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            RefreshStatus();
        }

        private void RefreshStatus()
        {
            try
            {
                string? exe = FolderGuardLocator.FindExe();
                if (exe is null)
                {
                    StatusText.Text = "未安装 FolderGuard";
                    PathText.Text = "点击「前往下载」获取 FolderGuard。";
                    OpenButton.IsEnabled = false;
                    return;
                }

                bool running = FolderGuardLocator.IsMainRunning();
                string? version = FolderGuardLocator.GetVersion(exe);
                StatusText.Text = running ? "FolderGuard 正在运行" : "已安装，未运行";
                PathText.Text = string.IsNullOrEmpty(version)
                    ? exe
                    : $"{exe}（版本 {version}）";
                OpenButton.IsEnabled = true;
            }
            catch
            {
                StatusText.Text = "检测失败";
                PathText.Text = string.Empty;
                OpenButton.IsEnabled = false;
            }
        }

        private async void Open_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string? exe = FolderGuardLocator.FindExe();
                if (exe is null)
                {
                    await ShowNotFoundAsync();
                    return;
                }

                if (!FolderGuardLocator.Launch(exe))
                {
                    await ShowDialogAsync("无法启动", "FolderGuard 启动失败，请确认安装文件完整。");
                    return;
                }

                await Task.Delay(1200);
                RefreshStatus();
            }
            catch (Exception ex)
            {
                await ShowDialogAsync("无法启动", ex.Message);
            }
        }

        private async void Download_Click(object sender, RoutedEventArgs e)
        {
            if (!FolderGuardLocator.OpenDownloadPage())
            {
                await ShowDialogAsync("无法打开浏览器", "请手动访问：\n" + FolderGuardLocator.DownloadUrl);
            }
        }

        private async Task ShowNotFoundAsync()
        {
            var dialog = new ContentDialog
            {
                Title = "未安装 FolderGuard",
                Content = "当前未检测到 FolderGuard。\n是否前往下载页面获取最新版本？",
                PrimaryButtonText = "前往下载",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = this.XamlRoot
            };

            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                FolderGuardLocator.OpenDownloadPage();
            }
        }

        private async Task ShowDialogAsync(string title, string content)
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = content,
                CloseButtonText = "确定",
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = this.XamlRoot
            };
            await dialog.ShowAsync();
        }
    }
}
