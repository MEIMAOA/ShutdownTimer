using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ShutdownTimer.Services
{
    /// <summary>
    /// 局域网快传：内置一个极简 HTTP 服务（TcpListener 实现，无需管理员/URL ACL），
    /// 手机连同一 Wi-Fi 后浏览器打开地址即可上传/下载文件。
    /// </summary>
    public static class LanTransferService
    {
        private static TcpListener? _listener;
        private static CancellationTokenSource? _cts;
        private static readonly object _lock = new();

        public static bool IsRunning { get; private set; }
        public static int Port { get; private set; } = 8975;

        public static string ShareDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Chronos", "lan_share");

        public static event Action<string>? Log;

        public static void Start(int port = 8975)
        {
            lock (_lock)
            {
                if (IsRunning) return;
                Port = port;
                Directory.CreateDirectory(ShareDir);
                _cts = new CancellationTokenSource();
                _listener = new TcpListener(IPAddress.Any, port);
                _listener.Start();
                IsRunning = true;
                var token = _cts.Token;
                _ = Task.Run(() => AcceptLoopAsync(_listener, token));
                Log?.Invoke($"服务已启动（端口 {port}）");
            }
        }

        public static void Stop()
        {
            lock (_lock)
            {
                if (!IsRunning) return;
                IsRunning = false;
                try { _cts?.Cancel(); } catch { }
                try { _listener?.Stop(); } catch { }
                _listener = null;
                _cts = null;
                Log?.Invoke("服务已停止");
            }
        }

        /// <summary>获取本机首个可用的局域网 IPv4 地址。</summary>
        public static string GetLocalIp()
        {
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                            return ua.Address.ToString();
                    }
                }
            }
            catch { }
            return "127.0.0.1";
        }

        private static async Task AcceptLoopAsync(TcpListener listener, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await listener.AcceptTcpClientAsync(ct).ConfigureAwait(false); }
                catch { break; }

                _ = Task.Run(() => HandleClientAsync(client));
            }
        }

        private static async Task HandleClientAsync(TcpClient client)
        {
            try
            {
                using (client)
                using (var stream = client.GetStream())
                {
                    // 读请求头（逐字节，直到 \r\n\r\n）
                    var headerBytes = new List<byte>(4096);
                    var one = new byte[1];
                    while (true)
                    {
                        int n = await stream.ReadAsync(one, 0, 1).ConfigureAwait(false);
                        if (n <= 0) return;
                        headerBytes.Add(one[0]);
                        if (headerBytes.Count >= 4 &&
                            headerBytes[headerBytes.Count - 1] == 10 &&
                            headerBytes[headerBytes.Count - 2] == 13 &&
                            headerBytes[headerBytes.Count - 3] == 10 &&
                            headerBytes[headerBytes.Count - 4] == 13)
                            break;
                        if (headerBytes.Count > 64 * 1024) return;
                    }

                    string header = Encoding.UTF8.GetString(headerBytes.ToArray());
                    string[] lines = header.Split("\r\n");
                    if (lines.Length == 0) return;

                    string[] parts = lines[0].Split(' ');
                    if (parts.Length < 2) return;
                    string method = parts[0];
                    string rawPath = parts[1];

                    long contentLength = 0;
                    foreach (string line in lines)
                    {
                        if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                            long.TryParse(line.Substring(15).Trim(), out contentLength);
                    }

                    string decoded = Uri.UnescapeDataString(rawPath);
                    int qIndex = decoded.IndexOf('?');
                    string pathOnly = qIndex >= 0 ? decoded.Substring(0, qIndex) : decoded;
                    string query = qIndex >= 0 ? decoded.Substring(qIndex + 1) : "";

                    if (method == "GET" && (pathOnly == "/" || pathOnly == "/index.html"))
                    {
                        await SendHtmlAsync(stream, BuildPage()).ConfigureAwait(false);
                    }
                    else if (method == "POST" && pathOnly == "/upload")
                    {
                        string name = SanitizeFileName(ExtractQuery(query, "name"));
                        if (string.IsNullOrWhiteSpace(name))
                        {
                            await SendTextAsync(stream, 400, "缺少文件名").ConfigureAwait(false);
                            return;
                        }
                        string dest = Path.Combine(ShareDir, name);
                        await CopyBodyToFileAsync(stream, contentLength, dest).ConfigureAwait(false);
                        Log?.Invoke($"收到文件：{name}");
                        await SendTextAsync(stream, 200, "OK").ConfigureAwait(false);
                    }
                    else if (method == "GET" && pathOnly.StartsWith("/download/", StringComparison.OrdinalIgnoreCase))
                    {
                        string name = SanitizeFileName(Uri.UnescapeDataString(
                            pathOnly.Substring("/download/".Length)));
                        string file = Path.Combine(ShareDir, name);
                        if (File.Exists(file))
                            await SendFileAsync(stream, file).ConfigureAwait(false);
                        else
                            await SendTextAsync(stream, 404, "文件不存在").ConfigureAwait(false);
                    }
                    else
                    {
                        await SendTextAsync(stream, 404, "Not Found").ConfigureAwait(false);
                    }
                }
            }
            catch { }
        }

        // ==================== 响应 ====================

        private static async Task SendHtmlAsync(NetworkStream stream, string html)
        {
            byte[] body = Encoding.UTF8.GetBytes(html);
            await SendResponseAsync(stream, 200, "OK", "text/html; charset=utf-8", body).ConfigureAwait(false);
        }

        private static async Task SendTextAsync(NetworkStream stream, int code, string text)
        {
            byte[] body = Encoding.UTF8.GetBytes(text);
            await SendResponseAsync(stream, code, code == 200 ? "OK" : "Error",
                "text/plain; charset=utf-8", body).ConfigureAwait(false);
        }

        private static async Task SendResponseAsync(NetworkStream stream, int code, string reason,
            string contentType, byte[] body)
        {
            string head = $"HTTP/1.1 {code} {reason}\r\n" +
                          $"Content-Type: {contentType}\r\n" +
                          $"Content-Length: {body.Length}\r\n" +
                          "Cache-Control: no-store\r\n" +
                          "Connection: close\r\n\r\n";
            byte[] headBytes = Encoding.UTF8.GetBytes(head);
            await stream.WriteAsync(headBytes, 0, headBytes.Length).ConfigureAwait(false);
            await stream.WriteAsync(body, 0, body.Length).ConfigureAwait(false);
        }

        private static async Task SendFileAsync(NetworkStream stream, string filePath)
        {
            var fi = new FileInfo(filePath);
            string head = "HTTP/1.1 200 OK\r\n" +
                          "Content-Type: application/octet-stream\r\n" +
                          $"Content-Length: {fi.Length}\r\n" +
                          "Cache-Control: no-store\r\n" +
                          "Connection: close\r\n\r\n";
            byte[] headBytes = Encoding.UTF8.GetBytes(head);
            await stream.WriteAsync(headBytes, 0, headBytes.Length).ConfigureAwait(false);

            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read,
                81920, useAsync: true);
            await fs.CopyToAsync(stream).ConfigureAwait(false);
            Log?.Invoke($"发送文件：{Path.GetFileName(filePath)}");
        }

        // ==================== 上传 ====================

        private static async Task CopyBodyToFileAsync(NetworkStream stream, long length, string destPath)
        {
            using var fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.Read,
                81920, useAsync: true);

            if (length <= 0) return;

            byte[] buffer = new byte[81920];
            long remaining = length;
            while (remaining > 0)
            {
                int want = (int)Math.Min(buffer.Length, remaining);
                int read = await stream.ReadAsync(buffer, 0, want).ConfigureAwait(false);
                if (read <= 0) break;
                await fs.WriteAsync(buffer, 0, read).ConfigureAwait(false);
                remaining -= read;
            }
            await fs.FlushAsync().ConfigureAwait(false);
        }

        // ==================== HTML 页面 ====================

        private static string BuildPage()
        {
            var sb = new StringBuilder();
            sb.Append("<!doctype html><html><head><meta charset=\"utf-8\">");
            sb.Append("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
            sb.Append("<title>局域网快传</title><style>");
            sb.Append("body{font-family:system-ui,-apple-system,'Segoe UI',sans-serif;margin:0;padding:16px;background:#f3f3f3;color:#222}");
            sb.Append(".card{background:#fff;border-radius:12px;padding:16px;margin-bottom:12px;box-shadow:0 1px 4px rgba(0,0,0,.08)}");
            sb.Append("h2{margin:0 0 12px}h3{margin:0 0 8px;font-size:15px}");
            sb.Append("button{background:#0a84ff;color:#fff;border:none;border-radius:8px;padding:8px 14px;font-size:14px;cursor:pointer}");
            sb.Append("input[type=file]{margin-bottom:8px}ul{padding-left:18px;margin:0}li{margin:4px 0}");
            sb.Append("a{color:#0a84ff;text-decoration:none}#st{color:#666;font-size:13px;margin-top:8px}");
            sb.Append("</style></head><body>");
            sb.Append("<h2>局域网快传</h2>");
            sb.Append("<div class=\"card\"><h3>上传到电脑</h3>");
            sb.Append("<input type=\"file\" id=\"f\" multiple><br>");
            sb.Append("<button onclick=\"up()\">上传</button><div id=\"st\"></div></div>");
            sb.Append("<div class=\"card\"><h3>电脑上的文件</h3><ul>");

            try
            {
                if (Directory.Exists(ShareDir))
                {
                    var files = Directory.GetFiles(ShareDir);
                    Array.Sort(files);
                    foreach (string f in files)
                    {
                        string name = Path.GetFileName(f);
                        sb.Append("<li><a href=\"/download/")
                          .Append(Uri.EscapeDataString(name))
                          .Append("\">")
                          .Append(WebUtility.HtmlEncode(name))
                          .Append("</a></li>");
                    }
                }
            }
            catch { }

            sb.Append("</ul></div>");
            sb.Append("<script>");
            sb.Append("async function up(){");
            sb.Append("const fs=document.getElementById('f').files;const st=document.getElementById('st');");
            sb.Append("for(let i=0;i<fs.length;i++){");
            sb.Append("st.textContent='上传中 '+(i+1)+'/'+fs.length+'：'+fs[i].name;");
            sb.Append("await fetch('/upload?name='+encodeURIComponent(fs[i].name),{method:'POST',body:fs[i]});}");
            sb.Append("st.textContent='上传完成，正在刷新…';location.reload();}");
            sb.Append("</script></body></html>");
            return sb.ToString();
        }

        // ==================== 工具 ====================

        private static string ExtractQuery(string query, string key)
        {
            if (string.IsNullOrEmpty(query)) return "";
            foreach (string kv in query.Split('&'))
            {
                int eq = kv.IndexOf('=');
                if (eq <= 0) continue;
                if (string.Equals(kv.Substring(0, eq), key, StringComparison.OrdinalIgnoreCase))
                    return kv.Substring(eq + 1);
            }
            return "";
        }

        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            name = name.Trim().Trim('"');
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return Path.GetFileName(name);
        }
    }
}
