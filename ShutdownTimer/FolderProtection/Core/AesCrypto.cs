using System;
using System.IO;
using System.Security.Cryptography;

namespace FolderGuard.Core;

/// <summary>AES-256-GCM 加密：随机 nonce + 密文 + 认证标签，拼接为一个二进制块。</summary>
internal static class AesCrypto
{
    public const int KeySizeBytes = 32;
    public const int NonceSizeBytes = 12;
    public const int TagSizeBytes = 16;

    public static byte[] GenerateKey() => RandomNumberGenerator.GetBytes(KeySizeBytes);

    public static byte[] Encrypt(byte[] plaintext, byte[] key)
    {
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceSizeBytes);
        byte[] ciphertext = new byte[plaintext.Length];
        byte[] tag = new byte[TagSizeBytes];

        using var aes = new AesGcm(key, TagSizeBytes);
        aes.Encrypt(nonce, plaintext, ciphertext, tag);

        using var ms = new MemoryStream();
        ms.Write(nonce, 0, nonce.Length);
        ms.Write(tag, 0, tag.Length);
        ms.Write(ciphertext, 0, ciphertext.Length);
        return ms.ToArray();
    }

    public static byte[]? Decrypt(byte[] data, byte[] key)
    {
        if (data is null || data.Length < NonceSizeBytes + TagSizeBytes) return null;
        try
        {
            byte[] nonce = data[..NonceSizeBytes];
            byte[] tag = data[NonceSizeBytes..(NonceSizeBytes + TagSizeBytes)];
            byte[] ciphertext = data[(NonceSizeBytes + TagSizeBytes)..];
            byte[] plaintext = new byte[ciphertext.Length];

            using var aes = new AesGcm(key, TagSizeBytes);
            aes.Decrypt(nonce, ciphertext, tag, plaintext);
            return plaintext;
        }
        catch
        {
            return null;
        }
    }
}
