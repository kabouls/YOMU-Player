using System.Text.Json;
using System.Text.Json.Nodes;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

// Resume positions for long-form content (podcasts, long mixes): the position is saved
// periodically while playing and restored on the next play of the same track.
public sealed class PodcastResumeService : IDisposable
{
    public const string FileName = "playback-progress.json";
    private static readonly TimeSpan LongThreshold = TimeSpan.FromMinutes(15);

    private readonly PlayerService _player;
    private readonly Dictionary<string, double> _positions = new();
    private string? _pendingVideoId;
    private double _pendingPosSeconds;
    private int _pendingAttempts;
    private int _ticksSinceSave;

    public PodcastResumeService(PlayerService player)
    {
        _player = player;
        Load();
        _player.TrackChanged += OnTrackChanged;
    }

    private string FilePath => Path.Combine(AppPaths.DataRoot, FileName);

    private void OnTrackChanged(Track? track)
    {
        _pendingVideoId = null;
        _pendingAttempts = 0;
        if (track is null) return;
        if (_positions.TryGetValue(track.VideoId, out var seconds) && seconds > 30)
        {
            _pendingVideoId = track.VideoId;
            _pendingPosSeconds = seconds;
        }
    }

    // Called from the UI tick (~500ms).
    public void Tick()
    {
        var track = _player.Queue.Current;
        if (track is null) return;

        var duration = _player.Duration ?? track.Duration;
        var isLong = duration is { } d && d >= LongThreshold;

        if (_pendingVideoId == track.VideoId && _pendingAttempts++ < 60)
        {
            if (_player.IsPlaying
                && _player.Position < TimeSpan.FromSeconds(20)
                && _player.Position.TotalSeconds < _pendingPosSeconds - 15
                && (duration is null || TimeSpan.FromSeconds(_pendingPosSeconds) < duration - TimeSpan.FromSeconds(30)))
            {
                _player.Seek(TimeSpan.FromSeconds(_pendingPosSeconds));
                _pendingVideoId = null;
            }
            else if (_player.Position.TotalSeconds >= _pendingPosSeconds - 5)
            {
                _pendingVideoId = null;
            }
        }

        if (!isLong || !_player.IsPlaying) return;

        // Finished (or nearly): drop the resume point.
        if (duration is { } full && full - _player.Position < TimeSpan.FromSeconds(30))
        {
            if (_positions.Remove(track.VideoId)) Save();
            return;
        }

        if (++_ticksSinceSave >= 20)
        {
            _ticksSinceSave = 0;
            if (_player.Position.TotalSeconds > 20)
            {
                _positions[track.VideoId] = _player.Position.TotalSeconds;
                Save();
            }
        }
    }

    public void Reload()
    {
        _positions.Clear();
        Load();
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return;
            var loaded = JsonSerializer.Deserialize<Dictionary<string, double>>(File.ReadAllText(FilePath));
            if (loaded is null) return;
            _positions.Clear();
            foreach (var (key, value) in loaded) _positions[key] = value;
        }
        catch
        {
            // Corrupt progress file must not stop the app.
        }
    }

    private void Save()
    {
        try
        {
            while (_positions.Count > 300)
                _positions.Remove(_positions.Keys.First());
            Directory.CreateDirectory(AppPaths.DataRoot);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(_positions));
        }
        catch
        {
        }
    }

    public void Dispose() => _player.TrackChanged -= OnTrackChanged;
}
