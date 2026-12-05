using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace ShutdownTimer.Services
{
    /// <summary>
    /// 与 FolderGuard 联动：互相进程守护。
    /// - 共享目录 %ProgramData%\MEIMAO-A 交换程序路径与“正常退出”标记；
    /// - FolderGuard 主进程不在（命名事件消失）且不是正常退出时，自动拉起它；
    /// - 正常退出时写标记，避免被 FolderGuard 反向拉起。
    /// 三个版本（正式/教育/定制）共用此代码。
    /// </summary>
    public static class LinkedGuard
    {
        private const string SharedDirName = "MEIMAO-A";
        private const string PeerProcess = "FolderGuard";
        private const string PeerExe = "FolderGuard.exe";
        private const string SelfFlagName = "ShutdownTimer.exited";
        private const string PeerFlagName = "FolderGuard.exited";
        private const string PeerPathName = "FolderGuard.path";
        private const string SelfPathName = "ShutdownTimer.path";
        private const string FolderGuardEventName = @"Local\FolderGuard.Main";
        private const string SelfEventName = @"Local\ShutdownTimer.Main";

        private static EventWaitHandle? _selfEvent;
        private static Timer? _timer;

        public static void StartMain()
        {
            try
            {
                string? self = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(self))
                {
                    WriteText(SelfPathName, self);
                }
                WriteText(SelfFlagName, "0");
                _selfEvent = new EventWaitHandle(false, EventResetMode.ManualReset, SelfEventName);
            }
            catch
            {
                // 联动失败不影响主程序。
            }

            _timer = new Timer(_ => Tick(), null, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5));
        }

        /// <summary>正常退出时调用：写退出标记，避免被 FolderGuard 重新拉起。</summary>
        public static void MarkExited()
        {
            try { WriteText(SelfFlagName, "1"); } catch { }
            try { _selfEvent?.Dispose(); } catch { }
            _selfEvent = null;
            try { _timer?.Dispose(); } catch { }
            _timer = null;
        }

        private static void Tick()
        {
            try
            {
                if (IsFlagSet(SelfFlagName)) return;

                string? peer = FindPeer();
                if (peer is null) return;
                if (IsFlagSet(PeerFlagName) || IsFolderGuardExitedFile()) return;
                if (FolderGuardAlive()) return;
                // 仅在 FolderGuard 已注册“静默提权任务”时拉起，避免触发一次 UAC。
                if (!FolderGuardLaunchTaskExists()) return;

                Process.Start(new ProcessStartInfo(peer)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(peer)
                });
            }
            catch
            {
                // 联动失败忽略。
            }
        }

        private static bool FolderGuardAlive()
        {
            try
            {
                using EventWaitHandle? handle = EventWaitHandle.OpenExisting(FolderGuardEventName);
                return handle is not null;
            }
            catch
            {
                return false;
            }
        }

        private static bool FolderGuardLaunchTaskExists()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    Arguments = "/Query /TN \"FolderGuard-Launch\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using Process? process = Process.Start(psi);
                if (process is null) return false;
                process.WaitForExit(10000);
                return process.ExitCode == 0;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>兼容 FolderGuard 自己的退出标记文件。</summary>
        private static bool IsFolderGuardExitedFile()
        {
            try
            {
                string path = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "FolderGuard", "exiting.flag");
                return File.Exists(path) &&
                       string.Equals(File.ReadAllText(path).Trim(), "1", StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }

        private static string? FindPeer()
        {
            try
            {
                string recorded = ReadText(PeerPathName);
                if (!string.IsNullOrWhiteSpace(recorded) && File.Exists(recorded)) return recorded;

                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string[] candidates =
                {
                    Path.Combine(local, "Programs", "FolderGuard", PeerExe),
                    Path.Combine(AppContext.BaseDirectory, PeerExe),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "FolderGuard", PeerExe)
                };
                foreach (string path in candidates)
                {
                    if (File.Exists(path)) return path;
                }

                string programs = Path.Combine(local, "Programs");
                if (Directory.Exists(programs))
                {
                    try
                    {
                        foreach (string dir in Directory.EnumerateDirectories(programs))
                        {
                            string found = Directory.EnumerateFiles(dir, "FolderGuard*.exe",
                                SearchOption.TopDirectoryOnly).FirstOrDefault() ?? string.Empty;
                            if (found.Length > 0 && !found.Contains("Guard.exe", StringComparison.OrdinalIgnoreCase))
                            {
                                return found;
                            }
                        }
                    }
                    catch
                    {
                        // ignore
                    }
                }
            }
            catch
            {
                // ignore
            }
            return null;
        }

        private static bool IsFlagSet(string name)
        {
            try
            {
                return string.Equals(ReadText(name).Trim(), "1", StringComparison.Ordinal);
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

        private static void WriteText(string name, string value)
        {
            try
            {
                Directory.CreateDirectory(SharedDir);
                File.WriteAllText(Path.Combine(SharedDir, name), value);
            }
            catch
            {
                // ignore
            }
        }

        private static string ReadText(string name)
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
