using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using ShutdownTimer.Services;

namespace ShutdownTimer.Pages
{
    /// <summary>
    /// 定时关机页：Windows 时钟（闹钟）风格的卡片列表。
    /// 每个卡片显示大号时间、重复的星期圆圈、下次触发时间以及该条目的启用开关；点击「编辑」打开时钟风格的编辑对话框。
    /// </summary>
    public sealed partial class GeneralPage : Page
    {
        private bool _isLoading = false;
        private List<string> _times = new();

        public GeneralPage()
        {
            this.InitializeComponent();
            ShutdownTimer.Services.Localizer.ApplyOnLoaded(Content as Microsoft.UI.Xaml.FrameworkElement);
            LoadConfig();
        }

        private static Brush ThemeBrush(string key)
            => Application.Current.Resources[key] as Brush ?? new SolidColorBrush(Microsoft.UI.Colors.Gray);

        private void LoadConfig()
        {
            _isLoading = true;
            try
            {
                var config = AppConfig.Load();
                EnableSwitch.IsOn = config.Enabled;
                _times = config.ShutdownTimes != null
                    ? new List<string>(config.ShutdownTimes)
                    : new List<string>();
                AutoStartSwitch.IsOn = StartupManager.IsEnabled();

                RenderTimeEntries();
                ApplyLockState(config);
            }
            finally
            {
                _isLoading = false;
            }
        }

        // ==================== Windows 时钟风格卡片 ====================

        private void RenderTimeEntries()
        {
            TimeCards.Children.Clear();

            if (_times.Count == 0)
            {
                var hint = new TextBlock
                {
                    Text = Loc.T("还没有关机时间。点击下方「添加时间」创建第一个定时。"),
                    Style = Application.Current.Resources["CaptionTextBlockStyle"] as Style,
                    Foreground = ThemeBrush("TextFillColorSecondaryBrush"),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 8)
                };
                TimeCards.Children.Add(hint);
            }

            for (int i = 0; i < _times.Count; i++)
                TimeCards.Children.Add(BuildTimeCard(_times[i], i));

            try { ApplyLockState(AppConfig.Load()); } catch { }
        }

