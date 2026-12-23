using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FolderGuard.Core;
using FolderGuard.Security;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using ShutdownTimer.Services;
using Windows.System;
using Windows.UI;
using WinRT.Interop;

namespace ShutdownTimer.Pages
{
    /// <summary>
    /// 文件夹保护：原先独立 FolderGuard 提供的访问密码、防护文件夹、子文件夹分级保护、
    /// 单独密码、EFS + ACL 增强保护与录屏检测等管理功能，现直接内置在 ShutdownTimer 中。
    /// 该页同时是 FolderGuard 设置页面的替代入口（不同时启动独立 FolderGuard 程序）。
    /// </summary>
    public sealed partial class FolderProtectionPage : Page
    {
        private FolderProtectionService? _service;
        private readonly List<string> _folders = new();
        private bool _unlocked;
        private bool _subscribed;
        private bool _syncingEnhanced;
        private bool _busy;

        public FolderProtectionPage()
        {
            this.InitializeComponent();

            // 与其它页面一致：XAML 里的中文文案按当前语言自动翻译
            ShutdownTimer.Services.Localizer.ApplyOnLoaded(Content as Microsoft.UI.Xaml.FrameworkElement);

            // 说明文案里的程序名随版本变化（时序 / ShutdownTimer-Edu / ShutdownTimer-Custom）
            SubtitleText.Text = string.Format(Loc.T("FolderGuard 已内置到 {0}：密码遮罩、子文件夹分级保护、单独密码、EFS + ACL 增强保护与录屏检测。"), BuildInfo.AppName);
            StandaloneNoteText.Text = string.Format(Loc.T("FolderGuard 不再作为独立功能程序运行；设置会立即由 {0} 内置的保护引擎生效。"), BuildInfo.AppName);
            EngineNoteText.Text = string.Format(Loc.T("• 全屏密码遮罩由 {0} 进程内的保护引擎提供；配置使用 AES-256-GCM 加密并保存多个冗余副本。"), BuildInfo.AppName);
        }

        /// <summary>取主题资源画刷，使状态颜色在浅色 / 深色主题下都与原程序一致。</summary>
        private static Brush ThemeBrush(string key)
            => Application.Current.Resources[key] as Brush ?? new SolidColorBrush(Microsoft.UI.Colors.Gray);

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _service = FolderProtectionService.Current;
            if (_service is null)
            {
                ShowServiceError(string.Format(Loc.T("保护服务未启动。请从 {0} 主程序启动（守护子进程不提供界面），或查看文件夹保护日志。"), BuildInfo.AppName));
                return;
            }

            if (!_subscribed)
            {
                _service.StateChanged += OnServiceStateChanged;
                _subscribed = true;
            }
            RefreshAll();
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            if (_subscribed && _service is not null)
            {
                _service.StateChanged -= OnServiceStateChanged;
                _subscribed = false;
            }
            base.OnNavigatedFrom(e);
        }

        private void OnServiceStateChanged()
        {
            if (_service is null) return;
            if (!HasAccessPassword(_service) || _unlocked)
            {
                RefreshAll(preserveMessage: true);
            }
        }

        private static bool HasAccessPassword(FolderProtectionService service)
        {
            var config = service.Store.Config;
            return config.PasswordPqc is not null ||
                   (config.Password is { Salt.Length: > 0, Hash.Length: > 0 });
        }

        private void ShowServiceError(string message)
        {
            ServiceErrorCard.Visibility = Visibility.Visible;
            ServiceErrorText.Text = message;
            LockCard.Visibility = Visibility.Collapsed;
            SetupPanel.Visibility = Visibility.Collapsed;
            ManagePanel.Visibility = Visibility.Collapsed;
        }

        private void RefreshAll(bool preserveMessage = false)
        {
            if (_service is null) return;
            ServiceErrorCard.Visibility = Visibility.Collapsed;

            if (!HasAccessPassword(_service))
            {
                _unlocked = false;
                LockCard.Visibility = Visibility.Collapsed;
                ManagePanel.Visibility = Visibility.Collapsed;
                SetupPanel.Visibility = Visibility.Visible;
                return;
            }

            if (!_unlocked)
            {
                SetupPanel.Visibility = Visibility.Collapsed;
                ManagePanel.Visibility = Visibility.Collapsed;
                LockCard.Visibility = Visibility.Visible;
                UnlockErrorText.Visibility = Visibility.Collapsed;
                return;
            }

            LockCard.Visibility = Visibility.Collapsed;
            SetupPanel.Visibility = Visibility.Collapsed;
            ManagePanel.Visibility = Visibility.Visible;
            if (!preserveMessage)
            {
                ActionMessageText.Visibility = Visibility.Collapsed;
                ActionMessageText.Text = string.Empty;
            }
            RefreshManage();
        }

