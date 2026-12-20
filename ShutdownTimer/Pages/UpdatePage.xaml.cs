using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ShutdownTimer.Services;

namespace ShutdownTimer.Pages
{
    public sealed partial class UpdatePage : Page
    {
        private UpdateCheckResult _update;
        private bool _loading;

        public UpdatePage()
        {
            this.InitializeComponent();
            ShutdownTimer.Services.Localizer.ApplyOnLoaded(Content as Microsoft.UI.Xaml.FrameworkElement);

            CurrentVersionText.Text = BuildInfo.GetDisplayVersion();

            _loading = true;
            var cfg = AppConfig.Load();
            string channel = cfg.UpdateChannel ?? BuildInfo.DefaultChannel;
            OfficialChannelRadio.IsChecked = string.Equals(channel, UpdateService.ChannelOfficial, StringComparison.OrdinalIgnoreCase);
            EducationChannelRadio.IsChecked = string.Equals(channel, UpdateService.ChannelEducation, StringComparison.OrdinalIgnoreCase);
            CustomChannelRadio.IsChecked = string.Equals(channel, UpdateService.ChannelCustom, StringComparison.OrdinalIgnoreCase);
            _loading = false;
        }

        private async void Channel_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;

            try
            {
                string newChannel = GetSelectedChannel();
                var cfg = AppConfig.Load();
                string oldChannel = cfg.UpdateChannel ?? BuildInfo.DefaultChannel;

                if (string.Equals(newChannel, oldChannel, StringComparison.OrdinalIgnoreCase)) return;

                // 其他版本 → 定制版：需要激活密钥
                if (IsCustomChannel(newChannel) && !IsCustomChannel(oldChannel))
                {
                    bool ok = await ActivationKeyService.PromptKeyAsync(this.XamlRoot);
                    if (!ok) { RevertChannelUI(oldChannel); return; }
                }

                // 定制版 → 其他版本：需要输入本地化的「确认切换」
                if (IsCustomChannel(oldChannel) && !IsCustomChannel(newChannel))
                {
                    bool ok = await PromptConfirmSwitchAsync();
                    if (!ok) { RevertChannelUI(oldChannel); return; }
                }

                cfg.UpdateChannel = newChannel;
                cfg.Save();

                StatusText.Text = "已切换到「" + UpdateService.GetChannelDisplayName()
                    + "」渠道，点击上方「检查更新」即可检测。";
                InstallButton.Visibility = Visibility.Collapsed;
                DownloadProgress.Visibility = Visibility.Collapsed;
            }
            catch { }
        }

        private static bool IsCustomChannel(string channel)
            => string.Equals(channel, UpdateService.ChannelCustom, StringComparison.OrdinalIgnoreCase);

        private string GetSelectedChannel()
        {
            if (CustomChannelRadio.IsChecked == true) return UpdateService.ChannelCustom;
            if (EducationChannelRadio.IsChecked == true) return UpdateService.ChannelEducation;
            return UpdateService.ChannelOfficial;
        }

        private void RevertChannelUI(string oldChannel)
        {
            _loading = true;
            try
            {
                OfficialChannelRadio.IsChecked = string.Equals(oldChannel, UpdateService.ChannelOfficial, StringComparison.OrdinalIgnoreCase);
                EducationChannelRadio.IsChecked = string.Equals(oldChannel, UpdateService.ChannelEducation, StringComparison.OrdinalIgnoreCase);
                CustomChannelRadio.IsChecked = string.Equals(oldChannel, UpdateService.ChannelCustom, StringComparison.OrdinalIgnoreCase);
            }
            finally { _loading = false; }
        }

        /// <summary>从定制版切换到其他版本前，需输入本地化的「确认切换」。</summary>
        private async Task<bool> PromptConfirmSwitchAsync()
        {
            string phrase = Loc.T("确认切换");

            var box = new TextBox { PlaceholderText = Loc.T("请输入确认文字以继续") };
            var content = new StackPanel { Spacing = 10 };
            content.Children.Add(new TextBlock
            {
                Text = Loc.T("切换前需要确认，请输入：") + phrase,
                TextWrapping = TextWrapping.Wrap
            });
            content.Children.Add(box);

            var dialog = new ContentDialog
            {
                Title = Loc.T("切换到其他版本"),
                Content = content,
                PrimaryButtonText = Loc.T("确定"),
                CloseButtonText = Loc.T("取消"),
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = this.XamlRoot
            };

            var result = await dialog.ShowAsync();
            if (result != ContentDialogResult.Primary) return false;

            if (string.Equals(box.Text.Trim(), phrase, StringComparison.OrdinalIgnoreCase)) return true;

            var err = new ContentDialog
            {
                Title = Loc.T("提示"),
                Content = Loc.T("输入的确认文字不正确"),
                CloseButtonText = Loc.T("确定"),
                XamlRoot = this.XamlRoot
            };
            await err.ShowAsync();
            return false;
        }

