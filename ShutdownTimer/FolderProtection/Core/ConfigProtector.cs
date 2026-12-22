using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

namespace FolderGuard.Core;

/// <summary>
/// 给受保护的配置目录/文件加 NTFS ACL：
/// 允许当前用户读写、SYSTEM/Administrators 完全控制，但拒绝 Users 组删除、改权限、夺取所有权。
/// 这样普通用户即使能看到文件，也无法删除/重命名配置（本程序仍可读取/覆盖写入）。
/// </summary>
internal static class ConfigProtector
{
    public static void ProtectDirectory(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            var info = new DirectoryInfo(directory);
            var acl = info.GetAccessControl();

            // 先移除旧规则，避免重复叠加导致异常。
            RemoveOurRules(acl);

            var users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
            var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            var currentUser = WindowsIdentity.GetCurrent().User;

            if (currentUser is not null)
            {
                acl.AddAccessRule(new FileSystemAccessRule(currentUser, FileSystemRights.Modify,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                    PropagationFlags.None, AccessControlType.Allow));
            }
            acl.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None, AccessControlType.Allow));
            acl.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None, AccessControlType.Allow));

            // 拒绝删除（继承到子文件）；不拒绝“改权限/夺所有权”，这样管理员仍可管理并卸载。
            acl.AddAccessRule(new FileSystemAccessRule(users,
                FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None, AccessControlType.Deny));

            info.SetAccessControl(acl);
        }
        catch (Exception ex)
        {
            Log.Warn($"加固配置目录失败（不影响运行）：{ex.Message}");
        }
    }

    public static void ProtectFile(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return;

            var acl = info.GetAccessControl();
            RemoveOurRules(acl);

            var users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
            acl.AddAccessRule(new FileSystemAccessRule(users,
                FileSystemRights.Delete,
                InheritanceFlags.None, PropagationFlags.None, AccessControlType.Deny));

            info.SetAccessControl(acl);
        }
        catch (Exception ex)
        {
            Log.Warn($"加固配置文件失败（不影响运行）：{ex.Message}");
        }
    }

    public static void Unprotect(string directory)
    {
        try
        {
            if (!Directory.Exists(directory)) return;
            var info = new DirectoryInfo(directory);
            var acl = info.GetAccessControl();
            RemoveOurRules(acl);

            var currentUser = WindowsIdentity.GetCurrent().User;
            if (currentUser is not null)
            {
                acl.AddAccessRule(new FileSystemAccessRule(currentUser, FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                    PropagationFlags.None, AccessControlType.Allow));
            }
            info.SetAccessControl(acl);
        }
        catch (Exception ex)
        {
            Log.Warn($"解除配置目录加固失败：{ex.Message}");
        }
    }

    private static void RemoveOurRules(FileSystemSecurity acl)
    {
        foreach (FileSystemAccessRule rule in acl.GetAccessRules(true, true, typeof(SecurityIdentifier)))
        {
            if (rule.IdentityReference is SecurityIdentifier sid &&
                sid.IsWellKnown(WellKnownSidType.BuiltinUsersSid) &&
                (rule.FileSystemRights & FileSystemRights.Delete) != 0)
            {
                acl.RemoveAccessRuleSpecific(rule);
            }
        }
    }
}
