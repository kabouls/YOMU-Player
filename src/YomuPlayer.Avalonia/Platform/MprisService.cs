using Avalonia.Threading;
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
        await socket.ConnectAsync(DbusWire.UnixEndPoint(address), ct);
        var reader = new SocketReader(socket);

        // AUTH EXTERNAL <hex(uid)>
        var uid = DbusWire.GetUid().ToString();
        await SendRawAsync(socket, Encoding.ASCII.GetBytes("\0AUTH EXTERNAL " + DbusWire.ToHex(Encoding.ASCII.GetBytes(uid)) + "\r\n"), ct);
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

    private async Task<ParsedMessage> CallAsync(Socket socket, SocketReader reader, string destination,
        string path, string iface, string member, string signature, byte[] body, CancellationToken ct)
    {
        var message = DbusWire.BuildMessage(type: 1, serial: NextSerial(), body: body, fields =>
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

        var message = DbusWire.BuildMessage(type: 4, serial: NextSerial(), body: body.ToArray(), fields =>
        {
            fields.Add((1, new DbusPath(RootPath)));
            fields.Add((2, PropertiesInterface));
            fields.Add((3, "PropertiesChanged"));
            fields.Add((8, new DbusSignature("sa{sv}as")));
        });
        SendMessage(message);
    }

    private void SendSeeked(long positionMicros)
    {
        var body = new MsgBuilder();
        body.WriteInt64(positionMicros);
        var message = DbusWire.BuildMessage(type: 4, serial: NextSerial(), body: body.ToArray(), fields =>
        {
            fields.Add((1, new DbusPath(RootPath)));
            fields.Add((2, PlayerInterface));
            fields.Add((3, "Seeked"));
            fields.Add((8, new DbusSignature("x")));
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

    private Dictionary<string, object> MetadataOf(Track? track)
    {
        var meta = new Dictionary<string, object>();
        if (track is null) return meta;

        meta["mpris:trackid"] = new DbusPath(TrackObjectPath(track));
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
            SendMessage(DbusWire.BuildMessage(2, NextSerial(), body, fields =>
            {
                fields.Add((6, message.Sender ?? ""));
                if (signature.Length > 0) fields.Add((8, new DbusSignature(signature)));
                fields.Add((5, message.Serial));
            }, flags: 1));

        void ReplyError(string errorName, string errorMessage)
        {
            if (noReply) return;
            var body = new MsgBuilder();
            body.WriteString(errorMessage);
            SendMessage(DbusWire.BuildMessage(3, NextSerial(), body.ToArray(), fields =>
            {
                fields.Add((4, errorName));
                fields.Add((5, message.Serial));
                fields.Add((6, message.Sender ?? ""));
                fields.Add((8, new DbusSignature("s")));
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
}
