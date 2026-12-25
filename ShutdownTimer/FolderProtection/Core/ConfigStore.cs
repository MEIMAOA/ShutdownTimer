using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using FolderGuard.Security;

namespace FolderGuard.Core;

public sealed class GuardConfig
{
    public int Version { get; set; } = 1;
    public PasswordRecord? Password { get; set; }
    public List<string> ProtectedFolders { get; set; } = new();
    public bool AutoStart { get; set; }

    /// <summary>启用“增强保护（EFS + ACL）”的文件夹（ProtectedFolders 的子集）。</summary>
    public List<string> EnhancedFolders { get; set; } = new();

    /// <summary>启动后最小化到托盘（开机启动时不弹出设置窗口）。</summary>
    public bool StartMinimized { get; set; } = true;

    /// <summary>已激活密钥的 SHA-256（仅存哈希，不保存明文密钥）。</summary>
    public string? LicenseHash { get; set; }

    /// <summary>后量子（ML-KEM-768 + AES-256-GCM）保护的密码验证数据。</summary>
    public PqcPasswordRecord? PasswordPqc { get; set; }

    /// <summary>每个受保护文件夹可选的单独密码（键为规范化路径）。</summary>
    public Dictionary<string, FolderPasswordRecord> FolderPasswords { get; set; } = new();

    /// <summary>密码派生密钥（保管箱 AES-256-GCM）使用的随机盐（Base64）。</summary>
    public string? VaultSalt { get; set; }
}

/// <summary>单个文件夹的独立密码验证数据；为空时回退到全局访问密码。</summary>
public sealed class FolderPasswordRecord
{
    public PasswordRecord? Legacy { get; set; }
    public PqcPasswordRecord? Pqc { get; set; }
}

