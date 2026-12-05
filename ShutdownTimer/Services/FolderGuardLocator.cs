using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace ShutdownTimer.Services
{
    /// <summary>
    /// 定位/启动 FolderGuard，供「文件夹保护」页面使用。
    /// 支持联动目录记录、默认安装目录与 %LOCALAPPDATA%\Programs 浅层搜索。
    /// </summary>
    public static class FolderGuardLocator
    {
        public const string DownloadUrl = "https://github.com/MEIMAO-A/FolderGuard/releases/latest";
        private const string SharedDirName = "MEIMAO-A";
        private const string PeerPathFile = "FolderGuard.path";
        private const string ProcessName = "FolderGuard";

        public static string? FindExe()
        {
            try
            {
                string recorded = ReadShared(PeerPathFile);
                if (!string.IsNullOrWhiteSpace(recorded) && File.Exists(recorded)) return recorded;

                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string[] candidates =
                {
                    Path.Combine(local, "Programs", "FolderGuard", "FolderGuard.exe"),
                    Path.Combine(AppContext.BaseDirectory, "FolderGuard.exe")
                };
                foreach (string path in candidates)
                {
                    if (File.Exists(path)) return path;
                }

                string programs = Path.Combine(local, "Programs");
                if (Directory.Exists(programs))
                {
                    foreach (string dir in Directory.EnumerateDirectories(programs))
                    {
                        string found = Directory.EnumerateFiles(dir, "FolderGuard.exe",
                            SearchOption.TopDirectoryOnly).FirstOrDefault() ?? string.Empty;
                        if (found.Length > 0) return found;
                    }
                }
            }
            catch
            {
                // ignore
            }
            return null;
        }

        public static string? GetVersion(string exe)
        {
            try
            {
                return FileVersionInfo.GetVersionInfo(exe).FileVersion;
            }
            catch
            {
                return null;
            }
        }

        public static bool IsMainRunning()
        {
            try
            {
                using EventWaitHandle? handle = EventWaitHandle.OpenExisting(@"Local\FolderGuard.Main");
                return handle is not null;
            }
            catch
            {
                try
                {
                    return Process.GetProcessesByName(ProcessName).Length > 0;
                }
                catch
                {
                    return false;
                }
            }
        }

        public static bool Launch(string exe)
        {
            try
            {
                Process.Start(new ProcessStartInfo(exe)
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(exe)
                });
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool OpenDownloadPage()
        {
            try
            {
                Process.Start(new ProcessStartInfo(DownloadUrl) { UseShellExecute = true });
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string SharedDir
        {
            get
            {
                string common = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), SharedDirName);
                try
                {
                    Directory.CreateDirectory(common);
                    return common;
                }
                catch
                {
                    string local = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), SharedDirName);
                    Directory.CreateDirectory(local);
                    return local;
                }
            }
        }

        private static string ReadShared(string name)
        {
            try
            {
                string path = Path.Combine(SharedDir, name);
                return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
