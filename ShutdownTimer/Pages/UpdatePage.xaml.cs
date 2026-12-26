using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ShutdownTimer.Services;
using Windows.ApplicationModel.DataTransfer;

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
            SilentUpdateSwitch.IsOn = cfg.SilentUpdate;
            _loading = false;
        }

        private void SilentUpdateSwitch_Toggled(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            try
            {
                var c = AppConfig.Load();
                c.SilentUpdate = SilentUpdateSwitch.IsOn;
                c.Save();
            }
            catch { }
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
            UpdateNotesHost.Visibility = Visibility.Collapsed;
            UpdateNotesHost.Content = null;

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
                    Loc.T("更新内容：");
            }
            else
            {
                StatusText.Text =
                    Loc.T("发现新版本") + " " + _update.LatestVersion + "\n\n" +
                    Loc.T("当前版本：") + "v" + _update.CurrentVersion + "\n" +
                    Loc.T("最新版本：") + _update.LatestVersion + "\n" +
                    Loc.T("包大小：") + sizeText + "\n\n" +
                    Loc.T("更新内容：");
            }

            // 更新说明用 Markdown 渲染显示
            try
            {
                UpdateNotesHost.Content = MarkdownRenderer.Render(UpdateService.CleanReleaseNotes(_update.ReleaseNotes));
                UpdateNotesHost.Visibility = Visibility.Visible;
            }
            catch { }

            InstallButton.Visibility = Visibility.Visible;
            InstallButton.IsEnabled = true;
        }

        private async void InstallUpdate_Click(object sender, RoutedEventArgs e)
        {
            if (_update == null || string.IsNullOrEmpty(_update.DownloadUrl)) return;

            // 定制版：更新需要密码
            if (BuildInfo.IsCustom)
            {
                bool ok = await PasswordService.PromptAndVerifyAsync(this.XamlRoot);
                if (!ok) return;
            }

            await RunInstallAsync();
        }

        private async Task RunInstallAsync()
        {
            if (_update == null || string.IsNullOrEmpty(_update.DownloadUrl)) return;

            InstallButton.IsEnabled = false;
            DownloadProgress.Visibility = Visibility.Visible;
            DownloadProgress.Value = 0;
            DownloadInfoText.Visibility = Visibility.Visible;
            DownloadInfoText.Text = Loc.T("正在连接下载源…");

            try
            {
                string? zipPath = null;

                // 默认：加速网址（gh-proxy.com）自动下载，失败自动回退到备用镜像 / GitHub 原链接
                try
                {
                    zipPath = await DownloadWithProgressAsync(null);
                }
                catch (Exception exAuto)
                {
                    // 仍然失败 → 弹出“输入加速链接”窗口
                    string? manualUrl = await PromptManualAccelAsync(exAuto.Message);
                    if (string.IsNullOrEmpty(manualUrl))
                    {
                        StatusText.Text = Loc.T("已取消下载。");
                        return;
                    }

                    try
                    {
                        zipPath = await DownloadWithProgressAsync(manualUrl);
                    }
                    catch (Exception exManual)
                    {
                        StatusText.Text = Loc.T("更新失败：") + exManual.Message;
                        NotificationService.Show(Loc.T("更新失败"), exManual.Message);
                        return;
                    }
                }

                if (!string.IsNullOrEmpty(_update.Sha256))
                {
                    StatusText.Text = Loc.T("正在校验…");
                    DownloadInfoText.Visibility = Visibility.Collapsed;
                    bool ok = await Task.Run(() => UpdateService.VerifySha256(zipPath!, _update.Sha256));
                    if (!ok)
                    {
                        try { File.Delete(zipPath!); } catch { }
                        StatusText.Text = Loc.T("校验失败，更新包可能已损坏。");
                        NotificationService.Show(Loc.T("更新失败"), Loc.T("校验失败，更新包可能已损坏。"));
                        return;
                    }
                }

                bool silent = SilentUpdateSwitch.IsOn;
                StatusText.Text = Loc.T("正在启动更新程序…");
                await Task.Delay(400);

                if (!silent)
                {
                    // ★ 记录本次更新的版本与内容，更新完成后弹出
                    UpdateService.SavePendingUpdateNotes(
                        _update.LatestVersion ?? "", _update.ReleaseNotes ?? "");
                }

                try
                {
                    UpdateService.LaunchUpdater(zipPath!,
                        _update.LatestVersion ?? "", _update.ReleaseNotes ?? "",
                        silent: silent, startMinimized: silent);
                }
                catch (Exception exLaunch)
                {
                    StatusText.Text =
                        Loc.T("无法启动更新程序：") + "\n" + exLaunch.Message + "\n\n" +
                        Loc.T("请查看日志：") + "\n%TEMP%\\ShutdownTimer_Update.log";
                    NotificationService.Show(Loc.T("更新失败"), Loc.T("无法启动更新程序：") + " " + exLaunch.Message);
                    return;
                }

                await Task.Delay(600);
                try { ShutdownTimer.Services.LinkedGuard.MarkExited(); } catch { }
                Application.Current.Exit();
            }
            catch (Exception ex)
            {
                StatusText.Text = Loc.T("更新失败：") + ex.Message;
                NotificationService.Show(Loc.T("更新失败"), ex.Message);
            }
            finally
            {
                InstallButton.IsEnabled = true;
                DownloadProgress.Visibility = Visibility.Collapsed;
            }
        }

        private async Task<string> DownloadWithProgressAsync(string? manualUrl)
        {
            var progress = new Progress<UpdateDownloadProgress>(p =>
            {
                DownloadProgress.Value = p.Percent;
                DownloadInfoText.Text = FormatDownloadProgress(p);
            });

            return manualUrl == null
                ? await UpdateService.DownloadUpdateAsync(_update!.DownloadUrl!, _update.FileSize, progress, CancellationToken.None)
                : await UpdateService.DownloadFromUrlAsync(manualUrl, _update!.FileSize, progress, CancellationToken.None);
        }

        private static string FormatSize(long bytes)
        {
            if (bytes >= 1073741824L) return $"{bytes / 1073741824.0:F2} GB";
            if (bytes >= 1048576L) return $"{bytes / 1048576.0:F1} MB";
            if (bytes >= 1024L) return $"{bytes / 1024.0:F0} KB";
            return bytes + " B";
        }

        private static string FormatDownloadProgress(UpdateDownloadProgress p)
        {
            string percent = p.Percent.ToString("F1") + "%";
            string size = FormatSize(p.BytesReceived) + " / " + FormatSize(p.TotalBytes);
            string speed = FormatSize((long)Math.Max(0, p.BytesPerSecond)) + "/s";
            string text = Loc.T("已下载") + " " + size + " · " + Loc.T("速度") + " " + speed + " · " + percent;

            if (p.BytesPerSecond > 1 && p.TotalBytes > p.BytesReceived)
            {
                double remaining = (p.TotalBytes - p.BytesReceived) / p.BytesPerSecond;
                if (remaining >= 0 && remaining < 3600)
                {
                    var ts = TimeSpan.FromSeconds(remaining);
                    string eta = ts.TotalHours >= 1 ? ts.ToString(@"h\:mm\:ss") : ts.ToString(@"m\:ss");
                    text += " · " + Loc.T("剩余") + " " + eta;
                }
            }
            return text;
        }

        /// <summary>
        /// 下载失败时弹出：显示 GitHub 原链接（可一键复制）、加速网址输入框（默认 gh-proxy.com，可更换）、
        /// 加速后的链接，确认后返回要下载的链接；取消返回 null。
        /// </summary>
        private async Task<string?> PromptManualAccelAsync(string errorMessage)
        {
            string githubUrl = _update?.DownloadUrl ?? "";
            string prefix = UpdateService.GetAccelPrefix();

            var originalBox = new TextBox
            {
                Text = githubUrl,
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap
            };
            var copyButton = new Button { Content = Loc.T("复制链接") };
            var originalRow = new Grid { ColumnSpacing = 8 };
            originalRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            originalRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(originalBox, 0);
            Grid.SetColumn(copyButton, 1);
            originalRow.Children.Add(originalBox);
            originalRow.Children.Add(copyButton);

            var prefixBox = new TextBox { Text = prefix, PlaceholderText = "https://gh-proxy.com/" };
            var resultBox = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap };

            void RefreshResult()
            {
                resultBox.Text = UpdateService.BuildAccelUrl(prefixBox.Text, githubUrl);
            }
            prefixBox.TextChanged += (_, _) => RefreshResult();
            RefreshResult();

            copyButton.Click += (_, _) =>
            {
                try
                {
                    var dp = new DataPackage();
                    dp.SetText(githubUrl);
                    Clipboard.SetContent(dp);
                    copyButton.Content = Loc.T("已复制");
                }
                catch { }
            };

            var panel = new StackPanel { Spacing = 10 };
            panel.Children.Add(new TextBlock
            {
                Text = Loc.T("下载遇到问题：") + errorMessage,
                TextWrapping = TextWrapping.Wrap
            });
            panel.Children.Add(new TextBlock { Text = Loc.T("GitHub 原链接") });
            panel.Children.Add(originalRow);
            panel.Children.Add(new TextBlock { Text = Loc.T("加速网址（可更换）") });
            panel.Children.Add(prefixBox);
            panel.Children.Add(new TextBlock { Text = Loc.T("加速后的链接") });
            panel.Children.Add(resultBox);

            var dialog = new ContentDialog
            {
                Title = Loc.T("下载遇到问题"),
                Content = new ScrollViewer { Content = panel, MaxHeight = 460 },
                PrimaryButtonText = Loc.T("确认下载"),
                CloseButtonText = Loc.T("取消"),
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = this.XamlRoot
            };

            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return null;

            string chosen = prefixBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(chosen))
            {
                var err = new ContentDialog
                {
                    Title = Loc.T("提示"),
                    Content = Loc.T("请输入加速网址。"),
                    CloseButtonText = Loc.T("确定"),
                    XamlRoot = this.XamlRoot
                };
                await err.ShowAsync();
                return null;
            }

            // 记住用户更换的加速网址，下次默认使用
            UpdateService.SaveAccelPrefix(chosen);
            return UpdateService.BuildAccelUrl(chosen, githubUrl);
        }
    }
}