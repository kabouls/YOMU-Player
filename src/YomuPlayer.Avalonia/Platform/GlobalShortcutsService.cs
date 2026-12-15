using System.Net.Sockets;
using System.Text;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

// Global keyboard shortcuts via the XDG GlobalShortcuts portal (org.freedesktop.portal.GlobalShortcuts):
// on KDE Wayland, compositor-level media keys are routed through the portal, which asks the user to
// bind keys to our shortcuts (Play/Pause, Next, Previous, Volume up/down) in system settings.
// Uses the same hand-rolled D-Bus wire client as MPRIS (see DbusWire for why).
public sealed class GlobalShortcutsService : IDisposable
{
    private const string PortalPath = "/org/freedesktop/portal/desktop";
    private const string PortalIface = "org.freedesktop.portal.GlobalShortcuts";
    private const string PortalDest = "org.freedesktop.portal.Desktop";
    private const string RequestIface = "org.freedesktop.portal.Request";
    private const string HandleToken = "yomu_gs1";

    private static readonly (string Id, string Description)[] Shortcuts =
    {
        ("play-pause", "Play or pause"),
        ("next-track", "Next track"),
        ("previous-track", "Previous track"),
        ("volume-up", "Volume up"),
        ("volume-down", "Volume down")
    };

    private readonly PlayerService _player;
    private readonly object _writeGate = new();
    private Socket? _socket;
    private uint _serial = 1;
    private CancellationTokenSource? _cts;
    private volatile bool _connected;
    private volatile bool _gaveUp;
    private bool _awaitingSession;
    private uint _createSessionSerial;
    private string? _sessionHandle;

    public GlobalShortcutsService(PlayerService player)
    {
        _player = player;
        _cts = new CancellationTokenSource();
        _ = ConnectionLoopAsync(_cts.Token);
    }

