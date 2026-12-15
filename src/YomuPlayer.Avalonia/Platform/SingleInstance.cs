using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

// One running window per channel. A second launch (for example from a yomu:// link) hands its link
// to the first over a Unix domain socket in $XDG_RUNTIME_DIR and exits. The socket bind, not a lock
// file, is the authority: the kernel releases it when the owner dies, even after a crash.
public static class SingleInstance
{
    private static string SocketPath
    {
        get
        {
            var runtime = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
            var dir = !string.IsNullOrWhiteSpace(runtime) && Directory.Exists(runtime)
                ? runtime
                : Path.GetTempPath();
            var suffix = AppPaths.IsNightly ? "-nightly" : "";
#if DEBUG
            suffix += "-debug";
#endif
            return Path.Combine(dir, "yomu-player" + suffix + ".sock");
        }
    }

    private static Socket? _listener;
    private static CancellationTokenSource? _cts;

    public static string? FindLinkArg(string[] args) =>
        args.Skip(1).FirstOrDefault(a => LinkParser.Parse(a) is not null);

    // Must be called before any window or long startup work. Returns false when another instance owns the socket.
    public static bool Acquire()
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                _listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                _listener.Bind(new UnixDomainSocketEndPoint(SocketPath));
                _listener.Listen(4);
                return true;
            }
            catch (SocketException)
            {
                _listener?.Dispose();
                _listener = null;

                // A socket file left behind by a crashed previous run also fails the bind.
                // If nobody answers, it is stale: remove it and retry once.
                if (AnotherInstanceAnswers()) return false;
                try { File.Delete(SocketPath); } catch { return true; }
            }
            catch
            {
                // Never block startup because a socket path is unavailable.
                return true;
            }
        }
        return true;
    }

    private static bool AnotherInstanceAnswers()
    {
        Socket? probe = null;
        try
        {
            probe = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            probe.Connect(new UnixDomainSocketEndPoint(SocketPath));
            return true;
        }
        catch
        {
            return false;
        }
        finally
        {
            probe?.Dispose();
        }
    }

    // True when another instance is running and accepted the request.
    public static bool TryForward(string? message)
    {
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while (DateTime.UtcNow < deadline)
        {
            Socket? client = null;
            try
            {
                client = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                client.Connect(new UnixDomainSocketEndPoint(SocketPath));
                var bytes = Encoding.UTF8.GetBytes((message ?? "focus") + "\n");
                client.Send(bytes);
                client.Dispose();
                return true;
            }
            catch
            {
                client?.Dispose();
                // The first instance may still be creating its window/server.
                Thread.Sleep(120);
            }
        }
        return false;
    }

    public static void StartServer(Action<string> onMessage)
    {
        if (_listener is null) return;
        _cts = new CancellationTokenSource();
        var listener = _listener;
        var ct = _cts.Token;
        _ = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    using var client = await listener.AcceptAsync(ct);
                    var buffer = new byte[4096];
                    var read = await client.ReceiveAsync(buffer, SocketFlags.None, ct);
                    if (read > 0)
                    {
                        var line = Encoding.UTF8.GetString(buffer, 0, read).Trim();
                        if (!string.IsNullOrWhiteSpace(line)) onMessage(line);
                    }
                    client.Dispose();
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    await Task.Delay(500, ct).ContinueWith(_ => { });
                }
            }
        }, ct);
    }

    public static void Release()
    {
        try { _cts?.Cancel(); } catch { }
        try { _listener?.Dispose(); } catch { }
        _listener = null;
        try { File.Delete(SocketPath); } catch { }
    }

    // Opens a URL with the desktop's default handler, trying fallbacks in order. Returns true when an
    // opener accepted the URL (exit 0, or still running = browser launching in the foreground).
    // Every attempt is logged: xdg-open can exit 0 without opening anything (e.g. Flatpak portal
    // hiccups), and the log is the only evidence of which opener actually worked.
    public static bool OpenExternal(string url)
    {
        foreach (var (file, args) in Openers(url))
        {
            try
            {
                var psi = new ProcessStartInfo(file)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                foreach (var arg in args) psi.ArgumentList.Add(arg);

                using var process = Process.Start(psi);
                if (process is null) continue;

                if (process.WaitForExit(2500))
                {
                    Log.Write($"open {file}: exited {process.ExitCode}");
                    if (process.ExitCode == 0) return true;
                    continue;
                }

                Log.Write($"open {file}: still running after 2.5s (treating as launched)");
                return true;
            }
            catch (Exception e)
            {
                Log.Write($"open {file} failed: {e.Message}");
            }
        }

        AppServices.ReportError("Could not open the link with your default browser.");
        return false;
    }

    private static IEnumerable<(string File, string[] Args)> Openers(string url)
    {
        yield return ("xdg-open", new[] { url });
        yield return ("gio", new[] { "open", url });

        var browser = Environment.GetEnvironmentVariable("BROWSER");
        if (!string.IsNullOrWhiteSpace(browser))
            yield return (browser.Trim(), new[] { url });

        yield return ("flatpak", new[] { "run", "org.mozilla.firefox", url });
        yield return ("flatpak", new[] { "run", "com.google.Chrome", url });
        yield return ("firefox", new[] { url });
        yield return ("google-chrome", new[] { url });
        yield return ("chromium", new[] { url });
    }
}
