using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FolderGuard.Core;

/// <summary>Windows 路径规范化与“子目录”判定。</summary>
public static class PathRules
{
    /// <summary>转为绝对路径；除盘符根目录（C:\）外去掉末尾分隔符。</summary>
    public static string Normalize(string path)
    {
        string full = Path.GetFullPath(path.Trim());
        while (full.Length > 3 &&
               (full.EndsWith(Path.DirectorySeparatorChar) || full.EndsWith(Path.AltDirectorySeparatorChar)))
        {
            full = full[..^1];
        }
        return full;
    }

    public static bool TryNormalize(string? path, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(path)) return false;
        try
        {
            normalized = Normalize(path);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool IsDriveRoot(string path)
    {
        if (!TryNormalize(path, out string p)) return false;
        return p.Length == 3 && p[1] == ':' && p[2] == '\\';
    }

    /// <summary>path 等于 root 或位于 root 之下（不区分大小写）。</summary>
    public static bool IsUnder(string path, string root)
    {
        if (!TryNormalize(path, out string p) || !TryNormalize(root, out string r)) return false;
        if (string.Equals(p, r, StringComparison.OrdinalIgnoreCase)) return true;
        string prefix = r.EndsWith(Path.DirectorySeparatorChar) ? r : r + Path.DirectorySeparatorChar;
        return p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>在多个受保护根目录中找出最深的那个（重叠配置时以更具体的为准）。</summary>
    public static string? FindDeepestRoot(string path, IEnumerable<string> roots)
    {
        string? best = null;
        foreach (string root in roots)
        {
            if (!IsUnder(path, root)) continue;
            if (best is null || root.Length > best.Length) best = root;
        }
        return best;
    }

    /// <summary>上一级目录；盘符根目录/UNC 共享根返回 null（此时回退到“此电脑”）。</summary>
    public static string? GetParent(string path)
    {
        if (!TryNormalize(path, out string p)) return null;
        if (p.Length <= 3) return null;

        if (p.StartsWith(@"\\", StringComparison.Ordinal))
        {
            string[] parts = p[2..].Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length <= 2) return null;
        }

        string? parent = Path.GetDirectoryName(p);
        if (string.IsNullOrEmpty(parent)) return null;
        if (!TryNormalize(parent, out string normalized)) return null;
        return normalized;
    }
}
