using Avalonia.Media;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

public enum PageKind { Home, Browse, Search, Library, Collection, Artist, Player, Profile }

// Tabs of the player page, in the same order YouTube Music shows them.
public enum PlayerTab { Queue, Lyrics }

public sealed record PageRequest(string Title, PageKind Kind, string? BrowseId = null, string? BrowseParams = null, string? Query = null, MediaItem? Item = null, PlayerTab? Tab = null);

public static class Fmt
{
    public static string Time(TimeSpan? t) =>
        t is null ? "" : t.Value.TotalHours >= 1 ? t.Value.ToString(@"h\:mm\:ss") : t.Value.ToString(@"m\:ss");
}

// Type labels and colors shared by result tags, search filters and dialogs
public static class Kinds
{
    public static string Label(MediaKind kind) => kind switch
    {
        MediaKind.Song => "SONG",
        MediaKind.Video => "VIDEO",
        MediaKind.Album => "ALBUM",
        MediaKind.Playlist => "PLAYLIST",
        MediaKind.Artist => "ARTIST",
        _ => ""
    };

    public static Color ColorOf(MediaKind kind) => kind switch
    {
        MediaKind.Playlist => Color.FromArgb(0xEE, 0x7B, 0x3F, 0xE4),
        MediaKind.Album => Color.FromArgb(0xEE, 0x2B, 0x7D, 0xE9),
        MediaKind.Artist => Color.FromArgb(0xEE, 0x1F, 0x9D, 0x55),
        MediaKind.Video => Color.FromArgb(0xEE, 0xD9, 0x36, 0x36),
        _ => Color.FromArgb(0xEE, 0x3A, 0x3A, 0x3A)
    };

    public static IBrush Brush(MediaKind kind) => new SolidColorBrush(ColorOf(kind));

    public static IBrush StripeBrush(uint? color)
    {
        var c = color ?? 0xFF808080u;
        return new SolidColorBrush(Color.FromArgb((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c));
    }
}

// What a pasted link points to, shown for confirmation before anything plays or opens
public sealed record LinkPreview(MediaKind Kind, string Title, string Detail, string? ThumbnailUrl, string ActionText);
