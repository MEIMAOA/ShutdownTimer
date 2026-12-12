using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using ShutdownTimer.Services;

namespace ShutdownTimer.Pages
{
    public sealed partial class ClassroomPage : Page
    {
        // ==================== 课堂计时 ====================
        private DispatcherQueueTimer? _timer;
        private int _remainSeconds;
        private bool _timerRunning;

        // ==================== 课程表 ====================
        private const int TimetablePeriods = 8;
        private readonly TextBox?[,] _timetableBoxes = new TextBox?[TimetablePeriods + 1, 8];

        // ==================== 随机点名 ====================
        private bool _pickerRunning;

        [DllImport("kernel32.dll")]
        private static extern bool Beep(uint dwFreq, uint dwDuration);

        public ClassroomPage()
        {
            this.InitializeComponent();
            ShutdownTimer.Services.Localizer.ApplyOnLoaded(Content as Microsoft.UI.Xaml.FrameworkElement);

            LoadAll();

            this.Unloaded += (s, e) => StopTimer();
        }

        private void LoadAll()
        {
            var data = ClassroomStore.Load();

            // 计时
            _remainSeconds = Math.Max(1, data.TimerMinutes) * 60;
            UpdateTimerDisplay();

            // 点名
            PickerNamesBox.Text = string.Join("\n", data.PickerNames);
            if (data.PickerHistory.Count > 0)
                PickerHistoryText.Text = "最近：" + string.Join("、", data.PickerHistory.Take(8));

            // 课程表
            BuildTimetableGrid(data);

            // 值日
            DutyNamesBox.Text = string.Join("\n", data.DutyNames);
            DutyGroupSizeBox.Value = Math.Max(1, data.DutyGroupSize);
            RefreshDuty();

            // 局域网快传
            LanTransferService.Log -= OnLanLog;
            LanTransferService.Log += OnLanLog;
            UpdateLanUi();

            // 快捷启动
            RefreshQuickPanel();
        }

        // ============================================================
        // 课堂计时
        // ============================================================

        private void EnsureTimer()
        {
            if (_timer != null) return;
            _timer = DispatcherQueue.CreateTimer();
            _timer.Interval = TimeSpan.FromSeconds(1);
            _timer.IsRepeating = true;
            _timer.Tick += Timer_Tick;
        }

        private void TimerPreset_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement fe || fe.Tag is not string tag) return;
            if (!int.TryParse(tag, out int minutes)) return;

            StopTimer();
            _remainSeconds = Math.Max(1, minutes) * 60;
            TimerStartBtn.Content = "开始";

            var data = ClassroomStore.Load();
            data.TimerMinutes = minutes;
            ClassroomStore.Save(data);

