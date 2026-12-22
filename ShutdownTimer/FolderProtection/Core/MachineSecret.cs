using System;
using System.IO;
using Microsoft.Win32;

namespace FolderGuard.Core;

/// <summary>
/// AES 密钥管理：随机生成 256 位密钥，用 DPAPI（当前用户）保护后保存到
/// 注册表（HKCU\Software\FolderGuard）和 %ProgramData%\FolderGuard\config.key。
/// 任一处存在即可恢复；两处都丢失时需要重新设置（配置无法解密）。
/// </summary>
internal static class MachineSecret
{
    private const string RegPath = @"Software\FolderGuard";
    private const string RegValue = "AesKey";

    public static byte[] GetOrCreateKey()
    {
        byte[]? key = LoadFromRegistry() ?? LoadFromFile();
        if (key is null)
        {
            key = AesCrypto.GenerateKey();
            Persist(key);
        }
        return key;
    }

    public static void Persist(byte[] key)
    {
        byte[]? protectedBlob = Dpapi.Protect(key);
        if (protectedBlob is null)
        {
            Log.Warn("DPAPI 保护 AES 密钥失败");
            return;
        }

        string base64 = Convert.ToBase64String(protectedBlob);
        SaveRegistry(base64);
        SaveFile(base64);
    }

    private static byte[]? LoadFromRegistry()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RegPath, writable: false);
            if (key?.GetValue(RegValue) is string base64 && !string.IsNullOrEmpty(base64))
            {
                return Dpapi.Unprotect(Convert.FromBase64String(base64));
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"读取注册表 AES 密钥失败：{ex.Message}");
        }
        return null;
    }

    private static byte[]? LoadFromFile()
    {
        try
        {
            string path = Path.Combine(AppPaths.ConfigDir, "config.key");
            if (!File.Exists(path)) return null;
            string base64 = File.ReadAllText(path).Trim();
            if (string.IsNullOrEmpty(base64)) return null;
            return Dpapi.Unprotect(Convert.FromBase64String(base64));
        }
        catch (Exception ex)
        {
            Log.Warn($"读取文件 AES 密钥失败：{ex.Message}");
        }
        return null;
    }

    private static void SaveRegistry(string base64)
    {
        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RegPath, writable: true);
            key.SetValue(RegValue, base64, RegistryValueKind.String);
        }
        catch (Exception ex)
        {
            Log.Warn($"写入注册表 AES 密钥失败：{ex.Message}");
        }
    }

    private static void SaveFile(string base64)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.ConfigDir);
            string path = Path.Combine(AppPaths.ConfigDir, "config.key");
            File.WriteAllText(path, base64);
            ConfigProtector.ProtectFile(path);
        }
        catch (Exception ex)
        {
            Log.Warn($"写入文件 AES 密钥失败：{ex.Message}");
        }
    }
}
