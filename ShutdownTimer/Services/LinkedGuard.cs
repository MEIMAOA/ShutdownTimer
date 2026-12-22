using System;

namespace ShutdownTimer.Services
{
    /// <summary>
    /// 兼容旧版调用点的空实现。
    /// 自 v3 起 FolderGuard 已直接内置到 ShutdownTimer，不再有一个需要互相拉起的外部守护进程；
    /// 因此这里不能再启动 FolderGuard，也不能保留旧的 FolderGuard.path / 计划任务联动。
    /// </summary>
    public static class LinkedGuard
    {
        public static void StartMain() { }
        public static void MarkExited() { }
    }
}