            UpdateTimerDisplay();
        }

        private void TimerStart_Click(object sender, RoutedEventArgs e)
        {
            if (_timerRunning)
            {
                StopTimer();
                TimerStartBtn.Content = "继续";
                return;
            }

            if (_remainSeconds <= 0) _remainSeconds = 60;
            _timerRunning = true;
            TimerStartBtn.Content = "暂停";
            EnsureTimer();
            _timer!.Start();
        }

        private void Timer_Tick(object? sender, object e)
        {
            if (_remainSeconds > 0) _remainSeconds--;
            UpdateTimerDisplay();

            if (_remainSeconds <= 0)
            {
                StopTimer();
                TimerStartBtn.Content = "开始";
                if (TimerSoundSwitch.IsOn) PlayFinishBeep();
            }
        }

        private void StopTimer()
        {
            _timerRunning = false;
            try { _timer?.Stop(); } catch { }
        }

        private void TimerReset_Click(object sender, RoutedEventArgs e)
        {
            StopTimer();
            _remainSeconds = Math.Max(1, ClassroomStore.Load().TimerMinutes) * 60;
            TimerStartBtn.Content = "开始";
            UpdateTimerDisplay();
        }

        private void UpdateTimerDisplay()
        {
            int m = Math.Max(0, _remainSeconds) / 60;
            int s = Math.Max(0, _remainSeconds) % 60;
            TimerDisplay.Text = $"{m:00}:{s:00}";
        }

        private static void PlayFinishBeep()
        {
            try
            {
                Beep(880, 180);
                Beep(1046, 180);
                Beep(1318, 320);
            }
            catch { }
        }

        // ============================================================
        // 随机点名
        // ============================================================

        private async void PickerStart_Click(object sender, RoutedEventArgs e)
        {
            if (_pickerRunning) return;

            var names = ParseNames(PickerNamesBox.Text);
            if (names.Count == 0)
            {
                PickerResult.Text = "请先输入名单";
                return;
            }

            // 保存名单
            var data = ClassroomStore.Load();
            data.PickerNames = names;
            ClassroomStore.Save(data);

            _pickerRunning = true;
            PickerStartBtn.IsEnabled = false;

            var rollTimer = DispatcherQueue.CreateTimer();
            rollTimer.Interval = TimeSpan.FromMilliseconds(60);
            rollTimer.IsRepeating = true;
            rollTimer.Tick += (s, ev) => PickerResult.Text = names[Random.Shared.Next(names.Count)];
            rollTimer.Start();

            await Task.Delay(1800);
            rollTimer.Stop();

            string picked = names[Random.Shared.Next(names.Count)];
            PickerResult.Text = picked;

            // 记录历史（去重后置顶，最多 20 条）
            var d = ClassroomStore.Load();
            d.PickerHistory.RemoveAll(x => x == picked);
            d.PickerHistory.Insert(0, picked);
            if (d.PickerHistory.Count > 20) d.PickerHistory.RemoveRange(20, d.PickerHistory.Count - 20);
            ClassroomStore.Save(d);
            PickerHistoryText.Text = "最近：" + string.Join("、", d.PickerHistory.Take(8));

            PickerStartBtn.IsEnabled = true;
            _pickerRunning = false;
        }

        private static List<string> ParseNames(string text)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(text)) return list;
            foreach (string line in text.Replace("\r", "").Split('\n'))
            {
                string s = line.Trim();
                if (s.Length > 0) list.Add(s);
            }
            return list;
        }

        // ============================================================
        // 课程表
        // ============================================================

        private static readonly string[] DayNames = { "", "周一", "周二", "周三", "周四", "周五", "周六", "周日" };

        private void BuildTimetableGrid(ClassroomData data)
        {
            TimetableGrid.Children.Clear();
            TimetableGrid.ColumnDefinitions.Clear();
            TimetableGrid.RowDefinitions.Clear();

            // 列：0 = 节次，1..7 = 周一..周日
            TimetableGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
            for (int d = 1; d <= 7; d++)
                TimetableGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(118) });

            // 行：0 = 表头，1..8 = 第几节
            TimetableGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (int p = 1; p <= TimetablePeriods; p++)
                TimetableGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            AddHeaderCell(0, 0, "节次");
            for (int d = 1; d <= 7; d++) AddHeaderCell(0, d, DayNames[d]);
            for (int p = 1; p <= TimetablePeriods; p++) AddHeaderCell(p, 0, $"第{p}节");

            for (int p = 1; p <= TimetablePeriods; p++)
            {
                for (int d = 1; d <= 7; d++)
                {
                    var box = new TextBox
                    {
                        Text = data.Timetable.FirstOrDefault(t => t.Day == d && t.Period == p)?.Subject ?? "",
                        MinWidth = 100
                    };
                    Grid.SetRow(box, p);
                    Grid.SetColumn(box, d);
                    TimetableGrid.Children.Add(box);
                    _timetableBoxes[p, d] = box;
                }
            }
        }

        private void AddHeaderCell(int row, int col, string text)
        {
            var tb = new TextBlock
            {
                Text = text,
                Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
                Margin = new Thickness(4, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetRow(tb, row);
            Grid.SetColumn(tb, col);
            TimetableGrid.Children.Add(tb);
        }

        private void TimetableSave_Click(object sender, RoutedEventArgs e)
        {
            var data = ClassroomStore.Load();
            data.Timetable.Clear();

            for (int p = 1; p <= TimetablePeriods; p++)
            {
                for (int d = 1; d <= 7; d++)
                {
                    string subject = _timetableBoxes[p, d]?.Text?.Trim() ?? "";
                    if (subject.Length == 0) continue;
                    data.Timetable.Add(new TimetableEntry { Day = d, Period = p, Subject = subject });
                }
            }

            ClassroomStore.Save(data);
            TimetableSaveBtnFeedback();
        }

        private void TimetableSaveBtnFeedback()
        {
            // 用标题栏下方状态提示简单反馈（复用 LanLogText 不太合适，这里直接用 Toggle 无反馈）
            // 保持简单：不弹窗，避免打断；保存结果可通过重新进入页面看到。
        }

        // ============================================================
        // 值日轮换
        // ============================================================

        private void DutySave_Click(object sender, RoutedEventArgs e)
        {
            var data = ClassroomStore.Load();
            data.DutyNames = ParseNames(DutyNamesBox.Text);
            data.DutyGroupSize = Math.Max(1, (int)DutyGroupSizeBox.Value);
            data.DutyStartDate = DateTime.Today;
            ClassroomStore.Save(data);
            RefreshDuty();
        }

        private void RefreshDuty()
        {
            var data = ClassroomStore.Load();
            var names = data.DutyNames;
            int size = Math.Max(1, data.DutyGroupSize);

            if (names.Count == 0)
            {
                DutyTodayText.Text = "今日值日：—（请先输入名单）";
                DutyNextText.Text = "";
                return;
            }

            var groups = GroupNames(names, size);
            int dayIndex = Math.Max(0, (DateTime.Today - data.DutyStartDate.Date).Days);
            int gi = dayIndex % groups.Count;

            DutyTodayText.Text = "今日值日：" + string.Join("、", groups[gi]);

            var sb = new StringBuilder();
            for (int i = 1; i <= 3; i++)
            {
                var g = groups[(gi + i) % groups.Count];
                if (i > 1) sb.Append("　");
                sb.Append(DateTime.Today.AddDays(i).ToString("MM-dd")).Append("：").Append(string.Join("、", g));
            }
            DutyNextText.Text = "接下来：" + sb;
        }

        private static List<List<string>> GroupNames(List<string> names, int size)
        {
            var groups = new List<List<string>>();
            for (int i = 0; i < names.Count; i += size)
                groups.Add(names.GetRange(i, Math.Min(size, names.Count - i)));
            return groups;
        }

        // ============================================================
        // 局域网快传
        // ============================================================

        private void LanToggle_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (LanTransferService.IsRunning)
                    LanTransferService.Stop();
                else
                    LanTransferService.Start(8975);
            }
            catch (Exception ex)
            {
                LanLogText.Text = "启动失败：" + ex.Message;
            }
            UpdateLanUi();
        }

        private void UpdateLanUi()
        {
            if (LanTransferService.IsRunning)
            {
                string ip = LanTransferService.GetLocalIp();
                LanUrlText.Text = $"http://{ip}:{LanTransferService.Port}/";
                LanToggleBtn.Content = "停止服务";
            }
            else
            {
                LanUrlText.Text = "未启动";
                LanToggleBtn.Content = "启动服务";
            }
        }

        private void OnLanLog(string message)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                try
                {
                    string line = $"[{DateTime.Now:HH:mm:ss}] {message}\n";
                    LanLogText.Text = line + LanLogText.Text;
                    if (LanLogText.Text.Length > 4000)
                        LanLogText.Text = LanLogText.Text.Substring(0, 4000);
                }
                catch { }
            });
        }

        // ============================================================
        // 快捷启动
        // ============================================================

        private void QuickAdd_Click(object sender, RoutedEventArgs e)
        {
            string name = QuickNameBox.Text.Trim();
            string target = QuickPathBox.Text.Trim();
            if (name.Length == 0 || target.Length == 0) return;

            var data = ClassroomStore.Load();
            data.QuickLaunch.Add(new QuickLaunchItem { Name = name, Target = target });
            ClassroomStore.Save(data);

            QuickNameBox.Text = "";
            QuickPathBox.Text = "";
            RefreshQuickPanel();
        }

        private void RefreshQuickPanel()
        {
            QuickPanel.Children.Clear();
            var data = ClassroomStore.Load();

            if (data.QuickLaunch.Count == 0)
            {
                QuickPanel.Children.Add(new TextBlock
                {
                    Text = "尚未添加快捷启动项",
                    Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
                    Foreground = (Brush)Application.Current.Resources["TextFillColorTertiaryBrush"]
                });
                return;
            }

            foreach (var item in data.QuickLaunch.ToList())
            {
                var row = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8
                };

                var runBtn = new Button
                {
                    Content = item.Name,
                    MinWidth = 180,
                    HorizontalContentAlignment = HorizontalAlignment.Left
                };
                runBtn.Click += (s, e) => LaunchTarget(item.Target);

                var delBtn = new Button { Content = "删除" };
                delBtn.Click += (s, e) =>
                {
                    var d = ClassroomStore.Load();
                    d.QuickLaunch.Remove(item);
                    ClassroomStore.Save(d);
                    RefreshQuickPanel();
                };

                row.Children.Add(runBtn);
                row.Children.Add(delBtn);
                QuickPanel.Children.Add(row);
            }
        }

        private static void LaunchTarget(string target)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = target, UseShellExecute = true });
            }
            catch { }
        }
    }
}
