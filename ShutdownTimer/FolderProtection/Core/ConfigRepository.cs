using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace FolderGuard.Core;

/// <summary>
/// 受保护配置仓库：AES-256-GCM 加密后，主文件 + 备份 + 10 个随机（按机器确定）位置冗余存储。
/// 任一位置可解密即可恢复全部副本。
/// </summary>
internal static class ConfigRepository
{
    public const int ReplicaCount = 10;

    public static string PrimaryPath => AppPaths.DefaultConfigPath;
    public static string BackupPath => AppPaths.DefaultBackupPath;

    public static List<string> GetReplicaPaths()
    {
        string[] roots =
        {
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Path.GetTempPath(),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };

        string seed = GetMachineSeed();
        var paths = new List<string>(ReplicaCount);
        for (int i = 0; i < ReplicaCount; i++)
        {
            string hash = Hex(ComputeSha256($"{seed}|FolderGuard|{i}"));
            string root = roots[i % roots.Length];
            string dir = Path.Combine(root, hash[..12]);
            string file = Path.Combine(dir, "cfg." + hash[12..28] + ".dat");
            paths.Add(file);
        }
        return paths;
    }

    public static int WriteAll(string json)
    {
        byte[] encrypted = EncryptJson(json);
        int ok = 0;
        if (WriteFile(PrimaryPath, encrypted)) ok++;
        if (WriteFile(BackupPath, encrypted)) ok++;
        foreach (string path in GetReplicaPaths())
        {
            if (WriteFile(path, encrypted)) ok++;
        }

        if (ok == 0)
        {
            throw new IOException("无法写入配置（所有位置都被拒绝）");
        }
        return ok;
    }

    /// <summary>读取最优可解密配置；返回 json 与来源路径（用于后续自愈）。</summary>
    public static string? ReadBest(out string? sourcePath)
    {
        sourcePath = null;

        foreach (string path in PrimaryAndReplicas())
        {
            if (!File.Exists(path)) continue;
            string? json = ReadAndDecrypt(path);
            if (json is not null)
            {
                sourcePath = path;
                return json;
            }
        }
        return null;
    }

    public static void Heal(string json)
    {
        try
        {
            WriteAll(json);
        }
        catch (Exception ex)
        {
            Log.Warn($"自愈配置副本失败：{ex.Message}");
        }
    }

    /// <summary>主文件优先，其次备份，最后按最新写入时间排列的随机副本。</summary>
    private static IEnumerable<string> PrimaryAndReplicas()
    {
        yield return PrimaryPath;
        yield return BackupPath;

        var replicas = GetReplicaPaths()
            .Select(path => new { Path = path, Time = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue })
            .Where(x => x.Time != DateTime.MinValue)
            .OrderByDescending(x => x.Time)
            .Select(x => x.Path);
        foreach (string path in replicas) yield return path;
    }

    private static byte[] EncryptJson(string json)
    {
        byte[] key = MachineSecret.GetOrCreateKey();
        return AesCrypto.Encrypt(Encoding.UTF8.GetBytes(json), key);
    }

    private static string? ReadAndDecrypt(string path)
    {
        try
        {
            byte[] data = File.ReadAllBytes(path);
            byte[] key = MachineSecret.GetOrCreateKey();
            byte[]? plain = AesCrypto.Decrypt(data, key);
            return plain is null ? null : Encoding.UTF8.GetString(plain);
        }
        catch (Exception ex)
        {
            Log.Warn($"读取配置副本失败（跳过）：{path}，{ex.Message}");
            return null;
        }
    }

    private static bool WriteFile(string path, byte[] data)
    {
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            // 配置文件带有“拒绝删除”ACL，File.WriteAllBytes（CREATE_ALWAYS）
            // 会因请求 DELETE 权限而失败；改用 OpenOrCreate + 截断写入。
            using (var stream = new FileStream(
                       path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read))
            {
                stream.SetLength(0);
                stream.Write(data, 0, data.Length);
                stream.Flush(flushToDisk: true);
            }

            try { File.SetAttributes(path, FileAttributes.Hidden); } catch { /* ignore */ }
            return true;
        }
        catch (Exception ex)
        {
            Log.Warn($"写入配置副本失败（跳过）：{path}，{ex.Message}");
            return false;
        }
    }

    private static string GetMachineSeed()
    {
        try
        {
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(
                @"SOFTWARE\Microsoft\Cryptography", writable: false);
            if (key?.GetValue("MachineGuid") is string guid && !string.IsNullOrEmpty(guid))
            {
                return guid;
            }
        }
        catch
        {
            // ignore
        }
        return Environment.MachineName + "|" + Environment.OSVersion.VersionString;
    }

    private static byte[] ComputeSha256(string input) =>
        SHA256.HashData(Encoding.UTF8.GetBytes(input));

    private static string Hex(byte[] bytes) => Convert.ToHexString(bytes);
}
