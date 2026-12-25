using System;
using System.Collections.Generic;
using System.Linq;

namespace ShutdownTimer.Services
{
    /// <summary>
    /// 定时条目的解析 / 格式化辅助：支持「每天」「指定一个或多个星期」以及每个条目的启用状态。
    /// 存储格式（保持旧配置兼容）：
    ///   HH:mm                 每天
    ///   D:HH:mm               D=0..6（周日=0）单日
    ///   D1,D2,D3:HH:mm        多个星期
    ///   前缀 ! 表示该条目已禁用（例如 !21:30 或 !1,3,5:07:00）
    /// </summary>
    public static class ShutdownTimeUtil
    {
        /// <summary>星期顺序（周一→周日）对应的 DayOfWeek 值。</summary>
        public static readonly int[] WeekOrder = { 1, 2, 3, 4, 5, 6, 0 };

        public static bool IsEnabled(string entry)
            => !string.IsNullOrWhiteSpace(entry) && !entry.TrimStart().StartsWith("!");

        public static string SetEnabled(string entry, bool enabled)
        {
            string body = entry.TrimStart().TrimStart('!');
            return enabled ? body : "!" + body;
        }

        public static bool TryParse(string? entry, out bool enabled, out HashSet<int> days, out int hour, out int minute)
        {
            enabled = true;
            days = new HashSet<int> { 0, 1, 2, 3, 4, 5, 6 };
            hour = 0;
            minute = 0;

            if (string.IsNullOrWhiteSpace(entry)) return false;
            string s = entry.Trim();
            if (s.StartsWith("!"))
            {
                enabled = false;
                s = s.Substring(1).Trim();
            }

            string[] parts = s.Split(':');
            int dayPartIndex = -1;
            if (parts.Length == 3) dayPartIndex = 0;
            else if (parts.Length != 2) return false;

            int hIndex = dayPartIndex + 1;
            if (!int.TryParse(parts[hIndex], out hour) || hour < 0 || hour > 23) return false;
            if (!int.TryParse(parts[hIndex + 1], out minute) || minute < 0 || minute > 59) return false;

            if (dayPartIndex >= 0)
            {
                var set = new HashSet<int>();
                foreach (string token in parts[0].Split(','))
                {
                    if (!int.TryParse(token.Trim(), out int d) || d < 0 || d > 6) return false;
                    set.Add(d);
                }
                if (set.Count == 0) return false;
                days = set;
            }
            return true;
        }

        /// <summary>把 启用状态 / 星期集合 / 时间 格式化成存储字符串。</summary>
        public static string Format(bool enabled, IEnumerable<int>? days, int hour, int minute)
        {
            var set = days == null ? new HashSet<int>() : new HashSet<int>(days.Where(d => d >= 0 && d <= 6));
            string body;
            if (set.Count == 0 || set.Count == 7)
            {
                body = $"{hour:D2}:{minute:D2}";
            }
            else if (set.Count == 1)
            {
                body = $"{set.First()}:{hour:D2}:{minute:D2}";
            }
            else
            {
                string ds = string.Join(",", WeekOrder.Where(set.Contains));
                body = $"{ds}:{hour:D2}:{minute:D2}";
            }
            return enabled ? body : "!" + body;
        }

        /// <summary>该条目是否在指定的时间点触发（考虑启用状态 / 星期 / 时:分）。</summary>
        public static bool Matches(string entry, DateTime now)
        {
            if (!TryParse(entry, out bool enabled, out HashSet<int> days, out int hour, out int minute))
                return false;
            if (!enabled) return false;
            if (!days.Contains((int)now.DayOfWeek)) return false;
            return now.Hour == hour && now.Minute == minute;
        }

        /// <summary>计算下一次触发时间（不启用则返回 null）。</summary>
        public static DateTime? NextOccurrence(string entry, DateTime now)
        {
            if (!TryParse(entry, out bool enabled, out HashSet<int> days, out int hour, out int minute) || !enabled)
                return null;

            for (int offset = 0; offset < 8; offset++)
            {
                DateTime day = now.Date.AddDays(offset);
                if (!days.Contains((int)day.DayOfWeek)) continue;
                DateTime candidate = day.AddHours(hour).AddMinutes(minute);
                if (candidate > now) return candidate;
            }
            return null;
        }

        /// <summary>星期值的本地化短名（一/二/…/日）。</summary>
        public static string DayShortName(int dayOfWeek)
        {
            return dayOfWeek switch
            {
                1 => Loc.T("一"),
                2 => Loc.T("二"),
                3 => Loc.T("三"),
                4 => Loc.T("四"),
                5 => Loc.T("五"),
                6 => Loc.T("六"),
                _ => Loc.T("日")
            };
        }

        /// <summary>星期值的本地化全名（周一…周日）。</summary>
        public static string DayLongName(int dayOfWeek)
        {
            return dayOfWeek switch
            {
                1 => Loc.T("周一"),
                2 => Loc.T("周二"),
                3 => Loc.T("周三"),
                4 => Loc.T("周四"),
                5 => Loc.T("周五"),
                6 => Loc.T("周六"),
                _ => Loc.T("周日")
            };
        }

        public static string DescribeDays(HashSet<int>? days)
        {
            if (days == null || days.Count == 0 || days.Count == 7) return Loc.T("每天");
            if (days.Count == 1) return Loc.T("每周") + DayShortName(days.First());
            return string.Join(Loc.T("、"), WeekOrder.Where(days.Contains).Select(DayShortName));
        }
    }
}