/// <summary>
/// 配置持久化（JSON）。默认位置：%LOCALAPPDATA%\FolderGuard\config.json。
/// 密码只保存 PBKDF2 哈希；受保护文件夹列表以规范化绝对路径保存。
/// </summary>
public sealed class ConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly bool _usesProtectedStorage;

    public ConfigStore(string? customPath = null)
    {
        FilePath = string.IsNullOrWhiteSpace(customPath)
            ? AppPaths.DefaultConfigPath
            : Path.GetFullPath(customPath);
        _usesProtectedStorage = string.IsNullOrWhiteSpace(customPath);

        if (_usesProtectedStorage)
        {
            TryMigrateLegacyConfig();
        }
        else
        {
            string? dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Log.UseDirectory(dir);
        }
    }

    /// <summary>旧版配置（%LOCALAPPDATA% / %APPDATA%）若存在，复制到新的受保护位置。</summary>
    private void TryMigrateLegacyConfig()
    {
        try
        {
            if (File.Exists(FilePath)) return;

            string? legacy =
                File.Exists(Path.Combine(AppPaths.LegacyLocalDataDir, "config.json"))
                    ? Path.Combine(AppPaths.LegacyLocalDataDir, "config.json")
                    : File.Exists(Path.Combine(AppPaths.LegacyRoamingDataDir, "config.json"))
                        ? Path.Combine(AppPaths.LegacyRoamingDataDir, "config.json")
                        : null;
            if (legacy is null) return;

            string? dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.Copy(legacy, FilePath, overwrite: false);
            Log.Info($"已从旧位置迁移配置：{legacy}");
        }
        catch (Exception ex)
        {
            Log.Error("迁移旧配置失败", ex);
        }
    }

    public string FilePath { get; }
    public bool UsesProtectedStorage => _usesProtectedStorage;
    public GuardConfig Config { get; private set; } = new();
    public bool FileExists => File.Exists(FilePath);

    public bool IsConfigured =>
        (Config.PasswordPqc is not null ||
         Config.Password is { Salt.Length: > 0, Hash.Length: > 0 }) &&
        Config.ProtectedFolders.Count > 0;

    public int FolderCount => Config.ProtectedFolders.Count;

    public void Load()
    {
        if (_usesProtectedStorage)
        {
            LoadProtected();
        }
        else
        {
            LoadPlain();
        }

        var normalized = new List<string>();
        foreach (string raw in Config.ProtectedFolders)
        {
            if (!PathRules.TryNormalize(raw, out string path)) continue;
            if (normalized.Any(x => string.Equals(x, path, StringComparison.OrdinalIgnoreCase))) continue;
            normalized.Add(path);
        }
        Config.ProtectedFolders = normalized;

        // 增强保护文件夹必须仍是受保护文件夹，并统一规范化。
        Config.EnhancedFolders ??= new List<string>();
        var enhanced = new List<string>();
        foreach (string raw in Config.EnhancedFolders)
        {
            if (!PathRules.TryNormalize(raw, out string path)) continue;
            if (!Config.ProtectedFolders.Any(x => string.Equals(x, path, StringComparison.OrdinalIgnoreCase)))
                continue;
            if (enhanced.Any(x => string.Equals(x, path, StringComparison.OrdinalIgnoreCase))) continue;
            enhanced.Add(path);
        }
        Config.EnhancedFolders = enhanced;

        // 单独密码：键必须仍是受保护文件夹；统一规范化并忽略大小写。
        Config.FolderPasswords ??= new Dictionary<string, FolderPasswordRecord>();
        var folderPasswords = new Dictionary<string, FolderPasswordRecord>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in Config.FolderPasswords)
        {
            if (!PathRules.TryNormalize(pair.Key, out string keyPath)) continue;
            if (!Config.ProtectedFolders.Any(x => string.Equals(x, keyPath, StringComparison.OrdinalIgnoreCase)))
                continue;
            folderPasswords[keyPath] = pair.Value;
        }
        Config.FolderPasswords = folderPasswords;
    }

    private void LoadProtected()
    {
        string? json = ConfigRepository.ReadBest(out string? source);
        if (json is null)
        {
            Config = new GuardConfig();
            return;
        }

        Config = JsonSerializer.Deserialize<GuardConfig>(json, JsonOptions) ?? new GuardConfig();

        // 若主文件缺失/损坏、由副本恢复，则立即自愈补齐所有位置。
        if (!string.Equals(source, AppPaths.DefaultConfigPath, StringComparison.OrdinalIgnoreCase))
        {
            ConfigRepository.Heal(json);
        }
    }

    private void LoadPlain()
    {
        if (!FileExists)
        {
            Config = new GuardConfig();
            return;
        }

        try
        {
            string json = File.ReadAllText(FilePath);
            Config = JsonSerializer.Deserialize<GuardConfig>(json, JsonOptions) ?? new GuardConfig();
        }
        catch (Exception ex)
        {
            Log.Error("读取配置失败，使用空配置", ex);
            Config = new GuardConfig();
        }
    }

    public void Save()
    {
        string? dir = Path.GetDirectoryName(FilePath);
        string json = JsonSerializer.Serialize(Config, JsonOptions);

        try
        {
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            if (_usesProtectedStorage)
            {
                // AES 加密 + 主文件/备份/10 个随机位置冗余，ACL 拒绝普通用户删除。
                ConfigProtector.ProtectDirectory(dir!);
                ConfigRepository.WriteAll(json);
                ConfigProtector.ProtectFile(AppPaths.DefaultConfigPath);
                ConfigProtector.ProtectFile(AppPaths.DefaultBackupPath);
            }
            else
            {
                string temp = FilePath + ".tmp";
                TryDeleteStaleTemp(temp);
                try
                {
                    File.WriteAllText(temp, json);
                    File.Move(temp, FilePath, overwrite: true);
                }
                catch (UnauthorizedAccessException)
                {
                    File.WriteAllText(FilePath, json);
                }
                catch (IOException)
                {
                    File.WriteAllText(FilePath, json);
                }
            }

            Log.Info($"配置已保存：{FilePath}（{Config.ProtectedFolders.Count} 个文件夹）");
        }
        catch (Exception ex)
        {
            Log.Error($"保存配置失败：{FilePath}", ex);
            throw new ConfigSaveException(
                string.Format(ShutdownTimer.Services.Loc.T("无法写入配置文件。\r\n请通过已安装程序或快捷方式启动 {0}（当前进程可能以低权限运行）。"), ShutdownTimer.Services.BuildInfo.AppName),
                ex);
        }
    }

    private static void TryDeleteStaleTemp(string temp)
    {
        try
        {
            if (!File.Exists(temp)) return;
            File.SetAttributes(temp, FileAttributes.Normal);
            File.Delete(temp);
        }
        catch
        {
            // 删不掉就交给后续写入报错处理。
        }
    }

    public bool VerifyPassword(string? password)
    {
        if (Config.PasswordPqc is not null)
        {
            return PqcPasswordStore.Verify(password, Config.PasswordPqc);
        }
        return PasswordHasher.Verify(password, Config.Password);
    }

    public void SetPassword(string password)
    {
        // 后量子存储：ML-KEM-768 封装 + AES-256-GCM 加密 PBKDF2 验证数据。
        Config.PasswordPqc = PqcPasswordStore.Create(password);
        Config.Password = null;
    }

    public bool HasFolderPassword(string path)
    {
        if (!PathRules.TryNormalize(path, out string p)) return false;
        return Config.FolderPasswords.ContainsKey(p);
    }

    /// <summary>使用文件夹单独密码验证；没有单独密码时回退到全局密码。Lite 版忽略单独密码。</summary>
    public bool VerifyFolderPassword(string path, string? password)
    {
        if (AppMode.IsLite) return VerifyPassword(password);

        if (PathRules.TryNormalize(path, out string p) &&
            Config.FolderPasswords.TryGetValue(p, out FolderPasswordRecord? record) &&
            record is not null)
        {
            if (record.Pqc is not null) return PqcPasswordStore.Verify(password, record.Pqc);
            if (record.Legacy is not null) return PasswordHasher.Verify(password, record.Legacy);
        }
        return VerifyPassword(password);
    }

    public void SetFolderPassword(string path, string password)
    {
        if (!PathRules.TryNormalize(path, out string p)) return;
        Config.FolderPasswords[p] = new FolderPasswordRecord
        {
            Pqc = PqcPasswordStore.Create(password)
        };
    }

    public void ClearFolderPassword(string path)
    {
        if (!PathRules.TryNormalize(path, out string p)) return;
        Config.FolderPasswords.Remove(p);
    }

    public bool AddFolder(string rawPath, out string normalized)
    {
        normalized = string.Empty;
        if (!PathRules.TryNormalize(rawPath, out string path)) return false;
        normalized = path;
        if (Config.ProtectedFolders.Any(x => string.Equals(x, path, StringComparison.OrdinalIgnoreCase)))
            return false;
        Config.ProtectedFolders.Add(path);
        return true;
    }

    public bool RemoveFolder(string path)
    {
        if (!PathRules.TryNormalize(path, out string p)) return false;
        int index = Config.ProtectedFolders.FindIndex(
            x => string.Equals(x, p, StringComparison.OrdinalIgnoreCase));
        if (index < 0) return false;
        Config.ProtectedFolders.RemoveAt(index);
        Config.EnhancedFolders.RemoveAll(
            x => string.Equals(x, p, StringComparison.OrdinalIgnoreCase));
        Config.FolderPasswords.Remove(p);
        return true;
    }

    public bool IsEnhanced(string path) =>
        Config.EnhancedFolders.Any(x => string.Equals(x, path, StringComparison.OrdinalIgnoreCase));

    public void SetEnhanced(string path, bool enabled)
    {
        if (!PathRules.TryNormalize(path, out string p)) return;
        if (enabled)
        {
            if (!IsEnhanced(p)) Config.EnhancedFolders.Add(p);
        }
        else
        {
            Config.EnhancedFolders.RemoveAll(
                x => string.Equals(x, p, StringComparison.OrdinalIgnoreCase));
        }
    }

    public string? FindProtectedRoot(string path) =>
        PathRules.FindDeepestRoot(path, Config.ProtectedFolders);

    /// <summary>
    /// 查找命中路径的受保护根目录；includeParents=true 时（检测到录屏软件）
    /// 同时把每个受保护文件夹的上一级目录也视为受保护。
    /// </summary>
    public string? FindProtectedRootForPath(string path, bool includeParents)
    {
        string? root = FindProtectedRoot(path);
        if (root is not null || !includeParents) return root;

        foreach (string folder in Config.ProtectedFolders)
        {
            string? parent = PathRules.GetParent(folder);
            if (parent is null || PathRules.IsDriveRoot(parent)) continue;
            if (PathRules.IsUnder(path, parent)) return parent;
        }
        return null;
    }

    public bool IsProtected(string path) => FindProtectedRoot(path) is not null;

    public IEnumerable<string> ExistingFolders() =>
        Config.ProtectedFolders.Where(Directory.Exists);
}

/// <summary>配置写入失败（权限/路径问题），消息可直接展示给用户。</summary>
public sealed class ConfigSaveException : Exception
{
    public ConfigSaveException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
