using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ShutdownTimer.Services;

namespace ShutdownTimer.Pages
{
    /// <summary>
    /// 文件夹保护页面：检测/打开 FolderGuard，并支持在 ShutdownTimer 内下载 / 更新 FolderGuard。
    /// </summary>
    public sealed partial class FolderProtectionPage : Page
    {
        private FolderGuardRelease? _latestRelease;
        private string? _installedVersion;

        public FolderProtectionPage()
        {
            this.InitializeComponent();
            this.Loaded += (_, _) =>
            {
                RefreshStatus();
                _ = LoadLatestAsync();
            };
        }

        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            RefreshStatus();
            _ = LoadLatestAsync();
        }

        private async void CheckUpdate_Click(object sender, RoutedEventArgs e)
        {
            await LoadLatestAsync();
            if (_latestRelease is null)
            {
                await ShowDialogAsync("检查更新失败", "无法获取 FolderGuard 最新版本，请检查网络后重试。");
                return;
            }

            if (!FolderGuardUpdateService.IsNewerInstalled(_latestRelease.Version, _installedVersion))
            {
                await ShowDialogAsync("已是最新版本",
                    string.IsNullOrEmpty(_installedVersion)
                        ? $"最新版本：v{_latestRelease.Version}"
                        : $"当前已安装 v{_installedVersion}，已是最新版本。");
                return;
            }

            var dialog = new ContentDialog
            {
                Title = "发现 FolderGuard 新版本",
                Content = $"最新版本：v{_latestRelease.Version}\n当前版本：{(_installedVersion is null ? "未安装" : "v" + _installedVersion)}\n\n是否下载并运行新版本？",
                PrimaryButtonText = "选择位置并下载",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = this.XamlRoot
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
            await PickFolderAndDownloadAsync();
        }

        private async void Download_Click(object sender, RoutedEventArgs e)
        {
            await LoadLatestAsync();
            if (_latestRelease is null)
            {
                await ShowDialogAsync("无法下载", "无法获取 FolderGuard 最新版本，请检查网络后重试。");
                return;
            }
            await PickFolderAndDownloadAsync();
        }

        private void RefreshStatus()
        {
            try
            {
                string? exe = FolderGuardLocator.FindExe();
                if (exe is null)
                {
                    _installedVersion = null;
                    StatusText.Text = "未安装 FolderGuard";
                    PathText.Text = "点击「下载并运行」获取 FolderGuard。";
                    OpenButton.IsEnabled = false;
                    UpdateDownloadButton();
                    return;
                }

                _installedVersion = FolderGuardLocator.GetVersion(exe);
                bool running = FolderGuardLocator.IsMainRunning();
                StatusText.Text = running ? "FolderGuard 正在运行" : "已安装，未运行";
                PathText.Text = string.IsNullOrEmpty(_installedVersion)
                    ? exe
                    : $"{exe}（版本 {_installedVersion}）";
                OpenButton.IsEnabled = true;
                UpdateDownloadButton();
            }
            catch
            {
                StatusText.Text = "检测失败";
                PathText.Text = string.Empty;
                OpenButton.IsEnabled = false;
            }
        }

        private async Task LoadLatestAsync()
        {
            try
            {
                LatestText.Text = "正在获取最新版本…";
                _latestRelease = await FolderGuardUpdateService.GetLatestAsync();
                if (_latestRelease is null)
                {
                    LatestText.Text = "无法获取最新版本（请检查网络）";
                }
                else
                {
                    bool newer = FolderGuardUpdateService.IsNewerInstalled(
                        _latestRelease.Version, _installedVersion);
                    LatestText.Text = $"最新版本：v{_latestRelease.Version}" + (newer ? "（可更新）" : "");
                }
                UpdateDownloadButton();
            }
            catch
            {
                LatestText.Text = "无法获取最新版本";
            }
        }

        private void UpdateDownloadButton()
        {
            bool newer = _latestRelease is not null &&
                         FolderGuardUpdateService.IsNewerInstalled(_latestRelease.Version, _installedVersion);
            DownloadButton.Content = newer ? "下载更新" : "下载并运行";
        }

        private async Task PickFolderAndDownloadAsync()
        {
            string? folder = await PickDownloadFolderAsync();
            if (string.IsNullOrEmpty(folder)) return;

            var confirm = new ContentDialog
            {
                Title = "确认下载",
                Content = $"FolderGuard v{_latestRelease!.Version} 将下载并解压到：\n{folder}\n\n下载完成后会自动运行 FolderGuard。\n若旧版 FolderGuard 正在运行，请先退出后再运行新版本。",
                PrimaryButtonText = "下载并运行",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = this.XamlRoot
            };
            if (await confirm.ShowAsync() != ContentDialogResult.Primary) return;

            await DownloadAndRunAsync(folder);
        }

        private async Task<string?> PickDownloadFolderAsync()
        {
            try
            {
                var picker = new Windows.Storage.Pickers.FolderPicker
                {
                    SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.Downloads
                };
                picker.FileTypeFilter.Add("*");

                if (ShutdownTimer.MainWindow.MainWindowInstance is not null)
                {
                    IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(
                        ShutdownTimer.MainWindow.MainWindowInstance);
                    WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
                }

                var folder = await picker.PickSingleFolderAsync();
                return folder?.Path;
            }
            catch
            {
                return null;
            }
        }

        private async Task DownloadAndRunAsync(string downloadRoot)
        {
            var statusText = new TextBlock
            {
                Text = $"正在下载 FolderGuard v{_latestRelease!.Version}…",
                TextWrapping = TextWrapping.Wrap
            };
            var progressBar = new ProgressBar { Minimum = 0, Maximum = 1, Value = 0 };
            var panel = new StackPanel { Spacing = 12 };
            panel.Children.Add(statusText);
            panel.Children.Add(progressBar);

            var progressDialog = new ContentDialog
            {
                Title = "正在下载 FolderGuard",
                Content = panel,
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = this.XamlRoot
            };

            using var cts = new CancellationTokenSource();
            progressDialog.CloseButtonClick += (_, _) => cts.Cancel();

            var showOperation = progressDialog.ShowAsync();
            string? exe = null;
            string? error = null;
            try
            {
                var progress = new Progress<double>(p => progressBar.Value = p);
                exe = await FolderGuardUpdateService.DownloadAndExtractAsync(
                    _latestRelease!, downloadRoot, progress, cts.Token);
            }
            catch (OperationCanceledException)
            {
                error = "已取消下载。";
            }
            catch (Exception ex)
            {
                error = "下载失败：" + ex.Message;
            }
            finally
            {
                progressDialog.Hide();
            }
            try { await showOperation; } catch { /* ignore */ }

            if (exe is null)
            {
                await ShowDialogAsync("下载失败", error ?? "未知错误");
                return;
            }

            bool ran = FolderGuardUpdateService.Run(exe);
            RefreshStatus();
            await ShowDialogAsync(
                ran ? "FolderGuard 已启动" : "下载完成",
                ran
                    ? $"FolderGuard v{_latestRelease!.Version} 已下载并运行：\n{exe}"
                    : $"FolderGuard v{_latestRelease!.Version} 已下载到：\n{exe}\n\n请手动打开该文件。");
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

        private async Task ShowNotFoundAsync()
        {
            var dialog = new ContentDialog
            {
                Title = "未安装 FolderGuard",
                Content = "当前未检测到 FolderGuard。\n是否下载并运行最新版本？",
                PrimaryButtonText = "下载并运行",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = this.XamlRoot
            };
            if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            {
                await LoadLatestAsync();
                if (_latestRelease is not null) await PickFolderAndDownloadAsync();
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
