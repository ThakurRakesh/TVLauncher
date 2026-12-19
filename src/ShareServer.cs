// Copyright (c) 2026 Rakesh Kumar <rakkarajput@gmail.com>. All rights reserved.
using System.Net;
using System.Net.Sockets;
using System.Text;
using Android.Content;

namespace RakeshTvLauncher;

/// <summary>
/// "Share TV Home": a tiny web server on this TV (port 8765, home Wi-Fi only) that hands out
/// this launcher's own APK. Another Android TV or phone opens http://&lt;this TV&gt;:8765 in a
/// browser (or the Downloader app), downloads TVHome.apk and installs it. Runs only while the
/// Share window is open; nothing is uploaded anywhere.
/// </summary>
sealed class ShareServer : IDisposable
{
    public const int Port = 8765;
    readonly string _apk;
    readonly string _version;
    TcpListener? _listener;
    CancellationTokenSource? _cts;

    public ShareServer(Context c)
    {
        _apk = c.ApplicationInfo!.SourceDir!;
        _version = c.PackageManager!.GetPackageInfo(c.PackageName!, 0)!.VersionName ?? "";
    }

    /// <summary>This TV's address on the home network, or null when not connected.</summary>
    public static string? LocalIp()
    {
        try
        {
            var ifs = Java.Net.NetworkInterface.NetworkInterfaces;
            while (ifs != null && ifs.HasMoreElements)
            {
                var ni = (Java.Net.NetworkInterface)ifs.NextElement()!;
                if (!ni.IsUp || ni.IsLoopback) continue;
                var addrs = ni.InetAddresses;
                while (addrs != null && addrs.HasMoreElements)
                {
                    var a = (Java.Net.InetAddress)addrs.NextElement()!;
                    if (a is Java.Net.Inet4Address && a.IsSiteLocalAddress) return a.HostAddress;
                }
            }
        }
        catch { }
        return null;
    }

    public void Start()
    {
        _cts = new CancellationTokenSource();
        _listener = new TcpListener(IPAddress.Any, Port);
        _listener.Start();
        var token = _cts.Token;
        Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await _listener.AcceptTcpClientAsync(token); }
                catch { break; }
                _ = Task.Run(() => Serve(client, token));
            }
        });
    }

    async Task Serve(TcpClient client, CancellationToken token)
    {
        using (client)
        {
            try
            {
                client.ReceiveTimeout = client.SendTimeout = 15000;
                var s = client.GetStream();
                var buf = new byte[2048];
                int n = await s.ReadAsync(buf, token);
                var line = Encoding.ASCII.GetString(buf, 0, n).Split('\n')[0];
                var path = line.Split(' ').ElementAtOrDefault(1) ?? "/";
                if (path.StartsWith("/TVHome", StringComparison.OrdinalIgnoreCase) && path.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
                {
                    await using var f = File.OpenRead(_apk);
                    var head = "HTTP/1.1 200 OK\r\nContent-Type: application/vnd.android.package-archive\r\n" +
                               $"Content-Length: {f.Length}\r\nContent-Disposition: attachment; filename=\"TVHome.apk\"\r\nConnection: close\r\n\r\n";
                    await s.WriteAsync(Encoding.ASCII.GetBytes(head), token);
                    await f.CopyToAsync(s, 81920, token);
                }
                else
                {
                    var body = Encoding.UTF8.GetBytes(Page());
                    var head = $"HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n";
                    await s.WriteAsync(Encoding.ASCII.GetBytes(head), token);
                    await s.WriteAsync(body, token);
                }
            }
            catch (Exception ex) { Android.Util.Log.Warn("TvHome", "share: " + ex.Message); }
        }
    }

    string Page() => $$"""
        <!doctype html><html><head><meta name="viewport" content="width=device-width,initial-scale=1">
        <title>TV Home</title><style>
        body{font-family:sans-serif;background:#10151f;color:#e9eef6;margin:0;padding:6vh 6vw;line-height:1.5}
        a.b{display:inline-block;background:#7fd8ff;color:#10151f;padding:16px 28px;border-radius:30px;font-size:22px;text-decoration:none;font-weight:600}
        li{margin:8px 0} small{color:#93a1b5}</style></head><body>
        <h1>TV Home {{_version}}</h1>
        <p>An animated Home screen for Android TV: live wallpapers, weather, themes and fonts.</p>
        <p><a class="b" href="/TVHome.apk">Download TVHome.apk</a></p>
        <ol><li>On the other Android TV, open this page (Downloader app or a browser) and download.</li>
        <li>Open the file and press <b>Install</b> (allow "Install unknown apps" if the TV asks).</li>
        <li>Open <b>TV Home</b> and follow "Make TV Home your Home screen".</li></ol>
        <small>Works on Android TV 8.0 and newer, 32-bit and 64-bit. Copyright (c) 2026 Rakesh Kumar. All rights reserved.</small>
        </body></html>
        """;

    public void Dispose()
    {
        _cts?.Cancel();
        try { _listener?.Stop(); } catch { }
        _listener = null;
    }
}
