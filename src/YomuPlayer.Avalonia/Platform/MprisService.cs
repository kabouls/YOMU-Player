using Avalonia.Threading;
using System.Net;
using System.Net.Sockets;
using System.Text;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

// MPRIS (Media Player Remote Interfacing Specification) over the session D-Bus bus:
// this is how KDE Plasma's media widget, lock screen and hardware media keys talk to the player,
// replacing Windows SMTC.
//
// Implemented as a small self-contained D-Bus client (AUTH EXTERNAL + HELLO + RequestName +
// framed little-endian messages) instead of Tmds.DBus.Protocol: that library's pooled
// MessageWriters silently truncate dictionary writes in this process (verified on the wire:
// signal bodies end after the first string), while the same code works in isolation. Owning the
// framing here makes encoding deterministic and cheap - no external dependency at runtime.
public sealed class MprisService : IDisposable
{
    private const string RootPath = "/org/mpris/MediaPlayer2";
    private const string RootInterface = "org.mpris.MediaPlayer2";
    private const string PlayerInterface = "org.mpris.MediaPlayer2.Player";
    private const string PropertiesInterface = "org.freedesktop.DBus.Properties";

    private static string BusName => AppPaths.IsNightly
        ? "org.mpris.MediaPlayer2.YOMUPlayerNightly"
        : "org.mpris.MediaPlayer2.YOMUPlayer";

    private readonly PlayerService _player;
    private readonly object _writeGate = new();
    private Socket? _socket;
    private uint _serial = 1;
    private CancellationTokenSource? _cts;
    private volatile bool _connected;

    private string? _lastStatus;
    private string? _lastTrackId;
    private bool? _lastShuffle;
    private string? _lastLoop;
    private double? _lastVolume;

    public MprisService(PlayerService player)
    {
        _player = player;
        _player.TrackChanged += OnTrackChanged;
        _player.Queue.Changed += OnQueueChanged;
        _player.VolumeChanged += OnVolumeChanged;
        _cts = new CancellationTokenSource();
        _ = ConnectionLoopAsync(_cts.Token);
    }

    // ---- connection lifecycle ----

    private async Task ConnectionLoopAsync(CancellationToken ct)
    {
        var address = Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS");
        if (string.IsNullOrWhiteSpace(address))
        {
            Log.Write("MPRIS: no session bus, media keys/widget unavailable");
            return;
        }

        while (!ct.IsCancellationRequested)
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
                Log.Write("MPRIS connection ended: " + e.Message);
            }
            finally
            {
                _connected = false;
                try { _socket?.Dispose(); } catch { }
                _socket = null;
            }

