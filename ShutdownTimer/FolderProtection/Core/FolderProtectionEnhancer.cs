using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Principal;

namespace FolderGuard.Core;

/// <summary>
/// 增强保护（EFS + ACL）：
/// - EFS 加密文件夹及所有子文件，PE / 其他 Windows 用户无法读取内容；
/// - ACL 移除继承权限，只保留当前用户、SYSTEM、Administrators；
/// - 受保护文件夹仍保留 FolderGuard 的密码遮罩（旧保护逻辑不变）。
/// </summary>
internal static class FolderProtectionEnhancer
{
    private static string CurrentUser
    {
        get
        {
            try
            {
                string? name = WindowsIdentity.GetCurrent().Name;
                if (!string.IsNullOrWhiteSpace(name)) return name;
            }
            catch
            {
                // ignore
            }
            return $"{Environment.UserDomainName}\\{Environment.UserName}";
        }
    }

    public static bool Enable(string folder, out string error)
    {
        error = string.Empty;
        try
        {
            if (!Directory.Exists(folder))
            {
                error = "文件夹不存在";
                return false;
            }
            if (!IsNtfs(folder))
            {
                error = "增强保护仅支持 NTFS 分区";
                return false;
            }

            Log.Info($"开始启用增强保护（EFS+ACL）：{folder}");

            // /i：忽略无法处理的系统文件（例如 desktop.ini），继续加密其余文件。
            int cipher = RunTool("cipher.exe", $"/e /s:\"{folder}\" /i /q");
            bool encrypted = HasEncryptedAttribute(folder);
            if (!encrypted)
            {
                RunTool("cipher.exe", $"/e /a:\"{folder}\" /q");
                encrypted = HasEncryptedAttribute(folder);
            }

            if (!encrypted)
            {
                error = $"EFS 加密失败（cipher 退出码 {cipher}，文件夹未能加密）";
                Log.Warn(error);
                return false;
            }

            int unencrypted = CountUnencryptedFiles(folder);
            if (unencrypted > 0)
            {
                Log.Warn($"文件夹 {folder} 中有 {unencrypted} 个文件未能加密（可能为系统文件/无权限），已跳过");
            }

            string user = CurrentUser;
            int acl = RunTool("icacls.exe", $"\"{folder}\" /inheritance:r");
            if (acl == 0)
            {
                acl = RunTool("icacls.exe",
                    $"\"{folder}\" /grant:r " +
                    $"\"{user}:(OI)(CI)F\" " +
                    "\"NT AUTHORITY\\SYSTEM:(OI)(CI)F\" " +
                    "\"BUILTIN\\Administrators:(OI)(CI)F\"");
            }

            if (acl == 0)
            {
                // 让子文件/子目录继承新的受限 ACL；只处理子项，避免根目录重新继承宽泛权限。
                try
                {
                    if (Directory.EnumerateFileSystemEntries(folder).Any())
                    {
                        acl = RunTool("icacls.exe",
                            $"\"{folder}\\*\" /T /C /Q /inheritance:e");
                    }
                }
                catch
                {
                    acl = -1;
                }
            }

            if (acl != 0)
            {
                error = $"ACL 收紧失败（icacls 退出码 {acl}）";
                Log.Warn(error);
                return false;
            }

            Log.Info($"已启用增强保护（EFS+ACL）：{folder}");
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            Log.Error("启用增强保护失败", ex);
            return false;
        }
    }

    public static bool Disable(string folder, out string error)
    {
        error = string.Empty;
        try
        {
            if (!Directory.Exists(folder))
            {
                error = "文件夹不存在";
                return false;
            }

            Log.Info($"开始解除增强保护（解密 + 恢复 ACL）：{folder}");

            int cipher = RunTool("cipher.exe", $"/d /s:\"{folder}\" /i /q");
            if (HasEncryptedAttribute(folder))
            {
                RunTool("cipher.exe", $"/d /a:\"{folder}\" /q");
            }

            int acl = RunTool("icacls.exe", $"\"{folder}\" /reset /T /C /Q");
            if (acl != 0)
            {
                Log.Warn($"恢复 ACL 时有部分文件失败（icacls 退出码 {acl}），已继续");
            }

            if (HasEncryptedAttribute(folder))
            {
                error = $"解除增强保护失败（cipher 退出码 {cipher}，文件夹仍处于加密状态）";
                Log.Warn(error);
                return false;
            }

            int encryptedFiles = CountEncryptedFiles(folder);
            if (encryptedFiles > 0)
            {
                Log.Warn($"文件夹 {folder} 中有 {encryptedFiles} 个文件未能解密（可能为系统文件/无权限），已跳过");
            }

            Log.Info($"已解除增强保护：{folder}");
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            Log.Error("解除增强保护失败", ex);
            return false;
        }
    }

