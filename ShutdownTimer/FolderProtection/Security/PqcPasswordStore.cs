using System;
using System.Security.Cryptography;
using System.Text.Json;
using FolderGuard.Core;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Kems;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

namespace FolderGuard.Security;

/// <summary>
/// 后量子密码存储（PQC）：
/// 使用 ML-KEM-768 封装出共享密钥，再用 AES-256-GCM 加密 PBKDF2 密码验证数据。
/// 私钥由 DPAPI 保护；配置中不出现明文密码或可直接使用的验证数据。
/// </summary>
public sealed class PqcPasswordRecord
{
    public string Algorithm { get; set; } = "ML-KEM-768 + AES-256-GCM";
    public string KemCiphertext { get; set; } = string.Empty;
    public string Nonce { get; set; } = string.Empty;
    public string Ciphertext { get; set; } = string.Empty;
    public string Tag { get; set; } = string.Empty;
    public string ProtectedPrivateKey { get; set; } = string.Empty;
}

internal static class PqcPasswordStore
{
    private static readonly MLKemParameters Parameters = MLKemParameters.ml_kem_768;
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static PqcPasswordRecord Create(string password)
    {
        PasswordRecord verifier = PasswordHasher.Create(password);
        byte[] plaintext = JsonSerializer.SerializeToUtf8Bytes(verifier, Json);

        MLKemKeyPairGenerator generator = new();
        generator.Init(new MLKemKeyGenerationParameters(new SecureRandom(), Parameters));
        var keyPair = generator.GenerateKeyPair();
        var publicKey = (MLKemPublicKeyParameters)keyPair.Public;
        var privateKey = (MLKemPrivateKeyParameters)keyPair.Private;

        var encapsulator = new MLKemEncapsulator(Parameters);
        encapsulator.Init(publicKey);
        byte[] kemCiphertext = new byte[encapsulator.EncapsulationLength];
        byte[] secret = new byte[encapsulator.SecretLength];
        encapsulator.Encapsulate(kemCiphertext, secret);

        byte[] key = SHA256.HashData(secret);
        byte[] nonce = RandomNumberGenerator.GetBytes(12);
        byte[] ciphertext = new byte[plaintext.Length];
        byte[] tag = new byte[16];
        using (var aes = new AesGcm(key, 16))
        {
            aes.Encrypt(nonce, plaintext, ciphertext, tag);
        }

        byte[] protectedPrivateKey = Dpapi.Protect(privateKey.GetEncoded()) ?? Array.Empty<byte>();

        return new PqcPasswordRecord
        {
            KemCiphertext = Convert.ToBase64String(kemCiphertext),
            Nonce = Convert.ToBase64String(nonce),
            Ciphertext = Convert.ToBase64String(ciphertext),
            Tag = Convert.ToBase64String(tag),
            ProtectedPrivateKey = Convert.ToBase64String(protectedPrivateKey)
        };
    }

    public static bool Verify(string? password, PqcPasswordRecord? record)
    {
        if (record is null || string.IsNullOrEmpty(password)) return false;
        try
        {
            byte[]? privateKeyBytes = Dpapi.Unprotect(Convert.FromBase64String(record.ProtectedPrivateKey));
            if (privateKeyBytes is null || privateKeyBytes.Length == 0) return false;

            var privateKey = MLKemPrivateKeyParameters.FromEncoding(Parameters, privateKeyBytes);
            var decapsulator = new MLKemDecapsulator(Parameters);
            decapsulator.Init(privateKey);

            byte[] secret = new byte[decapsulator.SecretLength];
            decapsulator.Decapsulate(Convert.FromBase64String(record.KemCiphertext), secret);

            byte[] key = SHA256.HashData(secret);
            byte[] nonce = Convert.FromBase64String(record.Nonce);
            byte[] ciphertext = Convert.FromBase64String(record.Ciphertext);
            byte[] tag = Convert.FromBase64String(record.Tag);
            byte[] plaintext = new byte[ciphertext.Length];

            using (var aes = new AesGcm(key, 16))
            {
                aes.Decrypt(nonce, ciphertext, tag, plaintext);
            }

            PasswordRecord? verifier = JsonSerializer.Deserialize<PasswordRecord>(plaintext, Json);
            return PasswordHasher.Verify(password, verifier);
        }
        catch
        {
            return false;
        }
    }
}