        /// <summary>从配置重新读取文件夹并刷新管理界面；selectPath 用于操作后重新选中指定目录。</summary>
        private void RefreshManage(string? selectPath = null)
        {
            if (_service is null) return;
            string? preferred = selectPath ?? GetSelectedFolderPath();
            _folders.Clear();
            _folders.AddRange(_service.Store.Config.ProtectedFolders);
            RebuildFolderTree(preferred);
            UpdateFolderUi();
            UpdateStatus();
        }

        private string? GetSelectedFolderPath() => FolderTree.SelectedNode?.Content as string;

        private void RebuildFolderTree(string? preferred = null)
        {
            FolderTree.RootNodes.Clear();
            var nodes = new Dictionary<string, TreeViewNode>(StringComparer.OrdinalIgnoreCase);

            foreach (string path in _folders.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                nodes[path] = new TreeViewNode { Content = path, IsExpanded = true };
            }

            foreach (string path in nodes.Keys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                string? parent = null;
                foreach (string candidate in _folders)
                {
                    if (string.Equals(candidate, path, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!PathRules.IsUnder(path, candidate)) continue;
                    if (parent is null || candidate.Length > parent.Length) parent = candidate;
                }

                TreeViewNode node = nodes[path];
                if (parent is not null && nodes.TryGetValue(parent, out TreeViewNode? parentNode))
                    parentNode.Children.Add(node);
                else
                    FolderTree.RootNodes.Add(node);
            }

            if (preferred is not null && nodes.TryGetValue(preferred, out TreeViewNode? previousNode))
                FolderTree.SelectedNode = previousNode;
            else
                FolderTree.SelectedNode = null;
        }

        private void UpdateFolderUi()
        {
            FolderCountText.Text = string.Format(Loc.T("已保护 {0} 个文件夹"), _folders.Count);
            EmptyFolderHint.Visibility = _folders.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            RemoveFolderButton.IsEnabled = GetSelectedFolderPath() is not null;
            UpdateSelectedFolderDetails();
        }

        private void UpdateSelectedFolderDetails()
        {
            string? path = GetSelectedFolderPath();
            if (_service is null || path is null)
            {
                SelectedFolderCard.Visibility = Visibility.Collapsed;
                return;
            }

            var store = _service.Store;
            SelectedFolderCard.Visibility = Visibility.Visible;
            SelectedPathText.Text = path;

            _syncingEnhanced = true;
            try
            {
                bool enhanced = store.IsEnhanced(path);
                EnhancedToggle.IsEnabled = true;
                EnhancedToggle.IsOn = enhanced;
                EnhancedHint.Text = enhanced
                    ? Loc.T("已启用：文件内容由 EFS 加密，ACL 仅允许当前用户、SYSTEM 与管理员；原密码遮罩仍然保留。")
                    : Loc.T("未启用：启用后使用 Windows EFS 加密文件内容并收紧 ACL（仅 NTFS），其他用户与 PE 无法读取。");
            }
            finally
            {
                _syncingEnhanced = false;
            }

            bool hasFolderPassword = store.HasFolderPassword(path);
            FolderPasswordStatusText.Text = hasFolderPassword
                ? Loc.T("此文件夹已设置单独密码。打开它时需要输入单独密码，而不是全局访问密码；仍然使用最新的 PQC 加密存储。")
                : Loc.T("此文件夹未设置单独密码，当前使用全局访问密码。");
            SetFolderPasswordButton.Content = hasFolderPassword ? Loc.T("修改单独密码") : Loc.T("设置单独密码");
            ClearFolderPasswordButton.IsEnabled = hasFolderPassword;
        }

        private void UpdateStatus()
        {
            if (_service is null) return;
            var store = _service.Store;
            int count = store.FolderCount;
            int enhancedCount = store.Config.EnhancedFolders.Count;
            bool active = store.IsConfigured;
            StatusText.Text = active ? Loc.T("保护运行中") : Loc.T("等待添加受保护文件夹");
            StatusText.Foreground = ThemeBrush(active
                ? "SystemFillColorSuccessBrush"
                : "SystemFillColorCautionBrush");
            StatusDetailText.Text = active
                ? string.Format(Loc.T("已保护 {0} 个文件夹，其中 {1} 个启用 EFS + ACL 增强保护。配置使用 AES-256-GCM 加密保存并带有冗余副本。"), count, enhancedCount)
                : Loc.T("访问密码已设置，但目前没有受保护文件夹，因此尚不会拦截资源管理器访问。请添加至少一个文件夹。");

            if (_service.IsRecordingActive)
            {
                string names = string.Join("、", _service.RecordingProcesses);
                RecordingStatusText.Text = string.Format(Loc.T("录屏保护：检测到 {0}。保护范围已扩大到受保护文件夹的上级目录。"), names);
            }
            else
            {
                RecordingStatusText.Text = Loc.T("录屏保护：未检测到 OBS、Bandicam、ShareX 等常见录屏软件。");
            }

            LogHintText.Text = string.Format(Loc.T("配置文件：{0}\n保护日志：{1}"), store.FilePath, FolderGuard.Core.Log.FilePath);
        }

        private void ShowActionMessage(string message)
        {
            ActionMessageText.Text = message;
            ActionMessageText.Visibility = Visibility.Visible;
        }

        // ==================== 首次设置 / 访问验证 ====================

        private void SetupClear_Click(object sender, RoutedEventArgs e)
        {
            SetupPasswordBox.Password = string.Empty;
            SetupConfirmPasswordBox.Password = string.Empty;
            SetupPasswordError.Visibility = Visibility.Collapsed;
            SetupPasswordBox.Focus(FocusState.Programmatic);
        }

        private void SetupConfirmPasswordBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key != VirtualKey.Enter) return;
            e.Handled = true;
            TrySetInitialPassword();
        }

        private void SetupSave_Click(object sender, RoutedEventArgs e) => TrySetInitialPassword();

        private void TrySetInitialPassword()
        {
            if (_service is null) return;
            string password = SetupPasswordBox.Password;
            string confirm = SetupConfirmPasswordBox.Password;
            string? error = PasswordHasher.Validate(password);
            if (error is null && !string.Equals(password, confirm, StringComparison.Ordinal))
                error = Loc.T("两次输入的密码不一致。");
            if (error is not null)
            {
                SetupPasswordError.Text = error;
                SetupPasswordError.Visibility = Visibility.Visible;
                return;
            }

            SetupPasswordError.Visibility = Visibility.Collapsed;
            SetupSaveButton.IsEnabled = false;
            try
            {
                _service.Store.SetPassword(password);
                _service.SaveAndRefresh();
                _unlocked = true;
                SetupPasswordBox.Password = string.Empty;
                SetupConfirmPasswordBox.Password = string.Empty;
                RefreshAll();
                ShowActionMessage(Loc.T("访问密码已设置。现在请添加至少一个受保护的文件夹。"));
            }
            catch (Exception ex)
            {
                // 保存失败则回到磁盘中的旧配置，避免界面与已保存状态不一致。
                try { _service.Store.Load(); _service.NotifyChanged(); } catch { }
                SetupPasswordBox.Password = string.Empty;
                SetupConfirmPasswordBox.Password = string.Empty;
                SetupPasswordError.Text = ex is ConfigSaveException ? ex.Message : Loc.T("保存访问密码失败：") + ex.Message;
                SetupPasswordError.Visibility = Visibility.Visible;
            }
            finally
            {
                SetupSaveButton.IsEnabled = true;
            }
        }

        private void UnlockPasswordBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key != VirtualKey.Enter) return;
            e.Handled = true;
            TryUnlock();
        }

        private void Unlock_Click(object sender, RoutedEventArgs e) => TryUnlock();

        private void TryUnlock()
        {
            if (_service is null) return;
            string password = UnlockPasswordBox.Password;
            if (string.IsNullOrEmpty(password))
            {
                UnlockErrorText.Text = Loc.T("请输入访问密码。");
                UnlockErrorText.Visibility = Visibility.Visible;
                return;
            }

            bool ok;
            try { ok = _service.VerifyPassword(password); }
            catch { ok = false; }

            if (!ok)
            {
                UnlockErrorText.Text = Loc.T("密码错误，请重试。");
                UnlockErrorText.Visibility = Visibility.Visible;
                UnlockPasswordBox.Password = string.Empty;
                UnlockPasswordBox.Focus(FocusState.Programmatic);
                return;
            }

            _unlocked = true;
            UnlockPasswordBox.Password = string.Empty;
            UnlockErrorText.Visibility = Visibility.Collapsed;
            RefreshAll();
        }

        // ==================== 状态操作 ====================

        private void Refresh_Click(object sender, RoutedEventArgs e) => RefreshManage();

        private void Relock_Click(object sender, RoutedEventArgs e)
        {
            if (_service is null) return;
            _service.RelockAll();
            ShowActionMessage(Loc.T("已清除所有资源管理器窗口的临时解锁状态。再次打开受保护文件夹时需要重新输入密码。"));
        }

        // ==================== 受保护文件夹 ====================

        private void FolderTree_SelectionChanged(TreeView sender, TreeViewSelectionChangedEventArgs args)
        {
            if (_service is null) return;
            RemoveFolderButton.IsEnabled = GetSelectedFolderPath() is not null;
            UpdateSelectedFolderDetails();
        }

        private async void AddFolder_Click(object sender, RoutedEventArgs e)
        {
            if (_service is null || _busy) return;
            try
            {
                var window = global::ShutdownTimer.MainWindow.MainWindowInstance;
                if (window is null) return;
                IntPtr hwnd = WindowNative.GetWindowHandle(window);
                string? selectedPath = FolderPickerDialog.PickFolder(hwnd);
                if (string.IsNullOrWhiteSpace(selectedPath)) return;

                if (!PathRules.TryNormalize(selectedPath, out string normalized))
                {
                    await ShowMessageAsync(Loc.T("无法添加"), Loc.T("无法识别所选文件夹路径。"));
                    return;
                }
                if (PathRules.IsDriveRoot(normalized))
                {
                    await ShowMessageAsync(Loc.T("无法添加"), Loc.T("不能保护整个磁盘，请选择具体文件夹。"));
                    return;
                }
                if (_folders.Any(x => string.Equals(x, normalized, StringComparison.OrdinalIgnoreCase)))
                {
                    await ShowMessageAsync(Loc.T("已经在保护列表中"), Loc.T("该文件夹已经在受保护文件夹中。") + "\n\n" + normalized);
                    return;
                }

                if (!_service.Store.AddFolder(normalized, out string canonical))
                {
                    await ShowMessageAsync(Loc.T("无法添加"), Loc.T("无法将该文件夹加入保护列表。"));
                    return;
                }

                try
                {
                    _service.SaveAndRefresh();
                }
                catch (Exception ex)
                {
                    _service.Store.Load();
                    _service.NotifyChanged();
                    RefreshManage();
                    await ShowMessageAsync(Loc.T("保存失败"), ex is ConfigSaveException ? ex.Message : ex.Message);
                    return;
                }

                RefreshManage(canonical);
                ShowActionMessage(string.Format(Loc.T("已添加受保护文件夹：{0}。设置已立即生效。"), canonical));
            }
            catch (Exception ex)
            {
                FolderGuard.Core.Log.Error("选择文件夹失败", ex);
                await ShowMessageAsync(Loc.T("选择文件夹失败"), string.IsNullOrWhiteSpace(ex.Message)
                    ? string.Format(Loc.T("错误代码 0x{0:X8}"), ex.HResult) : ex.Message);
            }
        }

        private async void RemoveFolder_Click(object sender, RoutedEventArgs e)
        {
            if (_service is null || _busy) return;
            string? selected = GetSelectedFolderPath();
            if (selected is null) return;

            bool enhanced = _service.Store.IsEnhanced(selected);
            var dialog = new ContentDialog
            {
                XamlRoot = this.XamlRoot,
                Title = Loc.T("移除受保护的文件夹？"),
                Content = enhanced
                    ? string.Format(Loc.T("将从保护列表中移除并先解除增强保护：\n\n{0}\n\n解除增强保护会解密该文件夹并恢复默认 ACL，之后文件不再受 EFS 保护。\n\n继续？"), selected)
                    : string.Format(Loc.T("将从保护列表中移除：\n\n{0}\n\n该文件夹不再显示密码遮罩。继续？"), selected),
                PrimaryButtonText = enhanced ? Loc.T("解除并移除") : Loc.T("移除"),
                CloseButtonText = Loc.T("取消"),
                DefaultButton = ContentDialogButton.Close
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

            _busy = true;
            try
            {
                if (enhanced)
                {
                    ShowActionMessage(Loc.T("正在解除增强保护（解密并恢复 ACL）…"));
                    bool ok;
                    string error;
                    try
                    {
                        (ok, error) = await Task.Run(() =>
                        {
                            bool result = FolderProtectionEnhancer.Disable(selected, out string err);
                            return (result, err);
                        });
                    }
                    catch (Exception ex) { ok = false; error = ex.Message; }
                    if (!ok)
                    {
                        ShowActionMessage(Loc.T("解除增强保护失败，已取消移除：") + error);
                        await ShowMessageAsync(Loc.T("操作失败"), Loc.T("解除增强保护失败，已取消移除。\n\n") + error);
                        return;
                    }
                    _service.Store.SetEnhanced(selected, false);
                }

                _service.Store.RemoveFolder(selected);
                try
                {
                    _service.SaveAndRefresh();
                }
                catch (Exception ex)
                {
                    _service.Store.Load();
                    _service.NotifyChanged();
                    RefreshManage();
                    await ShowMessageAsync(Loc.T("保存失败"), ex is ConfigSaveException ? ex.Message : ex.Message);
                    return;
                }

                RefreshManage();
                ShowActionMessage(Loc.T("已移除受保护文件夹：") + selected);
            }
            finally
            {
                _busy = false;
            }
        }

        // ==================== EFS + ACL 增强保护 ====================

        private async void EnhancedToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_syncingEnhanced || _service is null || _busy) return;
            string? path = GetSelectedFolderPath();
            if (path is null)
            {
                UpdateSelectedFolderDetails();
                return;
            }

            bool target = EnhancedToggle.IsOn;
            if (target == _service.Store.IsEnhanced(path))
            {
                UpdateSelectedFolderDetails();
                return;
            }

            var dialog = new ContentDialog
            {
                XamlRoot = this.XamlRoot,
                Title = target ? Loc.T("启用增强保护？") : Loc.T("解除增强保护？"),
                Content = target
                    ? string.Format(Loc.T("将对以下文件夹启用 EFS 加密并收紧 ACL：\n\n{0}\n\n• 其他 Windows 用户与 PE 无法读取文件内容；\n• 当前用户仍可在资源管理器访问（需要 FolderGuard 访问密码）；\n• 请确保当前账户的 EFS 证书/密钥可用，丢失将无法恢复文件。\n\n继续？"), path)
                    : string.Format(Loc.T("将解密该文件夹并恢复默认 ACL：\n\n{0}\n\n文件内容将不再由 EFS 加密保护，仅保留密码遮罩。继续？"), path),
                PrimaryButtonText = target ? Loc.T("启用") : Loc.T("解除"),
                CloseButtonText = Loc.T("取消"),
                DefaultButton = ContentDialogButton.Close
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            {
                UpdateSelectedFolderDetails();
                return;
            }

            _busy = true;
            EnhancedToggle.IsEnabled = false;
            ShowActionMessage(target ? Loc.T("正在启用增强保护（EFS 加密 + ACL）…") : Loc.T("正在解除增强保护…"));
            try
            {
                bool ok;
                string error;
                try
                {
                    (ok, error) = await Task.Run(() =>
                    {
                        bool result;
                        string err;
                        if (target)
                            result = FolderProtectionEnhancer.Enable(path, out err);
                        else
                            result = FolderProtectionEnhancer.Disable(path, out err);
                        return (result, err);
                    });
                }
                catch (Exception ex)
                {
                    ok = false;
                    error = ex.Message;
                    FolderGuard.Core.Log.Error("切换增强保护失败", ex);
                }

                if (!ok)
                {
                    ShowActionMessage(Loc.T("增强保护操作失败：") + error);
                    UpdateStatus();
                    await ShowMessageAsync(Loc.T("操作失败"), error);
                    return;
                }

                _service.Store.SetEnhanced(path, target);
                try
                {
                    _service.SaveAndRefresh();
                    RefreshManage(path);
                    ShowActionMessage(target ? Loc.T("已启用增强保护（EFS + ACL）。") : Loc.T("已解除增强保护（已解密并恢复默认 ACL）。"));
                }
                catch (Exception ex)
                {
                    _service.Store.Load();
                    _service.NotifyChanged();
                    RefreshManage(path);
                    await ShowMessageAsync(Loc.T("保存失败"), ex is ConfigSaveException ? ex.Message : ex.Message);
                }
            }
            finally
            {
                _busy = false;
                if (GetSelectedFolderPath() == path) UpdateSelectedFolderDetails();
                UpdateStatus();
            }
        }

        // ==================== 访问密码 / 单独密码 ====================

        private void ChangePassword_Click(object sender, RoutedEventArgs e)
        {
            _ = ShowChangePasswordDialogAsync();
        }

        private async Task ShowChangePasswordDialogAsync()
        {
            if (_service is null || _busy) return;

            var oldBox = new PasswordBox { PlaceholderText = Loc.T("当前访问密码"), MaxWidth = 360, HorizontalAlignment = HorizontalAlignment.Left };
            var newBox = new PasswordBox { PlaceholderText = Loc.T("新访问密码（4–128 个字符）"), MaxWidth = 360, HorizontalAlignment = HorizontalAlignment.Left };
            var confirmBox = new PasswordBox { PlaceholderText = Loc.T("再次输入新访问密码"), MaxWidth = 360, HorizontalAlignment = HorizontalAlignment.Left };
            var errorText = new TextBlock { Foreground = ThemeBrush("SystemFillColorCriticalBrush"), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
            var panel = new StackPanel { Spacing = 10 };
            panel.Children.Add(new TextBlock { Text = Loc.T("当前访问密码"), Opacity = 0.8 });
            panel.Children.Add(oldBox);
            panel.Children.Add(new TextBlock { Text = Loc.T("新访问密码"), Opacity = 0.8 });
            panel.Children.Add(newBox);
            panel.Children.Add(new TextBlock { Text = Loc.T("确认新访问密码"), Opacity = 0.8 });
            panel.Children.Add(confirmBox);
            panel.Children.Add(errorText);

            var dialog = new ContentDialog
            {
                XamlRoot = this.XamlRoot,
                Title = Loc.T("修改访问密码"),
                Content = panel,
                PrimaryButtonText = Loc.T("保存新密码"),
                CloseButtonText = Loc.T("取消"),
                DefaultButton = ContentDialogButton.Primary
            };

            bool saved = false;
            dialog.PrimaryButtonClick += (_, args) =>
            {
                string? error = null;
                try
                {
                    if (!_service.VerifyPassword(oldBox.Password)) error = Loc.T("当前访问密码不正确。");
                }
                catch { error = Loc.T("无法验证当前访问密码。"); }
                if (error is null) error = PasswordHasher.Validate(newBox.Password, "新访问密码");
                if (error is null && !string.Equals(newBox.Password, confirmBox.Password, StringComparison.Ordinal))
                    error = Loc.T("两次输入的新密码不一致。");
                if (error is not null)
                {
                    errorText.Text = error;
                    errorText.Visibility = Visibility.Visible;
                    args.Cancel = true;
                    return;
                }

                try
                {
                    _service.Store.SetPassword(newBox.Password);
                    _service.Store.Save();
                    saved = true;
                }
                catch (Exception ex)
                {
                    errorText.Text = ex is ConfigSaveException ? ex.Message : Loc.T("保存新密码失败：") + ex.Message;
                    errorText.Visibility = Visibility.Visible;
                    args.Cancel = true;
                    try { _service.Store.Load(); } catch { }
                }
            };

            await dialog.ShowAsync();
            oldBox.Password = string.Empty;
            newBox.Password = string.Empty;
            confirmBox.Password = string.Empty;

            if (saved)
            {
                _service.NotifyChanged();
                ShowActionMessage(Loc.T("访问密码已修改。没有单独密码的受保护文件夹从现在起使用新密码。"));
            }
            else if (HasAccessPassword(_service))
            {
                _service.NotifyChanged();
            }
        }

        private void SetFolderPassword_Click(object sender, RoutedEventArgs e)
        {
            _ = ShowFolderPasswordDialogAsync();
        }

        private async Task ShowFolderPasswordDialogAsync()
        {
            if (_service is null || _busy) return;
            string? path = GetSelectedFolderPath();
            if (path is null) return;
            bool changing = _service.Store.HasFolderPassword(path);

            var newBox = new PasswordBox { PlaceholderText = Loc.T("单独密码（4–128 个字符）"), MaxWidth = 360, HorizontalAlignment = HorizontalAlignment.Left };
            var confirmBox = new PasswordBox { PlaceholderText = Loc.T("再次输入单独密码"), MaxWidth = 360, HorizontalAlignment = HorizontalAlignment.Left };
            var errorText = new TextBlock { Foreground = ThemeBrush("SystemFillColorCriticalBrush"), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
            var panel = new StackPanel { Spacing = 10 };
            panel.Children.Add(new TextBlock { Text = Loc.T("受保护文件夹：") + path, TextWrapping = TextWrapping.Wrap, Opacity = 0.8 });
            panel.Children.Add(new TextBlock { Text = Loc.T("单独密码"), Opacity = 0.8 });
            panel.Children.Add(newBox);
            panel.Children.Add(new TextBlock { Text = Loc.T("确认单独密码"), Opacity = 0.8 });
            panel.Children.Add(confirmBox);
            panel.Children.Add(errorText);

            var dialog = new ContentDialog
            {
                XamlRoot = this.XamlRoot,
                Title = changing ? Loc.T("修改单独密码") : Loc.T("设置单独密码"),
                Content = panel,
                PrimaryButtonText = Loc.T("保存单独密码"),
                CloseButtonText = Loc.T("取消"),
                DefaultButton = ContentDialogButton.Primary
            };

            bool saved = false;
            dialog.PrimaryButtonClick += (_, args) =>
            {
                string? error = PasswordHasher.Validate(newBox.Password, "单独密码");
                if (error is null && !string.Equals(newBox.Password, confirmBox.Password, StringComparison.Ordinal))
                    error = Loc.T("两次输入的单独密码不一致。");
                if (error is not null)
                {
                    errorText.Text = error;
                    errorText.Visibility = Visibility.Visible;
                    args.Cancel = true;
                    return;
                }

                try
                {
                    _service.Store.SetFolderPassword(path, newBox.Password);
                    _service.Store.Save();
                    saved = true;
                }
                catch (Exception ex)
                {
                    errorText.Text = ex is ConfigSaveException ? ex.Message : Loc.T("保存单独密码失败：") + ex.Message;
                    errorText.Visibility = Visibility.Visible;
                    args.Cancel = true;
                    try { _service.Store.Load(); } catch { }
                }
            };

            await dialog.ShowAsync();
            newBox.Password = string.Empty;
            confirmBox.Password = string.Empty;

            if (saved)
            {
                _service.NotifyChanged();
                RefreshManage(path);
                ShowActionMessage(Loc.T("已为所选文件夹设置单独密码。打开它时需要使用此单独密码。"));
            }
            else if (_service.Store.FolderCount != _folders.Count)
            {
                _service.NotifyChanged();
                RefreshManage(path);
            }
            else
            {
                UpdateSelectedFolderDetails();
            }
        }

        private async void ClearFolderPassword_Click(object sender, RoutedEventArgs e)
        {
            if (_service is null || _busy) return;
            string? path = GetSelectedFolderPath();
            if (path is null || !_service.Store.HasFolderPassword(path)) return;

            var dialog = new ContentDialog
            {
                XamlRoot = this.XamlRoot,
                Title = Loc.T("清除单独密码？"),
                Content = string.Format(Loc.T("将清除以下文件夹的单独密码：\n\n{0}\n\n清除后，打开此文件夹将改用全局访问密码。继续？"), path),
                PrimaryButtonText = Loc.T("清除单独密码"),
                CloseButtonText = Loc.T("取消"),
                DefaultButton = ContentDialogButton.Close
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

            try
            {
                _service.Store.ClearFolderPassword(path);
                _service.SaveAndRefresh();
                RefreshManage(path);
                ShowActionMessage(Loc.T("已清除单独密码；该文件夹将使用全局访问密码。"));
            }
            catch (Exception ex)
            {
                try { _service.Store.Load(); _service.NotifyChanged(); } catch { }
                RefreshManage(path);
                await ShowMessageAsync(Loc.T("保存失败"), ex is ConfigSaveException ? ex.Message : ex.Message);
            }
        }

        // ==================== 通用对话框 ====================

        private async Task ShowMessageAsync(string title, string content)
        {
            if (this.XamlRoot is null) return;
            try
            {
                var dialog = new ContentDialog
                {
                    XamlRoot = this.XamlRoot,
                    Title = title,
                    Content = content,
                    CloseButtonText = Loc.T("确定"),
                    DefaultButton = ContentDialogButton.Close
                };
                await dialog.ShowAsync();
            }
            catch (Exception ex)
            {
                FolderGuard.Core.Log.Error("显示提示对话框失败", ex);
            }
        }
    }
}
