using System;
using System.IO;
using System.Text;

namespace FolderGuard.Core;

/// <summary>轻量日志：写入 %LOCALAPPDATA%\FolderGuard\logs\folder-guard.log（超过 512KB 自动轮换）。</summary>
public static class Log
{
    private static readonly object Gate = new();
    private static string _path = Path.Combine(AppPaths.LogDir, "folder-guard.log");

    public static string FilePath => _path;

    public static void UseDirectory(string? dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) return;
        _path = Path.Combine(dir, "logs", "folder-guard.log");
    }

    public static void Info(string message) => Write("INFO", message, null);

    public static void Warn(string message) => Write("WARN", message, null);

    public static void Error(string context, Exception ex) => Write("ERROR", context, ex);

    private static void Write(string level, string message, Exception? ex)
    {
        try
        {
            lock (Gate)
            {
                string dir = Path.GetDirectoryName(_path)!;
                Directory.CreateDirectory(dir);
                var fi = new FileInfo(_path);
                if (fi.Exists && fi.Length > 512 * 1024) fi.Delete();

                var sb = new StringBuilder();
                sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"))
                  .Append(" [").Append(level).Append("] ")
                  .Append(message);
                if (ex is not null)
                {
                    sb.AppendLine();
                    sb.Append(ex);
                }
                sb.AppendLine();
                File.AppendAllText(_path, sb.ToString(), Encoding.UTF8);
            }
        }
        catch
        {
            // 日志失败绝不影响保护主流程。
        }
    }
}

/// <summary>应用数据目录与启动参数。</summary>
public static class AppPaths
{
    public const string AppFolderName = "FolderGuard";

    /// <summary>受保护配置目录（ProgramData，机器级；配合 ACL 与看门狗）。</summary>
    public static string ConfigDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), AppFolderName);

    public static string DefaultConfigPath => Path.Combine(ConfigDir, "config.json");

    public static string DefaultBackupPath => DefaultConfigPath + ".bak";

    /// <summary>用户主动退出的标记；存在时保活任务与看门狗不再自动拉起/运行。</summary>
    public static string ExitFlagPath => Path.Combine(ConfigDir, "exiting.flag");

    /// <summary>日志目录（保持在本用户 LocalAppData，避免多用户写同一文件）。</summary>
    public static string LogDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppFolderName, "logs");

    /// <summary>旧版本使用的本地目录，仅用于迁移。</summary>
    public static string LegacyLocalDataDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppFolderName);

    /// <summary>旧版本使用的漫游目录，仅用于迁移。</summary>
    public static string LegacyRoamingDataDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppFolderName);
}
