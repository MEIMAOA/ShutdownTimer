using System;
using System.Security.Cryptography;
using ShutdownTimer.Services;

namespace FolderGuard.Security;

/// <summary>PBKDF2-HMAC-SHA256 密码哈希（随机盐，恒定时间比较），绝不明文保存密码。</summary>
public static class PasswordHasher
{
    public const int DefaultIterations = 210_000;
    private const int SaltBytes = 16;
    private const int HashBytes = 32;

    public static PasswordRecord Create(string password, int iterations = DefaultIterations)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltBytes);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, HashBytes);
        return new PasswordRecord
        {
            Iterations = iterations,
            Salt = Convert.ToBase64String(salt),
            Hash = Convert.ToBase64String(hash)
        };
    }

    public static bool Verify(string? password, PasswordRecord? record)
    {
        if (record is null || string.IsNullOrEmpty(password)) return false;
        try
        {
            byte[] salt = Convert.FromBase64String(record.Salt);
            byte[] expected = Convert.FromBase64String(record.Hash);
            if (salt.Length < 8 || expected.Length < 8) return false;
            int iterations = record.Iterations > 0 ? record.Iterations : DefaultIterations;
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(
                password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>返回 null 表示合法，否则返回中文错误提示。</summary>
    public static string? Validate(string? password, string label = "密码")
    {
        string localizedLabel = Loc.T(label);
        if (string.IsNullOrEmpty(password)) return string.Format(Loc.T("{0}不能为空"), localizedLabel);
        if (password.Length < 4) return string.Format(Loc.T("{0}至少需要 4 个字符"), localizedLabel);
        if (password.Length > 128) return string.Format(Loc.T("{0}最多 128 个字符"), localizedLabel);
        foreach (char ch in password)
        {
            if (char.IsControl(ch) && ch != '\t') return string.Format(Loc.T("{0}不能包含控制字符"), localizedLabel);
        }
        return null;
    }
}

public sealed class PasswordRecord
{
    public int Iterations { get; set; } = PasswordHasher.DefaultIterations;
    public string Salt { get; set; } = string.Empty;
    public string Hash { get; set; } = string.Empty;
}