            try { await Task.Delay(2000, ct); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task ConnectAndRunAsync(string address, CancellationToken ct)
    {
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        _socket = socket;
        await socket.ConnectAsync(UnixEndPoint(address), ct);
        var reader = new SocketReader(socket);

        // AUTH EXTERNAL <hex(uid)>
        var uid = GetUid().ToString();
        await SendRawAsync(socket, Encoding.ASCII.GetBytes("\0AUTH EXTERNAL " + ToHex(Encoding.ASCII.GetBytes(uid)) + "\r\n"), ct);
        var authReply = await reader.ReadLineAsync(ct);
        if (!authReply.StartsWith("OK ", StringComparison.Ordinal))
            throw new InvalidOperationException("D-Bus authentication failed: " + authReply);
        await SendRawAsync(socket, Encoding.ASCII.GetBytes("BEGIN\r\n"), ct);

        // HELLO
        var helloReply = await CallAsync(socket, reader, "org.freedesktop.DBus", "/org/freedesktop/DBus",
            "org.freedesktop.DBus", "Hello", signature: "", body: new byte[0], ct);
        _ = ReadBodyString(helloReply);

        // RequestName (DO_NOT_QUEUE = 4)
        var nameBody = new MsgBuilder();
        nameBody.WriteString(BusName);
        nameBody.WriteUInt32(4);
        var nameReply = await CallAsync(socket, reader, "org.freedesktop.DBus", "/org/freedesktop/DBus",
            "org.freedesktop.DBus", "RequestName", "su", nameBody.ToArray(), ct);
        var nameResult = ReadBodyUInt32(nameReply);
        if (nameResult != 1)
            throw new InvalidOperationException($"Could not own {BusName} (reply {nameResult})");

        lock (_writeGate)
        {
            _connected = true;
            _lastStatus = _lastTrackId = _lastLoop = null;
            _lastShuffle = null;
            _lastVolume = null;
        }
        Log.Write("MPRIS: registered as " + BusName);
        Sync();

        // Read loop: dispatch method calls sequentially on this thread.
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
                Log.Write("MPRIS handle failed: " + e.Message);
            }
        }
    }

    private static EndPoint UnixEndPoint(string address)
    {
        // Forms: unix:path=/run/user/1000/bus | unix:abstract=/tmp/dbus-XXX,guid=...
        // (commas/semicolons inside values are %-escaped by the daemon)
        var first = address.Split(';')[0];
        var eq = first.IndexOf('=');
        var raw = eq >= 0 ? first[(eq + 1)..] : first;
        var end = raw.IndexOf(',');
        var value = (end >= 0 ? raw[..end] : raw)
            .Replace("%2C", ",", StringComparison.OrdinalIgnoreCase)
            .Replace("%3D", "=", StringComparison.OrdinalIgnoreCase);
        return first.StartsWith("unix:abstract=", StringComparison.Ordinal)
            ? new UnixDomainSocketEndPoint("\0" + value)
            : new UnixDomainSocketEndPoint(value);
    }

    private static string ToHex(byte[] bytes)
    {
        var sb = new StringBuilder(bytes.Length * 2);
        foreach (var b in bytes) sb.Append(b.ToString("x2"));
        return sb.ToString();
    }

    [System.Runtime.InteropServices.DllImport("libc.so.6", EntryPoint = "getuid")]
    private static extern uint GetUid();

    private async Task<ParsedMessage> CallAsync(Socket socket, SocketReader reader, string destination,
        string path, string iface, string member, string signature, byte[] body, CancellationToken ct)
    {
        var message = BuildMessage(type: 1, serial: NextSerial(), body: body, fields =>
        {
            fields.Add((1, new MprisPath(path)));
            fields.Add((2, iface));
            fields.Add((3, member));
            fields.Add((6, destination));
            if (signature.Length > 0) fields.Add((8, new MprisSignature(signature)));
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
                Log.Write("MPRIS send failed: " + e.Message);
                try { socket.Dispose(); } catch { }
            }
        }
    }

    // ---- player state / Sync ----

    public void Sync()
    {
        lock (_writeGate)
        {
            SyncLocked();
        }
    }

    private void SyncLocked()
    {
        if (!_connected) return;

        var status = _player.Queue.Current is null ? "Stopped" : _player.IsPlaying ? "Playing" : "Paused";
        var track = _player.Queue.Current;
        var trackId = TrackObjectPath(track);
        var shuffle = _player.Queue.Shuffle;
        var loop = LoopStatusOf(_player.Queue.Repeat);
        var volume = Math.Clamp(_player.Volume / 100.0, 0, 1);

        var changed = new Dictionary<string, object>();
        if (status != _lastStatus) changed["PlaybackStatus"] = status;
        if (trackId != _lastTrackId)
        {
            changed["Metadata"] = MetadataOf(track);
            if (status != _lastStatus && !changed.ContainsKey("PlaybackStatus"))
                changed["PlaybackStatus"] = status;
        }
        if (shuffle != _lastShuffle) changed["Shuffle"] = shuffle;
        if (loop != _lastLoop) changed["LoopStatus"] = loop;
        if (_lastVolume is null || Math.Abs(volume - _lastVolume.Value) > 0.001)
            changed["Volume"] = volume;

        _lastStatus = status;
        _lastTrackId = trackId;
        _lastShuffle = shuffle;
        _lastLoop = loop;
        _lastVolume = volume;

        if (changed.Count > 0)
            SendPropertiesChanged(PlayerInterface, changed);
    }

    private void OnTrackChanged(Track? _) => PostSync();
    private void OnQueueChanged() => PostSync();
    private void OnVolumeChanged(int _) => PostSync();

    private void PostSync()
    {
        if (Dispatcher.UIThread.CheckAccess()) Sync();
        else Dispatcher.UIThread.Post(Sync);
    }

    private void SendPropertiesChanged(string iface, IReadOnlyDictionary<string, object> changed)
    {
        var body = new MsgBuilder();
        body.WriteString(iface);
        body.WriteDict(changed);
        body.WriteStringArray(Array.Empty<string>());

        var message = BuildMessage(type: 4, serial: NextSerial(), body: body.ToArray(), fields =>
        {
            fields.Add((1, new MprisPath(RootPath)));
            fields.Add((2, PropertiesInterface));
            fields.Add((3, "PropertiesChanged"));
            fields.Add((8, new MprisSignature("sa{sv}as")));
        });
        SendMessage(message);
    }

    private void SendSeeked(long positionMicros)
    {
        var body = new MsgBuilder();
        body.WriteInt64(positionMicros);
        var message = BuildMessage(type: 4, serial: NextSerial(), body: body.ToArray(), fields =>
        {
            fields.Add((1, new MprisPath(RootPath)));
            fields.Add((2, PlayerInterface));
            fields.Add((3, "Seeked"));
            fields.Add((8, new MprisSignature("x")));
        });
        SendMessage(message);
    }

    // ---- property values ----

    private static string LoopStatusOf(RepeatMode repeat) => repeat switch
    {
        RepeatMode.All => "Playlist",
        RepeatMode.One => "Track",
        _ => "None"
    };

    private static string TrackObjectPath(Track? track)
    {
        if (track is null) return "/org/mpris/MediaPlayer2/TrackList/NoTrack";
        var id = new string(track.VideoId.Where(c => char.IsLetterOrDigit(c) || c is '_' or '-').ToArray());
        return string.IsNullOrEmpty(id)
            ? "/org/mpris/MediaPlayer2/TrackList/NoTrack"
            : "/org/mpris/MediaPlayer2/Track/" + id;
        }

    private sealed record MprisPath(string Value);

    // Header SIGNATURE fields must be encoded as D-Bus signature type 'g', not string 's' -
    // the daemon silently drops messages whose header signature field has the wrong type.
    private sealed record MprisSignature(string Value);

    private Dictionary<string, object> MetadataOf(Track? track)
    {
        var meta = new Dictionary<string, object>();
        if (track is null) return meta;

        meta["mpris:trackid"] = new MprisPath(TrackObjectPath(track));
        meta["xesam:title"] = track.Title;
        meta["xesam:artist"] = track.Artists.Select(a => a.Name).ToArray();
        if (!string.IsNullOrWhiteSpace(track.Album)) meta["xesam:album"] = track.Album;
        meta["xesam:url"] = "https://music.youtube.com/watch?v=" + track.VideoId;
        if (track.Duration is { } d && d > TimeSpan.Zero)
            meta["mpris:length"] = (long)d.TotalMilliseconds * 1000;
        if (!string.IsNullOrWhiteSpace(track.ThumbnailUrl))
            meta["mpris:artUrl"] = track.ThumbnailUrl;
        return meta;
    }

    private Dictionary<string, object> RootProperties() => new()
    {
        ["CanQuit"] = true,
        ["CanRaise"] = true,
        ["HasTrackList"] = false,
        ["Identity"] = AppPaths.ProductName,
        ["SupportedUriSchemes"] = new[] { "https" },
        ["SupportedMimeTypes"] = Array.Empty<string>()
    };

    private Dictionary<string, object> PlayerProperties()
    {
        var track = _player.Queue.Current;
        var positionMicros = (long)_player.Position.TotalMilliseconds * 1000;
        return new Dictionary<string, object>
        {
            ["PlaybackStatus"] = track is null ? "Stopped" : _player.IsPlaying ? "Playing" : "Paused",
            ["LoopStatus"] = LoopStatusOf(_player.Queue.Repeat),
            ["Rate"] = 1.0,
            ["Shuffle"] = _player.Queue.Shuffle,
            ["Metadata"] = MetadataOf(track),
            ["Volume"] = Math.Clamp(_player.Volume / 100.0, 0, 1),
            ["Position"] = positionMicros,
            ["MinimumRate"] = 1.0,
            ["MaximumRate"] = 1.0,
            ["CanGoNext"] = true,
            ["CanGoPrevious"] = true,
            ["CanPlay"] = true,
            ["CanPause"] = true,
            ["CanSeek"] = true,
            ["CanControl"] = true
        };
    }

    private bool TryGetProperty(string iface, string name, out object? value)
    {
        value = null;
        Dictionary<string, object> props;
        if (string.Equals(iface, RootInterface, StringComparison.Ordinal)) props = RootProperties();
        else if (string.Equals(iface, PlayerInterface, StringComparison.Ordinal)) props = PlayerProperties();
        else return false;
        return props.TryGetValue(name, out value);
    }

    private Dictionary<string, object> GetAllProperties(string iface)
    {
        if (string.Equals(iface, RootInterface, StringComparison.Ordinal)) return RootProperties();
        if (string.Equals(iface, PlayerInterface, StringComparison.Ordinal)) return PlayerProperties();
        if (string.IsNullOrEmpty(iface))
        {
            var all = RootProperties();
            foreach (var (k, v) in PlayerProperties()) all[k] = v;
            return all;
        }
        return new Dictionary<string, object>();
    }

    private bool TrySetProperty(string iface, string name, object? value)
    {
        if (!string.Equals(iface, PlayerInterface, StringComparison.Ordinal)) return false;

        switch (name)
        {
            case "LoopStatus" when value is string loop:
                _player.Queue.Repeat = loop switch
                {
                    "Playlist" => RepeatMode.All,
                    "Track" => RepeatMode.One,
                    _ => RepeatMode.Off
                };
                PostSync();
                return true;
            case "Shuffle" when value is bool shuffle:
                _player.Queue.Shuffle = shuffle;
                PostSync();
                return true;
            case "Volume" when value is double volume:
                _player.Volume = (int)Math.Round(Math.Clamp(volume, 0, 1) * 100);
                PostSync();
                return true;
            default:
                return false;
        }
    }

    // ---- incoming message dispatch (read-loop thread; writes are serialized by _writeGate in SendMessage) ----

    private void HandleMessage(ParsedMessage message)
    {
        if (message.Type != 1) return; // only method calls are addressed to us
        var iface = message.Interface ?? "";
        var member = message.Member ?? "";
        var noReply = (message.Flags & 0x01) != 0;

        void Reply(byte[] body, string signature) =>
            SendMessage(BuildMessage(2, NextSerial(), body, fields =>
            {
                fields.Add((6, message.Sender ?? ""));
                if (signature.Length > 0) fields.Add((8, new MprisSignature(signature)));
                fields.Add((5, message.Serial));
            }, flags: 1));

        void ReplyError(string errorName, string errorMessage)
        {
            if (noReply) return;
            var body = new MsgBuilder();
            body.WriteString(errorMessage);
            SendMessage(BuildMessage(3, NextSerial(), body.ToArray(), fields =>
            {
                fields.Add((4, errorName));
                fields.Add((5, message.Serial));
                fields.Add((6, message.Sender ?? ""));
                fields.Add((8, new MprisSignature("s")));
            }));
        }

        void ReplyEmpty() { if (!noReply) Reply(Array.Empty<byte>(), ""); }
        void ReplyString(string value)
        {
            if (noReply) return;
            var body = new MsgBuilder();
            body.WriteString(value);
            Reply(body.ToArray(), "s");
        }

        try
        {
            if (iface == "org.freedesktop.DBus.Peer")
            {
                switch (member)
                {
                    case "Ping": ReplyEmpty(); return;
                    case "GetMachineID": ReplyString(ReadMachineId()); return;
                }
            }

            if (iface == PropertiesInterface || (iface.Length == 0 && member is "Get" or "GetAll" or "Set"))
            {
                HandleProperties(message, member, Reply, ReplyError, ReplyEmpty);
                return;
            }

            if (iface == RootInterface)
            {
                switch (member)
                {
                    case "Raise":
                        Dispatcher.UIThread.Post(() =>
                        {
                            if (MainWindowInstance.Current is { } window)
                            {
                                window.WindowState = global::Avalonia.Controls.WindowState.Normal;
                                window.Activate();
                            }
                        });
                        ReplyEmpty();
                        return;
                    case "Quit":
                        Dispatcher.UIThread.Post(() =>
                        {
                            if (MainWindowInstance.Current is { } window)
                                window.Close();
                        });
                        ReplyEmpty();
                        return;
                }
            }

            if (iface == PlayerInterface)
            {
                HandlePlayerMethod(message, member, Reply, ReplyError, ReplyEmpty);
                return;
            }

            if (message.IsIntrospect)
            {
                ReplyString(IntrospectionXml);
                return;
            }

            ReplyError("org.freedesktop.DBus.Error.UnknownMethod", $"No such method {iface}.{member}");
        }
        catch (Exception e)
        {
            Log.Write("MPRIS method failed: " + e.Message);
            try { ReplyError("org.freedesktop.DBus.Error.Failed", e.Message); } catch { }
        }
    }

    private void HandleProperties(ParsedMessage message, string member,
        Action<byte[], string> reply, Action<string, string> replyError, Action replyEmpty)
    {
        var reader = new MsgReader(message.Body);
        switch (member)
        {
            case "Get":
            {
                var iface = reader.ReadString();
                var name = reader.ReadString();
                if (!TryGetProperty(iface, name, out var value))
                {
                    replyError("org.freedesktop.DBus.Error.UnknownProperty", name);
                    return;
                }
                var body = new MsgBuilder();
                body.WriteVariant(value);
                reply(body.ToArray(), "v");
                return;
            }
            case "GetAll":
            {
                var iface = "";
                try { iface = reader.ReadString(); } catch { }
                var body = new MsgBuilder();
                body.WriteDict(GetAllProperties(iface));
                reply(body.ToArray(), "a{sv}");
                return;
            }
            case "Set":
            {
                var iface = reader.ReadString();
                var name = reader.ReadString();
                object? value = null;
                try { value = reader.ReadVariant(); } catch { }
                if (!TrySetProperty(iface, name, value))
                {
                    replyError("org.freedesktop.DBus.Error.PropertyReadOnly", name);
                    return;
                }
                replyEmpty();
                return;
            }
            default:
                replyError("org.freedesktop.DBus.Error.UnknownMethod", member);
                return;
        }
    }

    private void HandlePlayerMethod(ParsedMessage message, string member,
        Action<byte[], string> reply, Action<string, string> replyError, Action replyEmpty)
    {
        var player = _player;
        var noReply = (message.Flags & 0x01) != 0;
        var reader = new MsgReader(message.Body);

        switch (member)
        {
            case "Next":
                Ui.Fire(() => player.NextAsync());
                break;
            case "Previous":
                Ui.Fire(() => player.PreviousAsync());
                break;
            case "Pause":
                if (player.IsPlaying) player.TogglePause();
                break;
            case "Play":
                if (!player.IsPlaying) player.TogglePause();
                break;
            case "PlayPause":
                player.TogglePause();
                break;
            case "Stop":
                if (player.IsPlaying) player.TogglePause();
                break;
            case "Seek":
            {
                var offsetMicros = reader.ReadInt64();
                player.SeekRelative(TimeSpan.FromTicks(TimeSpan.TicksPerMillisecond * (offsetMicros / 1000)));
                SendSeeked((long)player.Position.TotalMilliseconds * 1000);
                break;
            }
            case "SetPosition":
            {
                _ = reader.ReadString();
                var positionMicros = reader.ReadInt64();
                player.Seek(TimeSpan.FromMilliseconds(positionMicros / 1000.0));
                SendSeeked(positionMicros);
                break;
            }
            case "OpenUri":
            {
                var uri = reader.ReadString();
                if (!string.IsNullOrWhiteSpace(uri))
                    Ui.Fire(() => AppServices.OpenLinkAsync(uri, confirm: false));
                break;
            }
            default:
                replyError("org.freedesktop.DBus.Error.UnknownMethod", member);
                return;
        }

        if (!noReply) replyEmpty();
        PostSync();
    }

    private static string ReadMachineId()
    {
        try
        {
            foreach (var path in new[] { "/etc/machine-id", "/var/lib/dbus/machine-id" })
                if (File.Exists(path))
                {
                    var id = File.ReadAllText(path).Trim();
                    if (id.Length > 0) return id;
                }
        }
        catch { }
        return "yomuplayer0000000000000000000000";
    }

    private const string IntrospectionXml = """
        <!DOCTYPE node PUBLIC "-//freedesktop//DTD D-BUS Object Introspection 1.0//EN" "http://www.freedesktop.org/standards/dbus/1.0/introspect.dtd">
        <node>
          <interface name="org.mpris.MediaPlayer2">
            <method name="Raise"/>
            <method name="Quit"/>
            <property name="CanQuit" type="b" access="read"/>
            <property name="CanRaise" type="b" access="read"/>
            <property name="HasTrackList" type="b" access="read"/>
            <property name="Identity" type="s" access="read"/>
            <property name="DesktopEntry" type="s" access="read"/>
            <property name="SupportedUriSchemes" type="as" access="read"/>
            <property name="SupportedMimeTypes" type="as" access="read"/>
          </interface>
          <interface name="org.mpris.MediaPlayer2.Player">
            <method name="Next"/>
            <method name="Previous"/>
            <method name="Pause"/>
            <method name="PlayPause"/>
            <method name="Stop"/>
            <method name="Play"/>
            <method name="Seek"><arg name="Offset" type="x" direction="in"/></method>
            <method name="SetPosition"><arg name="TrackId" type="o" direction="in"/><arg name="Position" type="x" direction="in"/></method>
            <method name="OpenUri"><arg name="Uri" type="s" direction="in"/></method>
            <signal name="Seeked"><arg name="Position" type="x"/></signal>
            <property name="PlaybackStatus" type="s" access="read"/>
            <property name="LoopStatus" type="s" access="readwrite"/>
            <property name="Rate" type="d" access="read"/>
            <property name="Shuffle" type="b" access="readwrite"/>
            <property name="Metadata" type="a{sv}" access="read"/>
            <property name="Volume" type="d" access="readwrite"/>
            <property name="Position" type="x" access="read"/>
            <property name="MinimumRate" type="d" access="read"/>
            <property name="MaximumRate" type="d" access="read"/>
            <property name="CanGoNext" type="b" access="read"/>
            <property name="CanGoPrevious" type="b" access="read"/>
            <property name="CanPlay" type="b" access="read"/>
            <property name="CanPause" type="b" access="read"/>
            <property name="CanSeek" type="b" access="read"/>
            <property name="CanControl" type="b" access="read"/>
          </interface>
          <interface name="org.freedesktop.DBus.Properties">
            <method name="Get"><arg name="Interface" type="s" direction="in"/><arg name="Property" type="s" direction="in"/><arg name="Value" type="v" direction="out"/></method>
            <method name="GetAll"><arg name="Interface" type="s" direction="in"/><arg name="Properties" type="a{sv}" direction="out"/></method>
            <method name="Set"><arg name="Interface" type="s" direction="in"/><arg name="Property" type="s" direction="in"/><arg name="Value" type="v" direction="in"/></method>
            <signal name="PropertiesChanged"><arg name="Interface" type="s"/><arg name="ChangedProperties" type="a{sv}"/><arg name="InvalidatedProperties" type="as"/></signal>
          </interface>
          <interface name="org.freedesktop.DBus.Introspectable">
            <method name="Introspect"><arg name="xml_data" type="s" direction="out"/></method>
          </interface>
          <interface name="org.freedesktop.DBus.Peer">
            <method name="Ping"/>
            <method name="GetMachineID"><arg name="machine_uuid" type="s" direction="out"/></method>
          </interface>
        </node>
        """;

    public void Dispose()
    {
        _player.TrackChanged -= OnTrackChanged;
        _player.Queue.Changed -= OnQueueChanged;
        _player.VolumeChanged -= OnVolumeChanged;
        try { _cts?.Cancel(); } catch { }
        try { _socket?.Dispose(); } catch { }
        _connected = false;
        _socket = null;
    }

    // ---- wire format ----

    private sealed record ParsedMessage(
        byte Type, byte Flags, uint Serial, string? Path, string? Interface, string? Member,
        string? Sender, string? Signature, bool IsIntrospect, byte[] Body);

    private static byte[] BuildMessage(byte type, uint serial, byte[] body,
        Action<List<(byte Code, object Value)>> buildFields, byte flags = 0)
    {
        var fields = new List<(byte Code, object Value)>();
        buildFields(fields);

        var headerFields = new MsgBuilder();
        foreach (var (code, value) in fields)
        {
            // Header fields are structs: each one starts at an 8-byte boundary.
            headerFields.Align(8);
            headerFields.WriteByte(code);
            headerFields.WriteVariant(value);
        }
        var headerBytes = headerFields.ToArray();

        var message = new MsgBuilder();
        message.WriteByte((byte)'l');
        message.WriteByte(type);
        message.WriteByte(flags);
        message.WriteByte(1); // protocol version
        message.WriteUInt32((uint)body.Length);
        message.WriteUInt32(serial);
        message.WriteUInt32((uint)headerBytes.Length);
        message.WriteRaw(headerBytes);
        message.Align(8);
        message.WriteRaw(body);
        return message.ToArray();
    }

    private static string? ReadBodyString(ParsedMessage message)
    {
        try { return new MsgReader(message.Body).ReadString(); }
        catch { return null; }
    }

    private static uint ReadBodyUInt32(ParsedMessage message)
    {
        try { return new MsgReader(message.Body).ReadUInt32(); }
        catch { return 0; }
    }

    // Little-endian D-Bus marshaler for the subset of types MPRIS needs.
    private sealed class MsgBuilder
    {
        private readonly List<byte> _bytes = new();

        public byte[] ToArray() => _bytes.ToArray();
        public void Align(int alignment) { while (_bytes.Count % alignment != 0) _bytes.Add(0); }
        public void WriteByte(byte value) => _bytes.Add(value);
        public void WriteRaw(ReadOnlySpan<byte> data) => _bytes.AddRange(data.ToArray());

        public void WriteUInt32(uint value)
        {
            Align(4);
            _bytes.AddRange(BitConverter.GetBytes(value));
        }

        private void WriteUInt32At(int offset, uint value)
        {
            var bytes = BitConverter.GetBytes(value);
            for (var i = 0; i < 4; i++) _bytes[offset + i] = bytes[i];
        }

        public void WriteInt64(long value)
        {
            Align(8);
            _bytes.AddRange(BitConverter.GetBytes(value));
        }

        public void WriteDouble(double value)
        {
            Align(8);
            _bytes.AddRange(BitConverter.GetBytes(value));
        }

        public void WriteBool(bool value) => WriteUInt32(value ? 1u : 0u);

        public void WriteString(string value)
        {
            Align(4);
            var bytes = Encoding.UTF8.GetBytes(value);
            _bytes.AddRange(BitConverter.GetBytes((uint)bytes.Length));
            _bytes.AddRange(bytes);
            _bytes.Add(0);
        }

        public void WriteObjectPath(string value) => WriteString(value);

        // Signature values: 1-byte length + chars + null, alignment 1 (no padding).
        public void WriteSignatureValue(string value)
        {
            var bytes = Encoding.ASCII.GetBytes(value);
            _bytes.Add((byte)bytes.Length);
            _bytes.AddRange(bytes);
            _bytes.Add(0);
        }

        public void WriteStringArray(IReadOnlyList<string> values)
        {
            Align(4);
            var lengthPos = _bytes.Count;
            _bytes.AddRange(new byte[4]);
            var start = _bytes.Count;
            foreach (var value in values) WriteString(value);
            WriteUInt32At(lengthPos, (uint)(_bytes.Count - start));
        }

        public void WriteDict(IReadOnlyDictionary<string, object> dict)
        {
            // libdbus wire format: the array length field is 4-aligned, then padding to the
            // element (struct) alignment follows the length and is NOT counted in the length.
            // (Counting it, or 8-aligning the length field, makes the daemon's validator read
            // past the array end and disconnect the client - verified byte-for-byte vs GIO.)
            Align(4);
            var lengthPos = _bytes.Count;
            _bytes.AddRange(new byte[4]);
            Align(8);
            var start = _bytes.Count;
            foreach (var (key, value) in dict)
            {
                Align(8);
                WriteString(key);
                WriteVariant(value);
            }
            WriteUInt32At(lengthPos, (uint)(_bytes.Count - start));
        }

        public void WriteVariant(object? value)
        {
            var (signature, alignment) = value switch
            {
                null => ("s", 4),
                string => ("s", 4),
                bool => ("b", 4),
                double => ("d", 8),
                long => ("x", 8),
                int => ("i", 4),
                uint => ("u", 4),
                MprisPath => ("o", 4),
                MprisSignature => ("g", 1),
                string[] => ("as", 4),
                Dictionary<string, object> => ("a{sv}", 4),
                _ => ("s", 4)
            };

            // Variant signature (align 1), then padding to the value's alignment, then the value.
            var sigBytes = Encoding.ASCII.GetBytes(signature);
            _bytes.Add((byte)sigBytes.Length);
            _bytes.AddRange(sigBytes);
            _bytes.Add(0);
            Align(alignment);

            switch (value)
            {
                case null: WriteString(""); break;
                case string str: WriteString(str); break;
                case bool b: WriteBool(b); break;
                case double d: WriteDouble(d); break;
                case long l: WriteInt64(l); break;
                case int i: WriteUInt32((uint)i); break;
                case uint u: WriteUInt32(u); break;
                case MprisPath path: WriteObjectPath(path.Value); break;
                case MprisSignature sig: WriteSignatureValue(sig.Value); break;
                case string[] array: WriteStringArray(array); break;
                case Dictionary<string, object> dict: WriteDict(dict); break;
                default: WriteString(value.ToString() ?? ""); break;
            }
        }
    }

    private sealed class MsgReader
    {
        private readonly byte[] _data;
        private int _pos;

        public MsgReader(byte[] data) => _data = data;

        public int Pos { get => _pos; set => _pos = value; }

        private void Align(int alignment)
        {
            while (_pos % alignment != 0 && _pos < _data.Length) _pos++;
        }

        public uint ReadUInt32()
        {
            Align(4);
            var value = BitConverter.ToUInt32(_data, _pos);
            _pos += 4;
            return value;
        }

        public long ReadInt64()
        {
            Align(8);
            var value = BitConverter.ToInt64(_data, _pos);
            _pos += 8;
            return value;
        }

        public string ReadString()
        {
            var length = (int)ReadUInt32();
            var value = Encoding.UTF8.GetString(_data, _pos, length);
            _pos += length + 1;
            return value;
        }

        public object? ReadVariant()
        {
            // Signature: 1-byte length + chars + null (align 1).
            var sigLength = _data[_pos++];
            var signature = Encoding.ASCII.GetString(_data, _pos, sigLength);
            _pos += sigLength + 1;

            return signature switch
            {
                "b" => ReadUInt32() != 0,
                "d" => ReadDouble(),
                "s" or "o" => ReadString(),
                "g" => ReadSignatureValue(),
                "x" => ReadInt64(),
                "u" => ReadUInt32(),
                "i" => (int)ReadUInt32(),
                _ => null
            };
        }

        // Signature values are encoded like strings but with 1-byte length and no alignment.
        private string ReadSignatureValue()
        {
            var length = _data[_pos++];
            var value = Encoding.ASCII.GetString(_data, _pos, length);
            _pos += length + 1;
            return value;
        }

        private double ReadDouble()
        {
            Align(8);
            var value = BitConverter.ToDouble(_data, _pos);
            _pos += 8;
            return value;
        }
    }

    // Buffered socket reader shared by the line-based AUTH phase and framed messages.
    private sealed class SocketReader
    {
        private readonly Socket _socket;
        private readonly Queue<byte[]> _chunks = new();
        private byte[] _current = Array.Empty<byte>();
        private int _currentPos;

        public SocketReader(Socket socket) => _socket = socket;

        private async Task<bool> FillAsync(CancellationToken ct)
        {
            var buffer = new byte[8192];
            var read = await _socket.ReceiveAsync(buffer, SocketFlags.None, ct);
            if (read == 0) return false;
            _chunks.Enqueue(buffer[..read]);
            return true;
        }

        private async Task<int> ReadByteAsync(CancellationToken ct)
        {
            while (_currentPos >= _current.Length)
            {
                if (_chunks.Count > 0)
                {
                    _current = _chunks.Dequeue();
                    _currentPos = 0;
                    continue;
                }
                if (!await FillAsync(ct)) return -1;
            }
            return _current[_currentPos++];
        }

        public async Task<string> ReadLineAsync(CancellationToken ct)
        {
            var bytes = new List<byte>();
            int b;
            while ((b = await ReadByteAsync(ct)) >= 0)
            {
                if (b == '\n') break;
                if (b != '\r') bytes.Add((byte)b);
            }
            return Encoding.ASCII.GetString(bytes.ToArray());
        }

        public async Task<byte[]> ReadExactAsync(int count, CancellationToken ct)
        {
            var result = new byte[count];
            var offset = 0;
            while (offset < count)
            {
                if (_currentPos >= _current.Length)
                {
                    if (_chunks.Count > 0)
                    {
                        _current = _chunks.Dequeue();
                        _currentPos = 0;
                    }
                    else if (!await FillAsync(ct))
                    {
                        break;
                    }
                    continue;
                }
                var take = Math.Min(count - offset, _current.Length - _currentPos);
                Array.Copy(_current, _currentPos, result, offset, take);
                _currentPos += take;
                offset += take;
            }
            return result;
        }

        public async Task<ParsedMessage?> ReadMessageAsync(CancellationToken ct)
        {
            var header = await ReadExactAsync(16, ct);
            if (header.Length < 16) return null;
            if (header[0] is not ((byte)'l' or (byte)'B')) return null; // peer closed the connection

            var bodyLength = BitConverter.ToUInt32(header, 4);
            var headerLength = BitConverter.ToUInt32(header, 12);
            if (bodyLength > 16 * 1024 * 1024 || headerLength > 1024 * 1024)
                throw new InvalidOperationException("Implausible D-Bus message size");

            var fieldsBytes = await ReadExactAsync((int)headerLength, ct);
            var pad = (8 - ((16 + (int)headerLength) % 8)) % 8;
            if (pad > 0) _ = await ReadExactAsync(pad, ct);
            var body = await ReadExactAsync((int)bodyLength, ct);

            string? path = null, iface = null, member = null, sender = null, signature = null;
            var reader = new MsgReader(fieldsBytes);
            var end = fieldsBytes.Length;
            while (reader.Pos < end)
            {
                // Each header field is a struct at an 8-byte boundary (relative to message start;
                // the fields array starts at offset 16, itself 8-aligned, so local offsets match).
                while (reader.Pos % 8 != 0) reader.Pos++;
                if (reader.Pos >= end) break;
                var code = fieldsBytes[reader.Pos++];
                var value = reader.ReadVariant();
                switch (code)
                {
                    case 1: path = value as string; break;
                    case 2: iface = value as string; break;
                    case 3: member = value as string; break;
                    case 6: break; // destination (not needed)
                    case 7: sender = value as string; break;
                    case 8: signature = value as string; break;
                }
            }

            var isIntrospect = iface == "org.freedesktop.DBus.Introspectable" && member == "Introspect";
            return new ParsedMessage(header[1], header[2], BitConverter.ToUInt32(header, 8),
                path, iface, member, sender, signature, isIntrospect, body);
        }
    }
}
