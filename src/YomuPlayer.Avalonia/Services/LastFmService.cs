using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

// Last.fm scrobbling (audioscrobbler 2.0): now-playing on play, scrobble once a play passes
// Last.fm's rule (half the track or 4 minutes, whichever is shorter). Needs the user's own
// API key/secret + browser auth (Profile > Integrations); dormant without them.
public sealed class LastFmService : IDisposable
{
    private static readonly HttpClient Http = CreateHttp();

    private static HttpClient CreateHttp()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("YOMUPlayer/1.3.1");
        return client;
    }

    private string? _currentVideoId;
    private DateTime _startedAtUtc;
    private bool _nowPlayingSent;
    private bool _scrobbled;
    private bool _loggedError;

    private bool Ready =>
        AppSettings.Current.LastFmEnabled
        && !string.IsNullOrWhiteSpace(AppSettings.Current.LastFmSessionKey)
        && !string.IsNullOrWhiteSpace(AppSettings.Current.LastFmApiKey)
        && !string.IsNullOrWhiteSpace(AppSettings.Current.LastFmApiSecret);

    // Drives scrobble bookkeeping from the UI tick (500ms).
    public void Tick(PlayerService player)
    {
        if (!Ready)
        {
            _currentVideoId = null;
            return;
        }

        var track = player.Queue.Current;
        if (track is null)
        {
            _currentVideoId = null;
            return;
        }

        if (track.VideoId != _currentVideoId)
        {
            _currentVideoId = track.VideoId;
            _startedAtUtc = DateTime.UtcNow - player.Position;
            _nowPlayingSent = false;
            _scrobbled = false;
        }

        if (player.IsPlaying && !_nowPlayingSent)
        {
            _nowPlayingSent = true;
            _ = SendNowPlayingAsync(track);
        }

        if (!_scrobbled && player.IsPlaying)
        {
            var duration = player.Duration ?? track.Duration;
            if (duration is { } d && d > TimeSpan.Zero)
            {
                var threshold = TimeSpan.FromSeconds(Math.Min(240, d.TotalSeconds / 2));
                if (player.Position >= threshold)
                {
                    _scrobbled = true;
                    _ = SendScrobbleAsync(track, _startedAtUtc);
                }
            }
        }
    }

    // Browser auth flow: get token, open last.fm consent page, poll for the session key.
    public async Task<string> ConnectAsync(CancellationToken ct = default)
    {
        var settings = AppSettings.Current;
        var apiKey = settings.LastFmApiKey?.Trim() ?? "";
        var secret = settings.LastFmApiSecret?.Trim() ?? "";
        if (apiKey.Length == 0 || secret.Length == 0)
            throw new InvalidOperationException("Enter your Last.fm API key and secret first (last.fm/api/account/create).");

        var tokenNode = await GetJsonAsync(new Dictionary<string, string>
        {
            ["method"] = "auth.gettoken",
            ["api_key"] = apiKey
        }, ct);
        var token = tokenNode?["token"]?.GetValue<string>()
                    ?? throw new InvalidOperationException("Last.fm did not return a token.");

        if (!SingleInstance.OpenExternal($"https://www.last.fm/api/auth/?api_key={apiKey}&token={token}"))
            throw new InvalidOperationException("Could not open a browser for Last.fm authorization.");

        for (var attempt = 0; attempt < 60 && !ct.IsCancellationRequested; attempt++)
        {
            await Task.Delay(3000, ct);
            var sig = Sign(new Dictionary<string, string>
            {
                ["method"] = "auth.getSession",
                ["api_key"] = apiKey,
                ["token"] = token
            }, secret);
            try
            {
                var session = await GetJsonAsync(new Dictionary<string, string>
                {
                    ["method"] = "auth.getSession",
                    ["api_key"] = apiKey,
                    ["token"] = token,
                    ["api_sig"] = sig
                }, ct);
                var key = session?["session"]?["key"]?.GetValue<string>();
                var name = session?["session"]?["name"]?.GetValue<string>();
                if (!string.IsNullOrWhiteSpace(key))
                {
                    settings.LastFmSessionKey = key;
                    settings.LastFmUsername = name;
                    AppSettings.Save();
                    return name ?? "your account";
                }
            }
            catch
            {
                // Not authorized yet; keep polling until timeout.
            }
        }
        throw new InvalidOperationException("Timed out waiting for Last.fm authorization. Approve access in the browser tab, then try again.");
    }

    private async Task SendNowPlayingAsync(Track track)
    {
        var parameters = BaseParameters("track.updateNowPlaying");
        parameters["track"] = track.Title;
        parameters["artist"] = track.ArtistLine;
        if (!string.IsNullOrWhiteSpace(track.Album)) parameters["album"] = track.Album;
        if (track.Duration is { } d) parameters["duration"] = ((int)d.TotalSeconds).ToString();
        await PostSignedAsync(parameters);
    }

    private async Task SendScrobbleAsync(Track track, DateTime startedAtUtc)
    {
        var parameters = BaseParameters("track.scrobble");
        parameters["artist[0]"] = track.ArtistLine;
        parameters["track[0]"] = track.Title;
        parameters["timestamp[0]"] = new DateTimeOffset(DateTime.SpecifyKind(startedAtUtc, DateTimeKind.Utc)).ToUnixTimeSeconds().ToString();
        if (!string.IsNullOrWhiteSpace(track.Album)) parameters["album[0]"] = track.Album;
        await PostSignedAsync(parameters);
    }

    private Dictionary<string, string> BaseParameters(string method)
    {
        var settings = AppSettings.Current;
        return new Dictionary<string, string>
        {
            ["method"] = method,
            ["api_key"] = settings.LastFmApiKey!,
            ["sk"] = settings.LastFmSessionKey!
        };
    }

    private async Task PostSignedAsync(Dictionary<string, string> parameters)
    {
        try
        {
            var secret = AppSettings.Current.LastFmApiSecret!;
            parameters["api_sig"] = Sign(parameters, secret);
            parameters["format"] = "json";
            using var content = new FormUrlEncodedContent(parameters);
            using var response = await Http.PostAsync("https://ws.audioscrobbler.com/2.0/", content);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException("HTTP " + (int)response.StatusCode);
            _loggedError = false;
        }
        catch (Exception e)
        {
            if (!_loggedError)
            {
                _loggedError = true;
                Log.Write("Last.fm: " + e.Message);
            }
        }
    }

    private static async Task<JsonNode?> GetJsonAsync(Dictionary<string, string> parameters, CancellationToken ct)
    {
        var query = string.Join("&", parameters.Select(kv => $"{kv.Key}={Uri.EscapeDataString(kv.Value)}"));
        var json = await Http.GetStringAsync("https://ws.audioscrobbler.com/2.0/?" + query, ct);
        var node = JsonNode.Parse(json);
        if (node?["error"] is { } error)
            throw new InvalidOperationException($"Last.fm error {error["code"]}: {error["message"]?.GetValue<string>()}");
        return node;
    }

    // Last.fm signature: md5 of sorted name+value pairs (api_sig/format excluded) + secret.
    internal static string Sign(IReadOnlyDictionary<string, string> parameters, string secret)
    {
        var builder = new StringBuilder();
        foreach (var (key, value) in parameters
                     .Where(kv => kv.Key is not ("api_sig" or "format"))
                     .OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            builder.Append(key).Append(value);
        }
        builder.Append(secret);
        return Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(builder.ToString()))).ToLowerInvariant();
    }

    public void Dispose()
    {
        _currentVideoId = null;
    }
}
