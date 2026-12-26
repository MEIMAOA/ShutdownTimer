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
        // 正在后台加密的文件夹（同一文件夹不重复启用；跨页面实例共享）
        private static readonly HashSet<string> EnhancingFolders = new(StringComparer.OrdinalIgnoreCase);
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
            UpdateVaultUi();
            // 增强保护为必选项：历史未加密的受保护文件夹也在后台自动补做
            StartBackgroundEnhance(_folders);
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

            bool enhanced = store.IsEnhanced(path);
            if (enhanced)
            {
                EnhancedHint.Text = Loc.T("已启用：文件内容由 EFS 加密，ACL 仅允许当前用户、SYSTEM 与管理员；原密码遮罩仍然保留。");
            }
            else if (EnhancingFolders.Contains(path))
            {
                EnhancedHint.Text = Loc.T("正在后台加密：将使用 Windows EFS 加密文件内容并收紧 ACL（仅 NTFS）…");
            }
            else
            {
                EnhancedHint.Text = Loc.T("未启用：启用后使用 Windows EFS 加密文件内容并收紧 ACL（仅 NTFS），其他用户与 PE 无法读取。");
            }
            EnhancedStateText.Text = Loc.T("必须启用");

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

        private async void TryUnlock()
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
            _service.SetSessionPassword(password);
            UnlockPasswordBox.Password = string.Empty;
            UnlockErrorText.Visibility = Visibility.Collapsed;

            // 验证通过后自动解锁访问（用密码派生密钥解密 + 恢复 ACL），否则受保护文件夹仍处于硬锁定状态，
            // 页面里的添加子文件夹 / 增强保护等操作会因 ACL 被移除而失败。
            bool unlockedOk = false;
            string unlockError = "";
            try
            {
                var r = await _service.UnlockAccessAsync();
                unlockedOk = r.ok;
                unlockError = r.error;
            }
            catch (Exception ex) { unlockError = ex.Message; }

            RefreshAll();

            if (unlockedOk)
                ShowActionMessage(Loc.T("已解锁访问。用完请点击「加密并重新锁定」。"));
            else if (!string.IsNullOrEmpty(unlockError))
                ShowActionMessage(Loc.T("解锁失败：") + unlockError);

            UpdateVaultUi();
        }

        // ==================== 状态操作 ====================

        private void Refresh_Click(object sender, RoutedEventArgs e) => RefreshManage();

        private async void Relock_Click(object sender, RoutedEventArgs e)
        {
            if (_service is null) return;
            if (_service.IsAccessUnlocked)
            {
                var (ok, error) = await _service.RelockAccessAsync();
                if (ok)
                {
                    ShowActionMessage(Loc.T("已加密并重新锁定。"));
                    NotificationService.Show(Loc.T("加密完成"), Loc.T("已完成加密并重新锁定所有受保护文件夹。"));
                }
                else
                {
                    ShowActionMessage(Loc.T("加密失败：") + error);
                    NotificationService.Show(Loc.T("加密失败"), error);
                }
                UpdateVaultUi();
                return;
            }
            _service.RelockAll();
            ShowActionMessage(Loc.T("已清除所有资源管理器窗口的临时解锁状态。再次打开受保护文件夹时需要重新输入密码。"));
        }

        // ==================== A + B：硬锁定 + 密码派生密钥加密 ====================

        private void UpdateVaultUi()
        {
            if (_service is null) return;
            try
            {
                bool unlocked = _service.IsAccessUnlocked;
                VaultStateText.Text = unlocked ? Loc.T("已解锁") : Loc.T("已锁定");
                VaultStateText.Foreground = ThemeBrush(unlocked
                    ? "SystemFillColorSuccessBrush" : "SystemFillColorCautionBrush");
                VaultStatusText.Text = unlocked
                    ? Loc.T("已临时解锁：受保护文件夹已用密码派生密钥解密并恢复访问。用完请点击「加密并重新锁定」，或 10 分钟后自动重新加密。")
                    : Loc.T("已硬锁定：未解锁时任何程序都无法读取或复制受保护文件夹；文件内容由密码派生密钥（PBKDF2 + AES-256-GCM）加密保存，解锁后临时解密。");
                VaultUnlockButton.IsEnabled = !unlocked;
                VaultRelockButton.IsEnabled = unlocked;
            }
            catch { }
        }

        private async void VaultUnlock_Click(object sender, RoutedEventArgs e)
        {
            if (_service is null || _busy) return;
            _busy = true;
            ShowActionMessage(Loc.T("正在用密码派生密钥解密并解锁访问…"));
            try
            {
                var (ok, error) = await _service.UnlockAccessAsync();
                if (ok)
                {
                    ShowActionMessage(Loc.T("已解锁访问。用完请点击「加密并重新锁定」。"));
                }
                else
                {
                    ShowActionMessage(Loc.T("解锁失败：") + error);
                    await ShowMessageAsync(Loc.T("解锁失败"), error);
                }
            }
            catch (Exception ex)
            {
                ShowActionMessage(Loc.T("解锁失败：") + ex.Message);
            }
            finally
            {
                _busy = false;
                UpdateVaultUi();
            }
        }

        private async void VaultRelock_Click(object sender, RoutedEventArgs e)
        {
            if (_service is null || _busy) return;
            _busy = true;
            ShowActionMessage(Loc.T("正在加密并重新锁定…"));
            try
            {
                var (ok, error) = await _service.RelockAccessAsync();
                if (ok)
                {
                    ShowActionMessage(Loc.T("已加密并重新锁定。"));
                    NotificationService.Show(Loc.T("加密完成"), Loc.T("已完成加密并重新锁定所有受保护文件夹。"));
                }
                else
                {
                    ShowActionMessage(Loc.T("加密失败：") + error);
                    NotificationService.Show(Loc.T("加密失败"), error);
                    await ShowMessageAsync(Loc.T("加密失败"), error);
                }
            }
            catch (Exception ex)
            {
                ShowActionMessage(Loc.T("加密失败：") + ex.Message);
                NotificationService.Show(Loc.T("加密失败"), ex.Message);
            }
            finally
            {
                _busy = false;
                UpdateVaultUi();
            }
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
                ShowActionMessage(string.Format(Loc.T("已添加受保护文件夹：{0}。正在后台加密…"), canonical));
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
                            // 硬锁定状态下先恢复当前用户 ACL，再用会话密钥解密，最后解除 EFS + ACL
                            FolderProtectionEnhancer.UnlockAccess(selected, out _);
                            if (!_service.DecryptFolderWithSessionKey(selected, out string vaultErr))
                                return (false, vaultErr);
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

        // ==================== EFS + ACL 增强保护（必须启用，后台加密）====================

        /// <summary>
        /// 增强保护（EFS + ACL）为必选项：为尚未启用的受保护文件夹在后台自动加密。
        /// 不阻塞界面；完成后更新配置并刷新列表，失败则给出提示。
        /// </summary>
        private void StartBackgroundEnhance(IEnumerable<string> candidates)
        {
            if (_service is null) return;
            var store = _service.Store;
            foreach (string path in candidates.ToList())
            {
                string p = path;
                if (string.IsNullOrWhiteSpace(p)) continue;
                if (store.IsEnhanced(p)) continue;
                if (!EnhancingFolders.Add(p)) continue;

                ShowActionMessage(string.Format(Loc.T("正在后台加密：{0}…"), p));
                _ = Task.Run(() =>
                {
                    bool ok;
                    string error;
                    try
                    {
                        // 保险：如果该文件夹仍处于硬锁定（ACL 已被移除），先临时恢复当前用户访问再启用增强保护
                        FolderProtectionEnhancer.UnlockAccess(p, out _);
                        ok = FolderProtectionEnhancer.Enable(p, out error);
                        if (ok)
                        {
                            // B：密码派生密钥加密文件内容 + 移除当前用户 ACL（硬锁定）
                            var svc = _service;
                            if (svc != null && !svc.EncryptAndLockFolder(p, out string vaultErr))
                            {
                                ok = false;
                                error = vaultErr;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        ok = false;
                        error = ex.Message;
                        FolderGuard.Core.Log.Error("后台启用增强保护失败", ex);
                    }

                    DispatcherQueue.TryEnqueue(() =>
                    {
                        EnhancingFolders.Remove(p);
                        try
                        {
                            if (ok)
                            {
                                store.SetEnhanced(p, true);
                                try { _service?.SaveAndRefresh(); } catch { }
                                ShowActionMessage(string.Format(Loc.T("已在后台启用增强保护（EFS + ACL）：{0}"), p));
                                NotificationService.Show(Loc.T("加密完成"), string.Format(Loc.T("已完成加密并锁定：{0}"), p));
                                RefreshManage(GetSelectedFolderPath());
                            }
                            else
                            {
                                ShowActionMessage(Loc.T("增强保护操作失败：") + error);
                                NotificationService.Show(Loc.T("加密失败"), error);
                                UpdateSelectedFolderDetails();
                                UpdateStatus();
                                if (!string.IsNullOrEmpty(error) && error.Contains("退出码 5"))
                                    _ = ShowAclRepairPromptAsync(p);
                            }
                        }
                        catch { }
                    });
                });
            }
        }

        /// <summary>
        /// icacls 退出码 5（拒绝访问）：通常因为该文件夹的所有者不是当前用户。
        /// 提示用户以管理员身份（UAC）重置该文件夹的 ACL，然后重试增强保护。
        /// </summary>
        private async Task ShowAclRepairPromptAsync(string folder)
        {
            try
            {
                var dialog = new ContentDialog
                {
                    XamlRoot = this.XamlRoot,
                    Title = Loc.T("无法修改文件夹权限"),
                    Content = string.Format(Loc.T("无法修改以下文件夹的访问权限（ACL），通常是因为该文件夹的所有者不是当前用户，需要管理员权限才能修复：\n\n{0}\n\n是否以管理员身份重置该文件夹的权限并重试？"), folder),
                    PrimaryButtonText = Loc.T("以管理员身份修复"),
                    CloseButtonText = Loc.T("取消"),
                    DefaultButton = ContentDialogButton.Primary
                };
                if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

                ShowActionMessage(Loc.T("正在以管理员身份重置权限…"));
                bool ok;
                string err;
                try
                {
                    (ok, err) = await Task.Run(() =>
                    {
                        bool r = FolderProtectionEnhancer.TryRepairAsAdmin(folder, out int _, out string e);
                        return (r, e);
                    });
                }
                catch (Exception ex) { ok = false; err = ex.Message; }

                if (!ok)
                {
                    ShowActionMessage(Loc.T("重置权限失败：") + err);
                    await ShowMessageAsync(Loc.T("重置权限失败"), err);
                    return;
                }

                ShowActionMessage(Loc.T("已重置权限，正在重新加密…"));
                RefreshManage(GetSelectedFolderPath());
            }
            catch { }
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
            string newPasswordSnapshot = newBox.Password;
            oldBox.Password = string.Empty;
            newBox.Password = string.Empty;
            confirmBox.Password = string.Empty;

            if (saved)
            {
                _service.NotifyChanged();
                ShowActionMessage(Loc.T("访问密码已修改。没有单独密码的受保护文件夹从现在起使用新密码。"));

                // 密码派生密钥随密码变化：用新密码重新派生并重加密
                try
                {
                    var (reOk, reErr) = await _service.ReKeyVaultAsync(newPasswordSnapshot);
                    if (!reOk)
                    {
                        ShowActionMessage(Loc.T("访问密码已修改，但重新加密失败：") + reErr);
                        NotificationService.Show(Loc.T("加密失败"), reErr);
                    }
                }
                catch (Exception ex)
                {
                    NotificationService.Show(Loc.T("加密失败"), ex.Message);
                }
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
