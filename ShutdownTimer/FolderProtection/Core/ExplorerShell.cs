using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace FolderGuard.Core;

internal sealed record ExplorerWindowInfo(IntPtr Hwnd, string Path);

/// <summary>
/// 枚举当前文件资源管理器窗口及其路径，并可让指定窗口导航到另一个路径。
///
/// 在 Windows 11 上，普通权限（Medium 完整性）进程直接调用 Shell.Application.Windows()
/// 或创建 ShellWindows COM 对象会被拒绝访问。独立版 FolderGuard 之前依靠高权限计划任务运行；
/// 内置到 ShutdownTimer 后主程序按普通权限启动，所以这里保留进程内快速路径，并在它被拒绝时
/// 自动改用 Windows 自带的 Windows PowerShell（其 Shell.Application 自动化在该权限下可用）
/// 作为轻量桥接进程。这样不需要给整个 ShutdownTimer 提权或弹出 UAC。
/// </summary>
internal sealed class ExplorerShell : IDisposable
{
    private dynamic? _shell;
    private bool _nativeUnavailable;
    private bool _loggedFallback;

    private Process? _bridge;
    private StreamWriter? _bridgeIn;
    private StreamReader? _bridgeOut;
    private Task<string>? _bridgeErrDrain;
    private bool _disposed;

    private const string BridgeScript = """
        $ErrorActionPreference = 'Stop'
        [Console]::InputEncoding = New-Object System.Text.UTF8Encoding($false)
        [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
        try { $sh = New-Object -ComObject Shell.Application } catch { [Console]::Out.WriteLine('ERR|shell'); exit 1 }
        while ($true) {
            $line = [Console]::In.ReadLine()
            if ($null -eq $line) { break }
            try {
                if ($line -eq 'SNAP') {
                    $wins = $sh.Windows()
                    $count = [int]$wins.Count
                    for ($i = 0; $i -lt $count; $i++) {
                        try {
                            $w = $wins.Item($i)
                            if ($null -ne $w) {
                                $url = [string]$w.LocationURL
                                $b64 = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($url))
                                [Console]::Out.WriteLine('WIN|' + [long]$w.HWND + '|' + $b64)
                            }
                        } catch { }
                    }
                    [Console]::Out.WriteLine('END')
                } elseif ($line.StartsWith('NAV|')) {
                    $parts = $line.Split('|', 3)
                    $want = [long]$parts[1]
                    $target = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($parts[2]))
                    $ok = $false
                    $wins = $sh.Windows()
                    for ($i = 0; $i -lt [int]$wins.Count; $i++) {
                        try {
                            $w = $wins.Item($i)
                            if ([long]$w.HWND -eq $want) { $w.Navigate2($target); $ok = $true; break }
                        } catch { }
                    }
                    if ($ok) { [Console]::Out.WriteLine('OK') } else { [Console]::Out.WriteLine('ERR|notfound') }
                }
                [Console]::Out.Flush()
            } catch {
                try { [Console]::Out.WriteLine('ERR|' + $_.Exception.Message.Replace("`r", ' ').Replace("`n", ' ')); [Console]::Out.Flush() } catch { }
            }
        }
        """;

    private dynamic? Shell
    {
        get
        {
            if (_shell is not null) return _shell;
            try
            {
                Type? type = Type.GetTypeFromProgID("Shell.Application");
                if (type is null) return null;
                _shell = Activator.CreateInstance(type);
            }
            catch (Exception ex)
            {
                Log.Warn($"创建 Shell.Application COM 对象失败：{ex.Message}");
                return null;
            }
            return _shell;
        }
    }

    public List<ExplorerWindowInfo> Snapshot()
    {
        if (!_nativeUnavailable)
        {
            if (TryNativeSnapshot(out List<ExplorerWindowInfo>? native))
                return native ?? new List<ExplorerWindowInfo>();
            _nativeUnavailable = true;
            LogNativeFallback();
        }
        return BridgeSnapshot();
    }

    private void LogNativeFallback()
    {
        if (_loggedFallback) return;
        _loggedFallback = true;
        Log.Info("进程内 Shell.Application 在当前权限下不可用，已启用 Windows PowerShell 资源管理器桥接");
    }

