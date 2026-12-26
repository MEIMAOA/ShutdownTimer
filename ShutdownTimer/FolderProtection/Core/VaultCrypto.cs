using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace FolderGuard.Core;

/// <summary>
/// 密码派生密钥加密（B）：PBKDF2-SHA256 从访问密码派生 256 位密钥，用 AES-256-GCM 加密文件内容。
///  - 新格式（v2）：8 字节魔数 "STVLT002" + 若干分块。每块 = 4 字节长度 + 12 字节 nonce + 16 字节 tag + 密文。
///    分块（1 MiB）流式处理，支持超过 2 GB 的大文件（以前 ReadAllBytes 会在 2GB 时失败）。
///  - 旧格式（v1，兼容解密）：8 字节魔数 "STVLT001" + 12 字节 nonce + 16 字节 tag + 整文件密文。
/// 密钥只在解锁期间存在于内存中，不写入磁盘；盐（随机）保存在配置里。
/// </summary>
public static class VaultCrypto
{
    private static readonly byte[] Magic = Encoding.ASCII.GetBytes("STVLT001");
    private static readonly byte[] Magic2 = Encoding.ASCII.GetBytes("STVLT002");
    public const int SaltSize = 16;
    public const int NonceSize = 12;
    public const int TagSize = 16;
    public const int KeySize = 32;
    public const int DefaultIterations = 120_000;
    private const int HeaderSize = 8 + NonceSize + TagSize;
    private const int ChunkSize = 1024 * 1024;   // 1 MiB

    public static byte[] NewSalt() => RandomNumberGenerator.GetBytes(SaltSize);

    public static byte[] DeriveKey(string password, byte[] salt, int iterations = DefaultIterations)
        => Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, KeySize);

    /// <summary>文件内容是否已是保管箱（密码派生密钥）加密格式（v1 或 v2）。</summary>
    public static bool IsVaultFile(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length < Magic.Length) return false;
            byte[] head = new byte[Magic.Length];
            int n = fs.Read(head, 0, head.Length);
            if (n != Magic.Length) return false;
            return head.AsSpan().SequenceEqual(Magic) || head.AsSpan().SequenceEqual(Magic2);
        }
        catch { return false; }
    }

    /// <summary>读取文件头判断是否为 v1 格式。</summary>
    private static bool IsV1(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length < Magic.Length) return false;
            byte[] head = new byte[Magic.Length];
            int n = fs.Read(head, 0, head.Length);
            return n == Magic.Length && head.AsSpan().SequenceEqual(Magic);
        }
        catch { return false; }
    }

    /// <summary>原地加密一个文件（已加密则跳过）。使用分块流式 AES-GCM，支持大于 2GB 的文件。</summary>
    public static void EncryptFile(string path, byte[] key)
    {
        if (IsVaultFile(path)) return;

        string temp = path + ".stvtmp";
        try
        {
            using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                output.Write(Magic2, 0, Magic2.Length);
                byte[] buffer = new byte[ChunkSize];
                byte[] lenBuf = new byte[4];
                while (true)
                {
                    int read = ReadFull(input, buffer, ChunkSize);
                    if (read <= 0) break;

                    byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
                    byte[] tag = new byte[TagSize];
                    byte[] cipher = new byte[read];
                    using (var aes = new AesGcm(key, TagSize))
                        aes.Encrypt(nonce, buffer.AsSpan(0, read), cipher, tag);

                    Array.Copy(BitConverter.GetBytes(read), 0, lenBuf, 0, 4);
                    output.Write(lenBuf, 0, 4);
                    output.Write(nonce, 0, NonceSize);
                    output.Write(tag, 0, TagSize);
                    output.Write(cipher, 0, read);
                    Array.Clear(buffer, 0, read);
                }
            }
            ReplaceFile(temp, path);
        }
        catch
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
            throw;
        }
    }

    /// <summary>原地解密一个文件（不是保管箱文件则跳过）。密钥不正确时抛出 CryptographicException。</summary>
    public static void DecryptFile(string path, byte[] key)
    {
        if (!IsVaultFile(path)) return;
        if (IsV1(path)) { DecryptV1(path, key); return; }
        DecryptV2(path, key);
    }

    /// <summary>旧格式 v1（整文件一次性 GCM）；用于兼容之前版本已加密的小文件。</summary>
    private static void DecryptV1(string path, byte[] key)
    {
        byte[] all = File.ReadAllBytes(path);
        if (all.Length < HeaderSize) throw new InvalidDataException("保管箱文件头不完整");
        byte[] nonce = all.AsSpan(Magic.Length, NonceSize).ToArray();
        byte[] tag = all.AsSpan(Magic.Length + NonceSize, TagSize).ToArray();
        byte[] cipher = all.AsSpan(HeaderSize).ToArray();
        byte[] plain = new byte[cipher.Length];
        using (var aes = new AesGcm(key, TagSize))
            aes.Decrypt(nonce, cipher, tag, plain);

        string temp = path + ".stvtmp";
        try
        {
            using (var fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                fs.Write(plain, 0, plain.Length);
            ReplaceFile(temp, path);
        }
        catch
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
            throw;
        }
        Array.Clear(plain, 0, plain.Length);
    }

    /// <summary>新格式 v2：分块流式解密（支持大于 2GB 的文件）。</summary>
    private static void DecryptV2(string path, byte[] key)
    {
        string temp = path + ".stvtmp";
        try
        {
            using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                input.Seek(Magic2.Length, SeekOrigin.Begin);
                byte[] lenBuf = new byte[4];
                byte[] nonce = new byte[NonceSize];
                byte[] tag = new byte[TagSize];

                while (true)
                {
                    int n = ReadFull(input, lenBuf, 4);
                    if (n == 0) break;
                    if (n != 4) throw new InvalidDataException("保管箱文件损坏（块长度不完整）");
                    int len = BitConverter.ToInt32(lenBuf, 0);
                    if (len < 0 || len > ChunkSize) throw new InvalidDataException("保管箱文件损坏（块长度无效）");

                    if (ReadFull(input, nonce, NonceSize) != NonceSize) throw new InvalidDataException("保管箱文件损坏（nonce 不完整）");
                    if (ReadFull(input, tag, TagSize) != TagSize) throw new InvalidDataException("保管箱文件损坏（tag 不完整）");
                    byte[] cipher = new byte[len];
                    if (ReadFull(input, cipher, len) != len) throw new InvalidDataException("保管箱文件损坏（密文不完整）");
                    byte[] plain = new byte[len];
                    using (var aes = new AesGcm(key, TagSize))
                        aes.Decrypt(nonce, cipher, tag, plain);
                    output.Write(plain, 0, len);
                    Array.Clear(plain, 0, len);
                }
            }
            ReplaceFile(temp, path);
        }
        catch
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
            throw;
        }
    }

    /// <summary>把流读到缓冲区（尽可能填满），返回读到的字节数（0 = EOF）。</summary>
    private static int ReadFull(Stream s, byte[] buffer, int count)
    {
        int total = 0;
        while (total < count)
        {
            int n;
            try { n = s.Read(buffer, total, count - total); }
            catch { break; }
            if (n <= 0) break;
            total += n;
        }
        return total;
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