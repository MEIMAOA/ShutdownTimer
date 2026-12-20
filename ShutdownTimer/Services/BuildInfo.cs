using System;

namespace ShutdownTimer.Services
{
    /// <summary>编译期信息：区分正式版、教育分支版与定制版。</summary>
    public static class BuildInfo
    {
#if EDUCATION
        public static readonly bool IsEducation = true;
        public static readonly bool IsCustom = false;
        public const string DefaultChannel = "Education";
        public const string AppName = "ShutdownTimer-Edu";
        public const string VersionSuffix = "-Edu";
#elif CUSTOM
        public static readonly bool IsEducation = false;
        public static readonly bool IsCustom = true;
        public const string DefaultChannel = "Custom";
        public const string AppName = "ShutdownTimer-Custom";
        public const string VersionSuffix = "-Custom";
#else
        public static readonly bool IsEducation = false;
        public static readonly bool IsCustom = false;
        public const string DefaultChannel = "Official";
        public const string AppName = "时序";
        public const string VersionSuffix = "";
#endif

        /// <summary>是否包含教育分支版的独占功能（软件管控、Alt+L 退出、进程守护）。教育版与定制版均为 true。</summary>
        public static bool HasEduFeatures => IsEducation || IsCustom;

        /// <summary>当前程序集版本 + 版本后缀（教育版 -Edu / 定制版 -Custom）。</summary>
        public static string GetDisplayVersion()
        {
            try
            {
                var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
                return (v != null ? "v" + v : "v0.0.0.0") + VersionSuffix;
            }
            catch
            {
                return "v0.0.0.0" + VersionSuffix;
            }
        }
    }
}
