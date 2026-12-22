using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace FolderGuard.Core;

public sealed class RecordingDetection
{
    public bool Active { get; init; }
    public IReadOnlyList<string> Processes { get; init; } = Array.Empty<string>();
}

/// <summary>检测常见屏幕录制软件是否正在运行（OBS、Streamlabs、XSplit、Bandicam 等）。</summary>
internal static class RecordingDetector
{
    private static readonly string[] KnownProcesses =
    {
        "obs64", "obs32", "obs", "obs-browser",
        "Streamlabs OBS", "StreamlabsOBS",
        "XSplit.Core", "XSplitBroadcaster", "XSplit.Gamecaster",
        "bdcam", "Bandicam", "fraps", "Fraps",
        "CamtasiaRecorder", "CamtasiaStudio", "CamStudio",
        "Action", "Mirillis", "FlashBack", "Debut",
        "ShareX", "ScreenRec", "Loom", "Screenpresso",
        "Snagit32", "Snagit64", "oCam", "Apowersoft"
    };

    public static RecordingDetection Detect()
    {
        var found = new List<string>();
        foreach (string name in KnownProcesses)
        {
            try
            {
                if (Process.GetProcessesByName(name).Length > 0)
                {
                    found.Add(name);
                }
            }
            catch
            {
                // ignore
            }
        }

        return new RecordingDetection
        {
            Active = found.Count > 0,
            Processes = found.Distinct(StringComparer.OrdinalIgnoreCase).ToList()
        };
    }
}