        private FrameworkElement BuildTimeCard(string entry, int index)
        {
            ShutdownTimeUtil.TryParse(entry, out bool enabled, out HashSet<int> days, out int hour, out int minute);

            var card = new Border
            {
                Style = Application.Current.Resources["SettingsCardBorderStyle"] as Style,
                Width = 292,
                Height = 188,
                Margin = new Thickness(0, 0, 12, 12),
                Padding = new Thickness(16, 12, 10, 10),
                CornerRadius = new CornerRadius(8)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // 左侧：大号时间 + 重复描述 + 下次触发
            var left = new StackPanel { Spacing = 0 };
            left.Children.Add(new TextBlock
            {
                Text = $"{hour:D2}:{minute:D2}",
                FontSize = 44,
                FontWeight = Microsoft.UI.Text.FontWeights.Light,
                Foreground = ThemeBrush(enabled ? "TextFillColorPrimaryBrush" : "TextFillColorSecondaryBrush"),
                Opacity = enabled ? 1.0 : 0.55
            });
            left.Children.Add(new TextBlock
            {
                Text = ShutdownTimeUtil.DescribeDays(days),
                Style = Application.Current.Resources["CaptionTextBlockStyle"] as Style,
                Foreground = ThemeBrush("TextFillColorSecondaryBrush")
            });
            left.Children.Add(new TextBlock
            {
                Text = enabled
                    ? NextText(ShutdownTimeUtil.NextOccurrence(entry, DateTime.Now))
                    : Loc.T("已停用"),
                Style = Application.Current.Resources["CaptionTextBlockStyle"] as Style,
                Foreground = ThemeBrush("TextFillColorSecondaryBrush"),
                Opacity = 0.8
            });
            Grid.SetRow(left, 0);
            Grid.SetColumn(left, 0);
            grid.Children.Add(left);

            // 右上角：该条目的启用开关
            var toggle = new ToggleSwitch
            {
                IsOn = enabled,
                MinWidth = 0,
                OnContent = "",
                OffContent = "",
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(toggle, Loc.T("启用此定时"));
            toggle.Toggled += (_, _) =>
            {
                if (_isLoading) return;
                if (index < 0 || index >= _times.Count) return;
                _times[index] = ShutdownTimeUtil.SetEnabled(_times[index], toggle.IsOn);
                SaveConfig();
                RenderTimeEntries();
            };
            Grid.SetRow(toggle, 0);
            Grid.SetColumn(toggle, 1);
            grid.Children.Add(toggle);

            // 底部：星期圆圈 + 编辑按钮
            var bottom = new Grid();
            bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var dayRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 5,
                VerticalAlignment = VerticalAlignment.Center
            };
            foreach (int dow in ShutdownTimeUtil.WeekOrder)
                dayRow.Children.Add(CreateDayCircle(dow, days.Contains(dow)));
            Grid.SetColumn(dayRow, 0);
            bottom.Children.Add(dayRow);

            var editButton = new Button
            {
                Content = Loc.T("编辑"),
                Padding = new Thickness(10, 2, 10, 2),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            editButton.Click += async (_, _) => await ShowTimeDialogAsync(index);
            Grid.SetColumn(editButton, 1);
            bottom.Children.Add(editButton);

            Grid.SetRow(bottom, 1);
            Grid.SetColumnSpan(bottom, 2);
            grid.Children.Add(bottom);

            card.Child = grid;
            return card;
        }

        private static Border CreateDayCircle(int dow, bool selected)
        {
            return new Border
            {
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                BorderBrush = ThemeBrush(selected ? "AccentFillColorDefaultBrush" : "CardStrokeColorDefaultBrush"),
                Background = selected ? ThemeBrush("AccentFillColorDefaultBrush") : null,
                Child = new TextBlock
                {
                    Text = ShutdownTimeUtil.DayShortName(dow),
                    FontSize = 11,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = selected ? ThemeBrush("TextOnAccentFillColorPrimaryBrush") : ThemeBrush("TextFillColorSecondaryBrush")
                }
            };
        }

        private static string NextText(DateTime? next)
        {
            if (next == null) return Loc.T("已停用");
            int diff = (next.Value.Date - DateTime.Today).Days;
            string dayLabel = diff == 0 ? Loc.T("今天")
                : diff == 1 ? Loc.T("明天")
                : ShutdownTimeUtil.DayLongName((int)next.Value.DayOfWeek);
            return Loc.T("下次：") + dayLabel + " " + $"{next.Value.Hour:D2}:{next.Value.Minute:D2}";
        }

        // ==================== 添加 / 编辑对话框（时钟风格） ====================

        private async void AddTimeButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            if (AppConfig.Load().LockShutdown) return;
            await ShowTimeDialogAsync(null);
        }

        private async Task ShowTimeDialogAsync(int? index)
        {
            if (_isLoading) return;
            var check = AppConfig.Load();
            if (check.LockShutdown) return;

            bool isNew = index == null;
            string entry = isNew ? NextDefaultEntry() : _times[index!.Value];
            ShutdownTimeUtil.TryParse(entry, out bool _, out HashSet<int> days, out int hour, out int minute);

            var picker = new TimePicker
            {
                ClockIdentifier = "24HourClock",
                MinuteIncrement = 1,
                Time = new TimeSpan(hour, minute, 0),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(picker, Loc.T("时间选择器"));

            var toggles = new Dictionary<int, ToggleButton>();
            var daysPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            foreach (int dow in ShutdownTimeUtil.WeekOrder)
            {
                var tb = new ToggleButton
                {
                    Content = ShutdownTimeUtil.DayShortName(dow),
                    Width = 36,
                    Height = 36,
                    CornerRadius = new CornerRadius(18),
                    Padding = new Thickness(0),
                    IsChecked = days.Contains(dow)
                };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(tb, ShutdownTimeUtil.DayLongName(dow));
                toggles[dow] = tb;
                daysPanel.Children.Add(tb);
            }

            var hint = new TextBlock
            {
                Text = Loc.T("选择重复的星期（不选 = 每天）"),
                Style = Application.Current.Resources["CaptionTextBlockStyle"] as Style,
                Foreground = ThemeBrush("TextFillColorSecondaryBrush"),
                HorizontalAlignment = HorizontalAlignment.Center
            };

            var panel = new StackPanel { Spacing = 12, MinWidth = 320 };
            panel.Children.Add(picker);
            panel.Children.Add(hint);
            panel.Children.Add(daysPanel);

            var dialog = new ContentDialog
            {
                XamlRoot = this.XamlRoot,
                Title = isNew ? Loc.T("添加定时关机") : Loc.T("编辑定时关机"),
                Content = panel,
                PrimaryButtonText = Loc.T("保存"),
                SecondaryButtonText = isNew ? "" : Loc.T("删除"),
                CloseButtonText = Loc.T("取消"),
                DefaultButton = ContentDialogButton.Primary
            };

            ContentDialogResult result = await dialog.ShowAsync();
            if (result == ContentDialogResult.None) return;

            if (!isNew && result == ContentDialogResult.Secondary)
            {
                if (index!.Value < _times.Count) _times.RemoveAt(index.Value);
                RenderTimeEntries();
                SaveConfig();
                return;
            }
            if (result != ContentDialogResult.Primary) return;

            var selectedDays = new List<int>();
            foreach (var kv in toggles)
            {
                if (kv.Value.IsChecked == true) selectedDays.Add(kv.Key);
            }

            TimeSpan t = picker.Time;
            string formatted = ShutdownTimeUtil.Format(true, selectedDays, t.Hours, t.Minutes);

            if (isNew) _times.Add(formatted);
            else _times[index!.Value] = formatted;

            RenderTimeEntries();
            SaveConfig();
        }

        /// <summary>新加时间段的默认值：取当前时间向后取整的整点，避免重复。</summary>
        private string NextDefaultEntry()
        {
            var now = DateTime.Now;
            int h = (now.Hour + 1) % 24;
            string candidate = $"{h:D2}:00";

            int guard = 0;
            while (_times.Contains(candidate) && guard < 24)
            {
                h = (h + 1) % 24;
                candidate = $"{h:D2}:00";
                guard++;
            }
            return candidate;
        }

        // ==================== 保存 / 锁 定 ====================

        /// <summary>根据锁定状态禁用所有控件</summary>
        private void ApplyLockState(AppConfig config)
        {
            try
            {
                bool locked = config.LockShutdown;

                EnableSwitch.IsEnabled = !locked;
                AutoStartSwitch.IsEnabled = !locked;
                AddTimeButton.IsEnabled = !locked;
                TimeCards.IsHitTestVisible = !locked;
                TimeCards.Opacity = locked ? 0.5 : 1.0;
            }
            catch { }
        }

        private void SaveConfig()
        {
            if (_isLoading) return;

            // 二次保险：被锁定时不允许保存
            var check = AppConfig.Load();
            if (check.LockShutdown) return;

            var config = AppConfig.Load();
            config.Enabled = EnableSwitch.IsOn;
            config.ShutdownTimes = new List<string>(_times);
            config.Save();
        }

        private void EnableSwitch_Toggled(object sender, RoutedEventArgs e)
            => SaveConfig();

        private void AutoStartSwitch_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;

            var check = AppConfig.Load();
            if (check.LockShutdown)
            {
                _isLoading = true;
                AutoStartSwitch.IsOn = StartupManager.IsEnabled();
                _isLoading = false;
                return;
            }

            if (AutoStartSwitch.IsOn)
                StartupManager.Enable();
            else
                StartupManager.Disable();
        }

        private void CancelShutdownButton_Click(object sender, RoutedEventArgs e)
        {
            var check = AppConfig.Load();
            if (check.LockShutdown) return;

            var config = AppConfig.Load();
            config.Enabled = false;
            config.Save();

            _isLoading = true;
            EnableSwitch.IsOn = false;
            _isLoading = false;
        }
    }
}