    private bool TryNativeSnapshot(out List<ExplorerWindowInfo>? result)
    {
        result = new List<ExplorerWindowInfo>();
        dynamic? shell = Shell;
        if (shell is null) return false;

        dynamic? windows = null;
        try
        {
            windows = shell.Windows();
            int count = (int)windows.Count;
            for (int i = 0; i < count; i++)
            {
                dynamic? w = null;
                try
                {
                    w = windows.Item(i);
                    long hwndValue = Convert.ToInt64(w.HWND);
                    if (hwndValue == 0) continue;
                    var hwnd = new IntPtr(hwndValue);
                    if (!IsExplorerWindow(hwnd)) continue;
                    string? path = TryGetFilesystemPathFromUrl(w.LocationURL as string);
                    if (path is null) path = TryGetFilesystemPathFromDocument(w);
                    if (path is not null) result.Add(new ExplorerWindowInfo(hwnd, path));
                }
                catch
                {
                    // 窗口可能在枚举过程中被关闭。
                }
                finally
                {
                    ReleaseCom(w);
                }
            }
            return true;
        }
        catch (Exception ex)
        {
            Log.Info($"进程内枚举资源管理器窗口不可用：{ex.Message}");
            result = null;
            return false;
        }
        finally
        {
            ReleaseCom(windows);
        }
    }

    private bool IsExplorerWindow(IntPtr hwnd)
    {
        if (!Native.IsWindowVisible(hwnd) || Native.IsIconic(hwnd)) return false;
        string className = Native.GetWindowClassName(hwnd);
        return className.Equals("CabinetWClass", StringComparison.OrdinalIgnoreCase) ||
               className.Equals("ExploreWClass", StringComparison.OrdinalIgnoreCase);
    }

    private static string? TryGetFilesystemPathFromUrl(string? url)
    {
        if (string.IsNullOrEmpty(url)) return null;
        if (!url.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            string local = new Uri(url).LocalPath;
            return PathRules.TryNormalize(local, out string normalized) ? normalized : null;
        }
        catch
        {
            return null;
        }
    }

    private static string? TryGetFilesystemPathFromDocument(dynamic w)
    {
        try
        {
            dynamic? document = w.Document;
            if (document is null) return null;
            string? path = document.Folder.Self.Path as string;
            return !string.IsNullOrEmpty(path) && PathRules.TryNormalize(path, out string normalized)
                ? normalized : null;
        }
        catch
        {
            return null;
        }
    }

    public string? FindPathByHwnd(IntPtr hwnd)
    {
        foreach (ExplorerWindowInfo info in Snapshot())
        {
            if (info.Hwnd == hwnd) return info.Path;
        }
        return null;
    }

    /// <summary>让指定资源管理器窗口导航到目标路径；目标也可以是 shell: 路径。</summary>
    public bool Navigate(IntPtr hwnd, string target)
    {
        if (!_nativeUnavailable)
        {
            bool navigated = NativeNavigate(hwnd, target);
            if (navigated) return true;
        }
        return BridgeNavigate(hwnd, target);
    }

    private bool NativeNavigate(IntPtr hwnd, string target)
    {
        dynamic? shell = Shell;
        if (shell is null) return false;

        dynamic? windows = null;
        try
        {
            windows = shell.Windows();
            int count = (int)windows.Count;
            for (int i = 0; i < count; i++)
            {
                dynamic? w = null;
                try
                {
                    w = windows.Item(i);
                    if (Convert.ToInt64(w.HWND) != hwnd.ToInt64()) continue;
                    try
                    {
                        w.Navigate2(target);
                        Log.Info($"资源管理器 {hwnd} 导航到：{target}");
                        return true;
                    }
                    catch
                    {
                        w.Navigate2(target, 0);
                        Log.Info($"资源管理器 {hwnd} 导航到：{target}（带 flags）");
                        return true;
                    }
                }
                catch
                {
                    // ignore this window
                }
                finally
                {
                    ReleaseCom(w);
                }
            }
            return true;
        }
        catch (Exception ex)
        {
            if (!_nativeUnavailable)
            {
                _nativeUnavailable = true;
                LogNativeFallback();
            }
            Log.Info($"进程内导航资源管理器不可用：{ex.Message}");
            return false;
        }
        finally
        {
            ReleaseCom(windows);
        }
    }

    // ==================== Windows PowerShell 桥接回退 ====================

