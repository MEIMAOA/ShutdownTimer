using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace FolderGuard.Core;

/// <summary>
/// 密码派生密钥加密（B）：PBKDF2-SHA256 从访问密码派生 256 位密钥，用 AES-256-GCM 加密文件内容。
/// 加密文件格式：8 字节魔数 "STVLT001" + 12 字节 nonce + 16 字节 tag + 密文。
/// 密钥只在解锁期间存在于内存中，不写入磁盘；盐（随机）保存在配置里。
/// </summary>
public static class VaultCrypto
{
    private static readonly byte[] Magic = Encoding.ASCII.GetBytes("STVLT001");
    public const int SaltSize = 16;
    public const int NonceSize = 12;
    public const int TagSize = 16;
    public const int KeySize = 32;
    public const int DefaultIterations = 120_000;
    private const int HeaderSize = 8 + NonceSize + TagSize;

    public static byte[] NewSalt() => RandomNumberGenerator.GetBytes(SaltSize);

    public static byte[] DeriveKey(string password, byte[] salt, int iterations = DefaultIterations)
        => Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, KeySize);

    /// <summary>文件内容是否已是保管箱（密码派生密钥）加密格式。</summary>
    public static bool IsVaultFile(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length < HeaderSize) return false;
            byte[] head = new byte[Magic.Length];
            int n = fs.Read(head, 0, head.Length);
            return n == Magic.Length && head.AsSpan().SequenceEqual(Magic);
        }
        catch { return false; }
    }

    /// <summary>原地加密一个文件（已加密则跳过）。</summary>
    public static void EncryptFile(string path, byte[] key)
    {
        if (IsVaultFile(path)) return;

        byte[] plain = File.ReadAllBytes(path);
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
        byte[] cipher = new byte[plain.Length];
        byte[] tag = new byte[TagSize];
        using (var aes = new AesGcm(key, TagSize))
            aes.Encrypt(nonce, plain, cipher, tag);

        string temp = path + ".stvtmp";
        using (var fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            fs.Write(Magic, 0, Magic.Length);
            fs.Write(nonce, 0, NonceSize);
            fs.Write(tag, 0, TagSize);
            fs.Write(cipher, 0, cipher.Length);
        }
        ReplaceFile(temp, path);
        Array.Clear(plain, 0, plain.Length);
    }

    /// <summary>原地解密一个文件（不是保管箱文件则跳过）。密钥不正确时抛出 CryptographicException。</summary>
    public static void DecryptFile(string path, byte[] key)
    {
        if (!IsVaultFile(path)) return;

        byte[] all = File.ReadAllBytes(path);
        if (all.Length < HeaderSize) throw new InvalidDataException("保管箱文件头不完整");
        byte[] nonce = all.AsSpan(Magic.Length, NonceSize).ToArray();
        byte[] tag = all.AsSpan(Magic.Length + NonceSize, TagSize).ToArray();
        byte[] cipher = all.AsSpan(HeaderSize).ToArray();
        byte[] plain = new byte[cipher.Length];
        using (var aes = new AesGcm(key, TagSize))
            aes.Decrypt(nonce, cipher, tag, plain);

        string temp = path + ".stvtmp";
        using (var fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            fs.Write(plain, 0, plain.Length);
        ReplaceFile(temp, path);
        Array.Clear(plain, 0, plain.Length);
    }

    private static void ReplaceFile(string temp, string path)
    {
        try
        {
            if (File.Exists(path))
            {
                string backup = path + ".stvbak";
                File.Replace(temp, path, backup, ignoreMetadataErrors: true);
                try { File.Delete(backup); } catch { }
            }
            else
            {
                File.Move(temp, path);
            }
        }
        catch
        {
            File.Copy(temp, path, overwrite: true);
            try { File.Delete(temp); } catch { }
        }
    }

    public sealed class FolderResult
    {
        public int Processed;
        public int Failed;
        public string? LastError;
    }

    public static FolderResult EncryptFolder(string folder, byte[] key)
    {
        var result = new FolderResult();
        if (!Directory.Exists(folder)) { result.Failed = 1; result.LastError = "文件夹不存在"; return result; }
        foreach (string file in SafeEnumerate(folder))
        {
            try
            {
                if (IsVaultFile(file)) continue;
                EncryptFile(file, key);
                result.Processed++;
            }
            catch (Exception ex)
            {
                result.Failed++;
                result.LastError = file + "：" + ex.Message;
            }
        }
        return result;
    }

    public static FolderResult DecryptFolder(string folder, byte[] key)
    {
        var result = new FolderResult();
        if (!Directory.Exists(folder)) { result.Failed = 1; result.LastError = "文件夹不存在"; return result; }
        foreach (string file in SafeEnumerate(folder))
        {
            try
            {
                if (!IsVaultFile(file)) continue;
                DecryptFile(file, key);
                result.Processed++;
            }
            catch (Exception ex)
            {
                result.Failed++;
                result.LastError = file + "：" + ex.Message;
            }
        }
        return result;
    }

    private static IEnumerable<string> SafeEnumerate(string dir)
    {
        IEnumerable<string> files = Array.Empty<string>();
        try { files = Directory.EnumerateFiles(dir); } catch { }
        foreach (string f in files) yield return f;

        IEnumerable<string> dirs = Array.Empty<string>();
        try { dirs = Directory.EnumerateDirectories(dir); } catch { }
        foreach (string d in dirs)
            foreach (string f in SafeEnumerate(d)) yield return f;
    }
}
