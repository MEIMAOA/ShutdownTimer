using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace ShutdownTimer.Services
{
    /// <summary>快捷启动项。</summary>
    public class QuickLaunchItem
    {
        public string Name { get; set; } = "";
        public string Target { get; set; } = "";
    }

    /// <summary>课程表单元。Day：1=周一 … 7=周日；Period：第几节（1 开始）。</summary>
    public class TimetableEntry
    {
        public int Day { get; set; }
        public int Period { get; set; }
        public string Subject { get; set; } = "";
    }

    /// <summary>教室工具的持久化数据。</summary>
    public class ClassroomData
    {
        public List<string> PickerNames { get; set; } = new();
        public List<string> PickerHistory { get; set; } = new();
        public List<TimetableEntry> Timetable { get; set; } = new();
        public List<string> DutyNames { get; set; } = new();
        public int DutyGroupSize { get; set; } = 4;
        public DateTime DutyStartDate { get; set; } = DateTime.Today;
        public List<QuickLaunchItem> QuickLaunch { get; set; } = new();
        public int TimerMinutes { get; set; } = 10;
    }

    /// <summary>教室工具数据存储（%APPDATA%\Chronos\classroom.json）。</summary>
    public static class ClassroomStore
    {
        private static readonly object _lock = new();
        private static ClassroomData? _cache;

        public static string ConfigPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Chronos", "classroom.json");

        public static ClassroomData Load()
        {
            lock (_lock)
            {
                if (_cache != null) return _cache;
                try
                {
                    if (File.Exists(ConfigPath))
                    {
                        var data = JsonSerializer.Deserialize<ClassroomData>(File.ReadAllText(ConfigPath));
                        if (data != null)
                        {
                            _cache = data;
                            return _cache;
                        }
                    }
                }
                catch { }
                _cache = new ClassroomData();
                return _cache;
            }
        }

        public static void Save(ClassroomData data)
        {
            lock (_lock)
            {
                _cache = data;
                try
                {
                    string? dir = Path.GetDirectoryName(ConfigPath);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllText(ConfigPath, JsonSerializer.Serialize(data,
                        new JsonSerializerOptions { WriteIndented = true }));
                }
                catch { }
            }
        }
    }
}
