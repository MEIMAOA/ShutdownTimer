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
    /// 自动化页：定时重启 / 定时休眠 采用 Windows 时钟风格的卡片（大号时间 + 星期圆圈 + 开关）。
    /// </summary>
    public sealed partial class AutomationPage : Page
    {
        private bool _loading = false;

        public AutomationPage()
        {
            this.InitializeComponent();
            ShutdownTimer.Services.Localizer.ApplyOnLoaded(Content as Microsoft.UI.Xaml.FrameworkElement);
            Load();
        }

        private static Brush ThemeBrush(string key)
            => Application.Current.Resources[key] as Brush ?? new SolidColorBrush(Microsoft.UI.Colors.Gray);

        private void Load()
        {
            _loading = true;
            try
            {
                var c = AppConfig.Load();
                LockMinutesBox.Value = c.AutoLockMinutes;
            }
            finally { _loading = false; }
            RenderCards();
        }

        private void RenderCards()
        {
            AutoCards.Children.Clear();
            var c = AppConfig.Load();

            AutoCards.Children.Add(BuildTaskCard(true, Loc.T("定时重启"), c.AutoRestartEnabled,
                c.AutoRestartHour, c.AutoRestartMinute, c.AutoRestartDays));
            AutoCards.Children.Add(BuildTaskCard(false, Loc.T("定时休眠"), c.AutoHibernateEnabled,
                c.AutoHibernateHour, c.AutoHibernateMinute, c.AutoHibernateDays));
        }

        private static HashSet<int> NormalizeToSet(List<int>? dayList)
        {
            if (dayList == null || dayList.Count == 0 || dayList.Count >= 7)
                return new HashSet<int> { 0, 1, 2, 3, 4, 5, 6 };
            return new HashSet<int>(dayList);
        }

        private static List<int>? NormalizeDays(IEnumerable<int>? days)
        {
            if (days == null) return null;
            var set = new HashSet<int>(days);
            if (set.Count == 0 || set.Count >= 7) return null;
            var list = new List<int>();
            foreach (int d in ShutdownTimeUtil.WeekOrder)
                if (set.Contains(d)) list.Add(d);
            return list;
        }

        private FrameworkElement BuildTaskCard(bool restart, string title, bool enabled, int hour, int minute, List<int>? dayList)
        {
            HashSet<int> days = NormalizeToSet(dayList);
            string entry = ShutdownTimeUtil.Format(enabled, days, hour, minute);

            var card = new Border
            {
                Style = Application.Current.Resources["SettingsCardBorderStyle"] as Style,
                Width = 292,
                Height = 188,
                Margin = new Thickness(0, 0, 12, 12),
                Padding = new Thickness(16, 12, 10, 10),
                CornerRadius = new CornerRadius(8)
            };

            var root = new StackPanel { Spacing = 0 };

            // 标题 + 开关
            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var titleBlock = new TextBlock
            {
                Text = title,
                Style = Application.Current.Resources["BodyStrongTextBlockStyle"] as Style,
                Foreground = ThemeBrush("TextFillColorPrimaryBrush"),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(titleBlock, 0);
            top.Children.Add(titleBlock);

            var toggle = new ToggleSwitch
            {
                IsOn = enabled,
                MinWidth = 0,
                OnContent = "",
                OffContent = "",
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(toggle, title);
            toggle.Toggled += (_, _) =>
            {
                if (_loading) return;
                SaveAuto(restart, toggle.IsOn, hour, minute, dayList);
                RenderCards();
            };
            Grid.SetColumn(toggle, 1);
            top.Children.Add(toggle);
            root.Children.Add(top);

            // 大号时间
            root.Children.Add(new TextBlock
            {
                Text = $"{hour:D2}:{minute:D2}",
                FontSize = 44,
                FontWeight = Microsoft.UI.Text.FontWeights.Light,
                Foreground = ThemeBrush(enabled ? "TextFillColorPrimaryBrush" : "TextFillColorSecondaryBrush"),
                Opacity = enabled ? 1.0 : 0.55,
                Margin = new Thickness(0, -6, 0, 0)
            });

            root.Children.Add(new TextBlock
            {
                Text = ShutdownTimeUtil.DescribeDays(days),
                Style = Application.Current.Resources["CaptionTextBlockStyle"] as Style,
                Foreground = ThemeBrush("TextFillColorSecondaryBrush")
            });

            root.Children.Add(new TextBlock
            {
                Text = enabled
                    ? NextText(ShutdownTimeUtil.NextOccurrence(entry, DateTime.Now))
                    : Loc.T("已停用"),
                Style = Application.Current.Resources["CaptionTextBlockStyle"] as Style,
                Foreground = ThemeBrush("TextFillColorSecondaryBrush"),
                Opacity = 0.8
            });

            // 底部：星期圆圈 + 编辑按钮
            var bottom = new Grid { Margin = new Thickness(0, 4, 0, 0) };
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
            editButton.Click += async (_, _) => await ShowEditDialogAsync(restart);
            Grid.SetColumn(editButton, 1);
            bottom.Children.Add(editButton);

            root.Children.Add(bottom);

            card.Child = root;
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

        private void SaveAuto(bool restart, bool enabled, int hour, int minute, List<int>? days)
        {
            var c = AppConfig.Load();
            if (restart)
            {
                c.AutoRestartEnabled = enabled;
                c.AutoRestartHour = hour;
                c.AutoRestartMinute = minute;
                c.AutoRestartDays = NormalizeDays(days);
            }
            else
            {
                c.AutoHibernateEnabled = enabled;
                c.AutoHibernateHour = hour;
                c.AutoHibernateMinute = minute;
                c.AutoHibernateDays = NormalizeDays(days);
            }
            c.Save();
        }

        private async Task ShowEditDialogAsync(bool restart)
        {
            var c = AppConfig.Load();
            int hour = restart ? c.AutoRestartHour : c.AutoHibernateHour;
            int minute = restart ? c.AutoRestartMinute : c.AutoHibernateMinute;
            HashSet<int> days = NormalizeToSet(restart ? c.AutoRestartDays : c.AutoHibernateDays);
            bool enabled = restart ? c.AutoRestartEnabled : c.AutoHibernateEnabled;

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
                Title = restart ? Loc.T("定时重启") : Loc.T("定时休眠"),
                Content = panel,
                PrimaryButtonText = Loc.T("保存"),
                CloseButtonText = Loc.T("取消"),
                DefaultButton = ContentDialogButton.Primary
            };

            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

            var selectedDays = new List<int>();
            foreach (var kv in toggles)
            {
                if (kv.Value.IsChecked == true) selectedDays.Add(kv.Key);
            }
            TimeSpan t = picker.Time;
            SaveAuto(restart, enabled, t.Hours, t.Minutes, selectedDays);
            RenderCards();
        }

        private void LockMinutes_Changed(NumberBox s, NumberBoxValueChangedEventArgs a)
        {
            if (_loading) return;
            var c = AppConfig.Load();
            c.AutoLockMinutes = double.IsNaN(s.Value) ? 0 : (int)s.Value;
            c.Save();
        }

        private void TestLock_Click(object sender, RoutedEventArgs e)
        {
            ShutdownHelper.Lock();
        }

        private void TestHibernate_Click(object sender, RoutedEventArgs e)
        {
            ShutdownHelper.Hibernate();
        }

        private void Abort_Click(object sender, RoutedEventArgs e)
        {
            var c = AppConfig.Load();
            c.AutoRestartEnabled = false;
            c.AutoHibernateEnabled = false;
            c.Save();
            RenderCards();
        }
    }
}