    public static bool IsNtfs(string folder)
    {
        try
        {
            string? root = Path.GetPathRoot(Path.GetFullPath(folder));
            if (string.IsNullOrEmpty(root)) return false;
            return string.Equals(new DriveInfo(root).DriveFormat, "NTFS", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// A：硬锁定 —— 从 ACL 中移除当前用户（递归继承生效）。
    /// 未解锁时任何程序（含资源管理器、命令行、其他程序的文件对话框）都无法读取或复制受保护文件夹。
    /// </summary>
    public static bool LockAccess(string folder, out string error)
    {
        error = string.Empty;
        try
        {
            string user = CurrentUser;
            int rc = RunTool("icacls.exe", $"\"{folder}\" /remove:g \"{user}\" /Q");
            if (rc != 0)
            {
                error = $"ACL 锁定失败（icacls 退出码 {rc}）";
                Log.Warn(error);
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            Log.Error("ACL 锁定失败", ex);
            return false;
        }
    }

    /// <summary>解除硬锁定：恢复当前用户对文件夹的完整访问（密码验证通过后调用）。</summary>
    public static bool UnlockAccess(string folder, out string error)
    {
        error = string.Empty;
        try
        {
            string user = CurrentUser;
            int rc = RunTool("icacls.exe", $"\"{folder}\" /grant:r \"{user}:(OI)(CI)F\" /Q");
            if (rc != 0)
            {
                error = $"ACL 解锁失败（icacls 退出码 {rc}）";
                Log.Warn(error);
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            Log.Error("ACL 解锁失败", ex);
            return false;
        }
    }

    /// <summary>
    /// 以管理员身份（UAC 提权）重置文件夹 ACL：解决所有者不是当前用户导致 icacls 拒绝访问（退出码 5）的情况。
    /// </summary>
    public static bool TryRepairAsAdmin(string folder, out int exitCode, out string error)
    {
        exitCode = -1;
        error = string.Empty;
        try
        {
            var psi = new ProcessStartInfo("icacls.exe", $"\"{folder}\" /reset /T /C /Q")
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            };
            var p = Process.Start(psi);
            if (p is null) { error = "无法启动 icacls"; return false; }
            if (!p.WaitForExit(180000)) { error = "等待 icacls 超时"; return false; }
            exitCode = p.ExitCode;
            if (exitCode != 0) { error = $"icacls 退出码 {exitCode}"; return false; }
            Log.Info($"已以管理员身份重置 ACL：{folder}");
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            Log.Warn($"管理员重置 ACL 失败（{folder}）：{ex.Message}");
            return false;
        }
    }

    private static bool HasEncryptedAttribute(string path)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.Encrypted) != 0;
        }
        catch
        {
            return false;
        }
    }

    private static int CountUnencryptedFiles(string folder)
    {
        int count = 0;
        try
        {
            foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                try
                {
                    if (!HasEncryptedAttribute(file)) count++;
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
        return count;
    }

    private static int CountEncryptedFiles(string folder)
    {
        int count = 0;
        try
        {
            foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                try
                {
                    if (HasEncryptedAttribute(file)) count++;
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
        return count;
    }

    private static int RunTool(string fileName, string arguments)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using Process? process = Process.Start(psi);
            if (process is null) return -1;
            if (!process.WaitForExit(600_000))
            {
                try { process.Kill(entireProcessTree: true); } catch { /* ignore */ }
                return -1;
            }
            return process.ExitCode;
        }
        catch (Exception ex)
        {
            Log.Warn($"执行 {fileName} 失败：{ex.Message}");
            return -1;
        }
    }
}
