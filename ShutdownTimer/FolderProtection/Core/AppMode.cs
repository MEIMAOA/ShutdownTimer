using System;

namespace FolderGuard.Core;

/// <summary>构建变体信息：Lite 版移除子文件夹分级保护/单独密码等子文件夹功能。</summary>
internal static class AppMode
{
#if LITE
    public const bool IsLite = true;
#else
    public const bool IsLite = false;
#endif
}
