using System.Diagnostics;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

// Desktop notifications on track change (optional, off by default), via notify-send
// (libnotify is on every KDE/GNOME base install; no extra dependency). Fire-and-forget:
// a missing notifier must never disturb playback.
public sealed class TrackNotifier : IDisposable
{
    private readonly PlayerService _player;
    private string? _lastNotifiedId;
    private bool _loggedFailure;

    public TrackNotifier(PlayerService player)
    {
        _player = player;
        _player.TrackChanged += OnTrackChanged;
    }

    private void OnTrackChanged(Track? track)
    {
        if (track is null || track.VideoId == _lastNotifiedId) return;
        if (!AppSettings.Current.NotifyOnTrackChange) return;
        _lastNotifiedId = track.VideoId;
        Notify(track);
    }

    private void Notify(Track track)
    {
        try
        {
            var psi = new ProcessStartInfo("notify-send")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            psi.ArgumentList.Add("--app-name=YOMU Player");
            var icon = FindIcon();
            if (icon is not null) psi.ArgumentList.Add("--icon=" + icon);
            psi.ArgumentList.Add(track.Title);
            psi.ArgumentList.Add(string.IsNullOrWhiteSpace(track.Album)
                ? track.ArtistLine
                : $"{track.ArtistLine} \u2014 {track.Album}");
            using var process = Process.Start(psi);
        }
        catch (Exception e)
        {
            if (!_loggedFailure)
            {
                _loggedFailure = true;
                Log.Write("Track notification failed: " + e.Message);
            }
        }
    }

    private static string? FindIcon()
    {
        foreach (var name in new[] { "Assets/icon.png", "Assets/icon.svg", "icon.png" })
        {
            var path = Path.Combine(AppContext.BaseDirectory, name);
            if (File.Exists(path)) return path;
        }
        return null;
    }

    public void Dispose() => _player.TrackChanged -= OnTrackChanged;
}
