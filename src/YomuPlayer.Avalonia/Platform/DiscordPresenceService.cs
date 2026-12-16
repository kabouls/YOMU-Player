using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

// Discord Rich Presence over the local Discord IPC socket (no SDK dependency): handshake,
// SET_ACTIVITY updates on track/state changes. Requires Discord running and a Client ID
// from the user's own Discord application (Profile > Integrations).
public sealed class DiscordPresenceService : IDisposable
{
    private readonly PlayerService _player;
    private readonly object _gate = new();
    private Socket? _socket;
    private CancellationTokenSource? _cts;
    private bool _ready;
    private bool _loggedMissing;
    private DateTime _nextConnectAt = DateTime.MinValue;

    public DiscordPresenceService(PlayerService player)
    {
        _player = player;
        _player.TrackChanged += OnTrackChanged;
        _player.StateChanged += UpdatePresence;
        _cts = new CancellationTokenSource();
        _ = ConnectionLoopAsync(_cts.Token);
    }

    private bool Enabled =>
        AppSettings.Current.DiscordEnabled && !string.IsNullOrWhiteSpace(AppSettings.Current.DiscordClientId);

    private async Task ConnectionLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            if (!Enabled)
            {
                await DelaySafe(2000, ct);
                continue;
            }

            if (DateTime.UtcNow < _nextConnectAt)
            {
                await DelaySafe(1000, ct);
                continue;
            }

            try
            {
                await ConnectAndRunAsync(ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception e)
            {
                Log.Write("Discord presence: " + e.Message);
            }
            finally
            {
                lock (_gate)
                {
                    _ready = false;
                    try { _socket?.Dispose(); } catch { }
                    _socket = null;
                }
                _nextConnectAt = DateTime.UtcNow.AddSeconds(20);
            }
        }
    }

    private async Task ConnectAndRunAsync(CancellationToken ct)
    {
        var path = FindSocketPath();
        if (path is null)
        {
            if (!_loggedMissing)
            {
                _loggedMissing = true;
                Log.Write("Discord presence: IPC socket not found (is Discord running?)");
            }
            _nextConnectAt = DateTime.UtcNow.AddSeconds(60);
            return;
        }
        _loggedMissing = false;

        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        await socket.ConnectAsync(new UnixDomainSocketEndPoint(path), ct);
        lock (_gate) _socket = socket;

        var handshake = new JsonObject
        {
            ["v"] = 1,
            ["client_id"] = AppSettings.Current.DiscordClientId
        };
        await SendFrameAsync(socket, 0, handshake.ToJsonString(), ct);

        var buffer = new byte[64 * 1024];
        while (!ct.IsCancellationRequested)
        {
            var header = await ReadExactAsync(socket, buffer, 8, ct);
            if (header is null) break;
            var opcode = BitConverter.ToInt32(header, 0);
            var length = BitConverter.ToInt32(header, 4);
            if (length < 0 || length > buffer.Length) break;
            var payload = await ReadExactAsync(socket, buffer, length, ct);
            if (payload is null) break;

            if (opcode == 1 && !_ready)
            {
                _ready = true;
                Log.Write("Discord presence: connected");
                await SendActivityAsync(socket, ct);
            }
            else if (opcode == 3) // PING -> PONG with the same payload
            {
                await SendRawFrameAsync(socket, 4, payload, ct);
            }
            else if (opcode == 2) // CLOSE
            {
                break;
            }
        }
    }

    private static string? FindSocketPath()
    {
        var runtime = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        for (var i = 0; i < 10; i++)
        {
            if (!string.IsNullOrWhiteSpace(runtime))
            {
                var candidate = Path.Combine(runtime, $"discord-ipc-{i}");
                if (File.Exists(candidate)) return candidate;
            }
            var fallback = Path.Combine(Path.GetTempPath(), $"discord-ipc-{i}");
            if (File.Exists(fallback)) return fallback;
        }
        return null;
    }

    private void OnTrackChanged(Track? _) => UpdatePresence();

    private void UpdatePresence()
    {
        if (!Enabled) return;
        var socket = _socket;
        if (!_ready || socket is null) return;
        _ = SendActivityAsync(socket, CancellationToken.None);
    }

    private async Task SendActivityAsync(Socket socket, CancellationToken ct)
    {
        try
        {
            var track = _player.Queue.Current;
            JsonNode? activity = null;
            if (track is not null)
            {
                var assets = new JsonObject();
                if (!string.IsNullOrWhiteSpace(track.ThumbnailUrl))
                    assets["large_image"] = track.ThumbnailUrl;
                assets["large_text"] = !string.IsNullOrWhiteSpace(track.Album) ? track.Album : track.Title;
                assets["small_text"] = "YOMU Player";

                activity = new JsonObject
                {
                    ["details"] = track.Title,
                    ["state"] = track.ArtistLine,
                    ["type"] = 2, // Listening
                    ["instance"] = true,
                    ["assets"] = assets,
                    ["buttons"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["label"] = "Listen on YouTube Music",
                            ["url"] = "https://music.youtube.com/watch?v=" + track.VideoId
                        }
                    }
                };

                if (_player.IsPlaying)
                {
                    var startMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                                  - (long)_player.Position.TotalMilliseconds;
                    activity["timestamps"] = new JsonObject { ["start"] = startMs };
                }
            }

            var payload = new JsonObject
            {
                ["cmd"] = "SET_ACTIVITY",
                ["args"] = new JsonObject
                {
                    ["pid"] = Environment.ProcessId,
                    ["activity"] = activity
                },
                ["nonce"] = Guid.NewGuid().ToString("N")
            };
            await SendFrameAsync(socket, 1, payload.ToJsonString(), ct);
        }
        catch (Exception e)
        {
            Log.Write("Discord presence update failed: " + e.Message);
            try { socket.Dispose(); } catch { }
        }
    }

    private async Task SendFrameAsync(Socket socket, int opcode, string json, CancellationToken ct)
    {
        var payload = Encoding.UTF8.GetBytes(json);
        await SendRawFrameAsync(socket, opcode, payload, ct);
    }

    private static async Task SendRawFrameAsync(Socket socket, int opcode, byte[] payload, CancellationToken ct)
    {
        var header = new byte[8];
        BitConverter.GetBytes(opcode).CopyTo(header, 0);
        BitConverter.GetBytes(payload.Length).CopyTo(header, 4);
        var sent = 0;
        while (sent < header.Length)
            sent += await socket.SendAsync(header.AsMemory(sent), SocketFlags.None, ct);
        sent = 0;
        while (sent < payload.Length)
            sent += await socket.SendAsync(payload.AsMemory(sent), SocketFlags.None, ct);
    }

    private static async Task<byte[]?> ReadExactAsync(Socket socket, byte[] scratch, int count, CancellationToken ct)
    {
        var result = new byte[count];
        var offset = 0;
        while (offset < count)
        {
            var read = await socket.ReceiveAsync(result.AsMemory(offset), SocketFlags.None, ct);
            if (read == 0) return null;
            offset += read;
        }
        return result;
    }

    private static async Task DelaySafe(int milliseconds, CancellationToken ct)
    {
        try { await Task.Delay(milliseconds, ct); }
        catch (OperationCanceledException) { }
    }

    public void Dispose()
    {
        _player.TrackChanged -= OnTrackChanged;
        _player.StateChanged -= UpdatePresence;
        try { _cts?.Cancel(); } catch { }
        lock (_gate)
        {
            try { _socket?.Dispose(); } catch { }
            _socket = null;
        }
    }
}