    private bool EnsureBridge()
    {
        if (_disposed) return false;
        if (_bridge is not null && !_bridge.HasExited && _bridgeIn is not null && _bridgeOut is not null)
            return true;

        DisposeBridge();
        try
        {
            string ps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
                "WindowsPowerShell", "v1.0", "powershell.exe");
            if (!File.Exists(ps)) return false;

            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(BridgeScript));
            var psi = new ProcessStartInfo
            {
                FileName = ps,
                Arguments = "-NoLogo -NoProfile -NonInteractive -STA -ExecutionPolicy Bypass -EncodedCommand " + encoded,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                WorkingDirectory = AppContext.BaseDirectory
            };
            Process? process = Process.Start(psi);
            if (process is null) return false;
            _bridge = process;
            _bridgeIn = process.StandardInput;
            _bridgeIn.AutoFlush = true;
            _bridgeOut = process.StandardOutput;
            _bridgeErrDrain = process.StandardError.ReadToEndAsync();
            return true;
        }
        catch (Exception ex)
        {
            Log.Warn($"启动资源管理器桥接失败：{ex.Message}");
            DisposeBridge();
            return false;
        }
    }

    private string? ReadBridgeLine(int timeoutMs)
    {
        if (_bridgeOut is null) return null;
        try
        {
            Task<string?> read = _bridgeOut.ReadLineAsync();
            if (!read.Wait(timeoutMs))
            {
                Log.Warn("资源管理器桥接响应超时");
                DisposeBridge();
                return null;
            }
            string? line = read.Result;
            if (line is null) DisposeBridge();
            return line;
        }
        catch (Exception ex)
        {
            Log.Warn($"读取资源管理器桥接失败：{ex.Message}");
            DisposeBridge();
            return null;
        }
    }

    private List<ExplorerWindowInfo> BridgeSnapshot()
    {
        var result = new List<ExplorerWindowInfo>();
        if (!EnsureBridge() || _bridgeIn is null) return result;

        try
        {
            _bridgeIn.WriteLine("SNAP");
            for (int guard = 0; guard < 1000; guard++)
            {
                string? line = ReadBridgeLine(3000);
                if (line is null) break;
                if (line == "END") break;
                if (line.StartsWith("ERR|", StringComparison.Ordinal)) break;
                if (!line.StartsWith("WIN|", StringComparison.Ordinal)) continue;
                string[] parts = line.Split(new[] { '|' }, 3);
                if (parts.Length != 3 || !long.TryParse(parts[1], out long hwndValue) || hwndValue == 0) continue;
                string url;
                try { url = Encoding.UTF8.GetString(Convert.FromBase64String(parts[2])); }
                catch { continue; }

                var hwnd = new IntPtr(hwndValue);
                if (!IsExplorerWindow(hwnd)) continue;
                string? path = TryGetFilesystemPathFromUrl(url);
                if (path is not null) result.Add(new ExplorerWindowInfo(hwnd, path));
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"资源管理器桥接枚举失败：{ex.Message}");
            DisposeBridge();
        }
        return result;
    }

    private bool BridgeNavigate(IntPtr hwnd, string target)
    {
        if (!EnsureBridge() || _bridgeIn is null) return false;
        try
        {
            string payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(target));
            _bridgeIn.WriteLine($"NAV|{hwnd.ToInt64()}|{payload}");
            string? line = ReadBridgeLine(3000);
            bool ok = line == "OK";
            Log.Info(ok
                ? $"资源管理器 {hwnd} 通过桥接导航到：{target}"
                : $"资源管理器桥接导航失败：{target}（{line ?? "无响应"}）");
            return ok;
        }
        catch (Exception ex)
        {
            Log.Warn($"资源管理器桥接导航失败：{ex.Message}");
            DisposeBridge();
            return false;
        }
    }

    private void DisposeBridge()
    {
        try { _bridgeIn?.Close(); } catch { }
        try
        {
            if (_bridge is not null)
            {
                if (!_bridge.HasExited && !_bridge.WaitForExit(300)) _bridge.Kill(entireProcessTree: true);
                _bridge.Dispose();
            }
        }
        catch { }
        _bridge = null;
        _bridgeIn = null;
        _bridgeOut = null;
        _bridgeErrDrain = null;
    }

    private static void ReleaseCom(object? comObject)
    {
        if (comObject is null) return;
        try
        {
            if (Marshal.IsComObject(comObject)) Marshal.ReleaseComObject(comObject);
        }
        catch
        {
            // ignore
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        DisposeBridge();
        ReleaseCom(_shell);
        _shell = null;
    }
}