    private async Task ConnectionLoopAsync(CancellationToken ct)
    {
        var address = Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS");
        if (string.IsNullOrWhiteSpace(address))
        {
            Log.Write("GlobalShortcuts: no session bus, global media keys unavailable");
            return;
        }

        while (!ct.IsCancellationRequested && !_gaveUp)
        {
            try
            {
                await ConnectAndRunAsync(address, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception e)
            {
                Log.Write("GlobalShortcuts connection ended: " + e.Message);
            }
            finally
            {
                _connected = false;
                _awaitingSession = false;
                _sessionHandle = null;
                try { _socket?.Dispose(); } catch { }
                _socket = null;
            }

            if (_gaveUp) break;
            try { await Task.Delay(2000, ct); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task ConnectAndRunAsync(string address, CancellationToken ct)
    {
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        _socket = socket;
        await socket.ConnectAsync(DbusWire.UnixEndPoint(address), ct);
        var reader = new SocketReader(socket);

        // AUTH EXTERNAL <hex(uid)>
        var uid = DbusWire.GetUid().ToString();
        await SendRawAsync(socket, Encoding.ASCII.GetBytes("\0AUTH EXTERNAL " + DbusWire.ToHex(Encoding.ASCII.GetBytes(uid)) + "\r\n"), ct);
        var authReply = await reader.ReadLineAsync(ct);
        if (!authReply.StartsWith("OK ", StringComparison.Ordinal))
            throw new InvalidOperationException("D-Bus authentication failed: " + authReply);
        await SendRawAsync(socket, Encoding.ASCII.GetBytes("BEGIN\r\n"), ct);

        // HELLO (unique name not needed beyond the handshake)
        _ = await CallAsync(socket, reader, "org.freedesktop.DBus", "/org/freedesktop/DBus",
            "org.freedesktop.DBus", "Hello", "", new byte[0], ct);

        lock (_writeGate) _connected = true;

        // Portal version: GlobalShortcuts needs v1+ (v2 on current KDE).
        var versionReply = await CallAsync(socket, reader, PortalDest, PortalPath,
            "org.freedesktop.DBus.Properties", "Get", "ss",
            BodyStrings(PortalIface, "version"), ct);
        uint version = 0;
        if (versionReply.Type == 2)
        {
            try { version = new MsgReader(versionReply.Body).ReadVariant() as uint? ?? 0; }
            catch { }
        }
        if (version < 1)
        {
            Log.Write($"GlobalShortcuts: portal unavailable (version {version}), global media keys disabled");
            _gaveUp = true;
            return;
        }

        await CallAsync(socket, reader, "org.freedesktop.DBus", "/org/freedesktop/DBus",
            "org.freedesktop.DBus", "AddMatch", "s",
            BodyStrings($"interface='{RequestIface}',member='Response'"), ct);
        await CallAsync(socket, reader, "org.freedesktop.DBus", "/org/freedesktop/DBus",
            "org.freedesktop.DBus", "AddMatch", "s",
            BodyStrings($"interface='{PortalIface}',member='Activated'"), ct);

        // CreateSession: the Response signal carries the session handle.
        _awaitingSession = true;
        var options = new MsgBuilder();
        options.WriteDict(new Dictionary<string, object> { ["handle_token"] = HandleToken });
        _createSessionSerial = NextSerial();
        SendMessage(DbusWire.BuildMessage(1, _createSessionSerial, options.ToArray(), fields =>
        {
            fields.Add((1, new DbusPath(PortalPath)));
            fields.Add((2, PortalIface));
            fields.Add((3, "CreateSession"));
            fields.Add((6, PortalDest));
            fields.Add((8, new DbusSignature("a{sv}")));
        }));
        Log.Write("GlobalShortcuts: session requested (portal v" + version + ")");

        while (!ct.IsCancellationRequested)
        {
            var message = await reader.ReadMessageAsync(ct);
            if (message is null) break;
            try
            {
                HandleMessage(message);
            }
            catch (Exception e)
            {
                Log.Write("GlobalShortcuts handle failed: " + e.Message);
            }
        }
    }

    private static byte[] BodyStrings(params string[] values)
    {
        var body = new MsgBuilder();
        foreach (var value in values) body.WriteString(value);
        return body.ToArray();
    }

    private void HandleMessage(ParsedMessage message)
    {
        if (message.Type == 3 && message.ReplySerial == _createSessionSerial && _awaitingSession)
        {
            // e.g. NotAllowed when the portal cannot identify the app (no matching .desktop file).
            Log.Write("GlobalShortcuts: CreateSession failed: " + (message.ErrorName ?? "unknown error"));
            _awaitingSession = false;
            _gaveUp = true;
            CloseSocket();
            return;
        }
        if (message.Type != 4) return; // signals only; the portal never calls us

        if (message.Interface == RequestIface && message.Member == "Response"
            && message.Path is not null && message.Path.Contains(HandleToken))
        {
            HandleResponse(message);
            return;
        }

        if (message.Interface == PortalIface && message.Member == "Activated")
        {
            try
            {
                var reader = new MsgReader(message.Body);
                _ = reader.ReadString(); // session handle
                var shortcutId = reader.ReadString();
                DispatchShortcut(shortcutId);
            }
            catch (Exception e)
            {
                Log.Write("GlobalShortcuts Activated parse failed: " + e.Message);
            }
        }
    }

    private void HandleResponse(ParsedMessage message)
    {
        if (!_awaitingSession) return;

        var reader = new MsgReader(message.Body);
        var response = reader.ReadUInt32();
        if (response != 0)
        {
            Log.Write($"GlobalShortcuts: session creation refused (response {response})");
            _awaitingSession = false;
            _gaveUp = true;
            CloseSocket();
            return;
        }

        var results = reader.ReadVariantDict();
        if (results.TryGetValue("session_handle", out var handle) && handle is string sessionHandle)
        {
            _sessionHandle = sessionHandle;
            _awaitingSession = false;
            BindShortcuts(sessionHandle);
        }
        else
        {
            Log.Write("GlobalShortcuts: session response without a handle");
            _awaitingSession = false;
            _gaveUp = true;
            CloseSocket();
        }
    }

    private void BindShortcuts(string sessionHandle)
    {
        var body = new MsgBuilder();
        body.WriteObjectPath(sessionHandle);

        // a{sava{ss}}: shortcut id -> [ {description}, {} (trigger details) ]
        var dictLenPos = body.ReserveUInt32();
        body.Align(8);
        var dictStart = body.Count;
        foreach (var (id, description) in Shortcuts)
        {
            body.Align(8);
            body.WriteString(id);
            var arrayLenPos = body.ReserveUInt32();
            var arrayStart = body.Count;
            body.WriteVariantStringDict(new Dictionary<string, string> { ["description"] = description });
            body.WriteVariantStringDict(new Dictionary<string, string>());
            body.PatchUInt32(arrayLenPos, (uint)(body.Count - arrayStart));
        }
        body.PatchUInt32(dictLenPos, (uint)(body.Count - dictStart));

        body.WriteString(""); // parent window (none - not a frozen smoke test)
        body.WriteDict(new Dictionary<string, object>());

        SendMessage(DbusWire.BuildMessage(1, NextSerial(), body.ToArray(), fields =>
        {
            fields.Add((1, new DbusPath(PortalPath)));
            fields.Add((2, PortalIface));
            fields.Add((3, "BindShortcuts"));
            fields.Add((6, PortalDest));
            fields.Add((8, new DbusSignature("oa{sava{ss}}sa{sv}")));
        }));
        Log.Write($"GlobalShortcuts: bound {Shortcuts.Length} shortcuts (assign keys in KDE System Settings > Shortcuts)");
    }

    private void DispatchShortcut(string shortcutId)
    {
        switch (shortcutId)
        {
            case "play-pause":
                _player.TogglePause();
                break;
            case "next-track":
                Ui.Fire(() => _player.NextAsync());
                break;
            case "previous-track":
                Ui.Fire(() => _player.PreviousAsync());
                break;
            case "volume-up":
                _player.Volume = Math.Clamp(_player.Volume + 5, 0, 100);
                break;
            case "volume-down":
                _player.Volume = Math.Clamp(_player.Volume - 5, 0, 100);
                break;
            default:
                Log.Write("GlobalShortcuts: unknown shortcut " + shortcutId);
                break;
        }
    }

    private async Task<ParsedMessage> CallAsync(Socket socket, SocketReader reader, string destination,
        string path, string iface, string member, string signature, byte[] body, CancellationToken ct)
    {
        var message = DbusWire.BuildMessage(1, NextSerial(), body, fields =>
        {
            fields.Add((1, new DbusPath(path)));
            fields.Add((2, iface));
            fields.Add((3, member));
            fields.Add((6, destination));
            if (signature.Length > 0) fields.Add((8, new DbusSignature(signature)));
        });
        await SendRawAsync(socket, message, ct);

        while (true)
        {
            var reply = await reader.ReadMessageAsync(ct)
                        ?? throw new InvalidOperationException("Bus closed during call");
            if (reply.Type is 2 or 3) return reply;
            // Ignore unrelated signals while waiting for our reply.
        }
    }

    private uint NextSerial()
    {
        lock (_writeGate) return _serial++;
    }

    private async Task SendRawAsync(Socket socket, byte[] data, CancellationToken ct)
    {
        var sent = 0;
        while (sent < data.Length)
            sent += await socket.SendAsync(data.AsMemory(sent), SocketFlags.None, ct);
    }

    private void SendMessage(byte[] message)
    {
        lock (_writeGate)
        {
            var socket = _socket;
            if (!_connected || socket is null) return;
            try
            {
                var sent = 0;
                while (sent < message.Length)
                    sent += socket.Send(message.AsSpan(sent));
            }
            catch (Exception e)
            {
                Log.Write("GlobalShortcuts send failed: " + e.Message);
                try { socket.Dispose(); } catch { }
            }
        }
    }

    // Shutdown (not Dispose) so a pending read completes cleanly with EOF; the connection
    // loop's finally block disposes the socket.
    private void CloseSocket()
    {
        try { _socket?.Shutdown(SocketShutdown.Both); } catch { }
    }

    public void Dispose()
    {
        try { _cts?.Cancel(); } catch { }
        CloseSocket();
        _connected = false;
        _socket = null;
    }
}