        private async void CheckUpdate_Click(object sender, RoutedEventArgs e)
        {
            StatusText.Text = "正在检查更新…";
            InstallButton.Visibility = Visibility.Collapsed;
            DownloadProgress.Visibility = Visibility.Collapsed;

            _update = await UpdateService.CheckForUpdateAsync();

            if (_update == null)
            {
                StatusText.Text = "检查更新失败。";
                return;
            }

            if (!string.IsNullOrEmpty(_update.ErrorMessage))
            {
                StatusText.Text = $"检查失败：{_update.ErrorMessage}";
                return;
            }

            if (!_update.HasUpdate)
            {
                StatusText.Text = Loc.T("已是最新版本") + "（v" + _update.CurrentVersion + "）。";
                return;
            }

            string sizeText = _update.FileSize > 0
                ? $"{_update.FileSize / 1048576.0:F1} MB"
                : Loc.T("未知大小");

            if (_update.IsChannelSwitch)
            {
                StatusText.Text =
                    Loc.T("将切换到") + "「" + UpdateService.GetChannelDisplayName() + "」" + Loc.T("渠道") + "\n\n" +
                    Loc.T("当前版本：") + "v" + _update.CurrentVersion + "\n" +
                    Loc.T("目标版本：") + _update.LatestVersion + "\n" +
                    Loc.T("包大小：") + sizeText + "\n\n" +
                    Loc.T("更新内容：") + "\n" + _update.ReleaseNotes;
            }
            else
            {
                StatusText.Text =
                    Loc.T("发现新版本") + " " + _update.LatestVersion + "\n\n" +
                    Loc.T("当前版本：") + "v" + _update.CurrentVersion + "\n" +
                    Loc.T("最新版本：") + _update.LatestVersion + "\n" +
                    Loc.T("包大小：") + sizeText + "\n\n" +
                    Loc.T("更新内容：") + "\n" + _update.ReleaseNotes;
            }

            InstallButton.Visibility = Visibility.Visible;
            InstallButton.IsEnabled = true;
        }

        private async void InstallUpdate_Click(object sender, RoutedEventArgs e)
        {
            if (_update == null || string.IsNullOrEmpty(_update.DownloadUrl)) return;

            // MSIX 打包版：无法用 ZIP 自更新（安装目录只读），改走 Store / 重新安装 MSIX
            if (BuildInfo.IsPackaged)
            {
                StatusText.Text = Loc.T("打包版（MSIX）请通过 Microsoft Store 或重新安装新版 MSIX 进行更新。");
                return;
            }

            // 定制版：更新需要密码
            if (BuildInfo.IsCustom)
            {
                bool ok = await PasswordService.PromptAndVerifyAsync(this.XamlRoot);
                if (!ok) return;
            }

            InstallButton.IsEnabled = false;
            DownloadProgress.Visibility = Visibility.Visible;
            DownloadProgress.Value = 0;

            try
            {
                StatusText.Text = "正在下载更新包…";

                var progress = new Progress<double>(p =>
                {
                    DownloadProgress.Value = p;
                    StatusText.Text = $"正在下载… {p:F1}%";
                });

                string zipPath = await UpdateService.DownloadUpdateAsync(
                    _update.DownloadUrl, _update.FileSize, progress, CancellationToken.None);

                if (!string.IsNullOrEmpty(_update.Sha256))
                {
                    StatusText.Text = "正在校验…";
                    bool ok = await Task.Run(() => UpdateService.VerifySha256(zipPath, _update.Sha256));
                    if (!ok)
                    {
                        try { File.Delete(zipPath); } catch { }
                        StatusText.Text = "校验失败，更新包可能已损坏。";
                        InstallButton.IsEnabled = true;
                        DownloadProgress.Visibility = Visibility.Collapsed;
                        return;
                    }
                }

                StatusText.Text = "正在启动更新程序…";
                await Task.Delay(400);

                // ★ 记录本次更新的版本与内容，更新完成后弹出
                UpdateService.SavePendingUpdateNotes(
                    _update.LatestVersion ?? "", _update.ReleaseNotes ?? "");

                // ★ 用 try-catch 包裹，把错误显示出来
                try
                {
                    UpdateService.LaunchUpdater(zipPath,
                        _update.LatestVersion ?? "", _update.ReleaseNotes ?? "");
                }
                catch (Exception exLaunch)
                {
                    StatusText.Text =
                        $"无法启动更新程序：\n{exLaunch.Message}\n\n" +
                        $"请查看日志：\n%TEMP%\\ShutdownTimer_Update.log";
                    InstallButton.IsEnabled = true;
                    DownloadProgress.Visibility = Visibility.Collapsed;
                    return;
                }

                await Task.Delay(600);
                try { ShutdownTimer.Services.LinkedGuard.MarkExited(); } catch { }
                Application.Current.Exit();
            }
            catch (Exception ex)
            {
                StatusText.Text = $"更新失败：{ex.Message}";
                InstallButton.IsEnabled = true;
                DownloadProgress.Visibility = Visibility.Collapsed;
            }
        }
    }
}