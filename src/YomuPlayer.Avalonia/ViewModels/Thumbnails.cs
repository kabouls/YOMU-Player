using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using System.Collections.Concurrent;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace YomuPlayer.Avalonia;

// Artwork loading: Googleusercontent URLs carry their size (=w226-h226-... or =s192);
// ask for roughly what we draw, cache decoded bitmaps, and share one request per URL.
public static class Thumbnails
{
    private static readonly Regex Size = new(@"=(w\d+-h\d+|s\d+)", RegexOptions.Compiled);
    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        AutomaticDecompression = System.Net.DecompressionMethods.All
    });
    private static readonly ConcurrentDictionary<string, Task<Bitmap?>> Cache = new();
    private static readonly ConcurrentQueue<string> Order = new();
    private const int MaxCached = 240;

    public static string Resize(string url, int px)
    {
        try
        {
            return Size.Replace(url, m => m.Groups[1].Value.StartsWith("w") ? $"=w{px}-h{px}" : $"=s{px}");
        }
        catch
        {
            return url;
        }
    }

    public static Bitmap? GetCached(string? url, int px)
    {
        if (string.IsNullOrEmpty(url)) return null;
        var key = Resize(url, px);
        return Cache.TryGetValue(key, out var task) && task.IsCompletedSuccessfully ? task.Result : null;
    }

    public static Task<Bitmap?> GetAsync(string? url, int px)
    {
        if (string.IsNullOrEmpty(url)) return Task.FromResult<Bitmap?>(null);
        if (!Uri.TryCreate(url, UriKind.Absolute, out _)) return Task.FromResult<Bitmap?>(null);
        var key = Resize(url, px);
        if (Cache.TryGetValue(key, out var hit)) return hit;

        var task = LoadAsync(key);
        Cache[key] = task;
        Order.Enqueue(key);
        while (Cache.Count > MaxCached && Order.TryDequeue(out var old))
            Cache.TryRemove(old, out _);
        _ = task.ContinueWith(t =>
        {
            // A failed decode must not poison the cache forever.
            if (t.IsFaulted || t.Result is null)
                Cache.TryRemove(key, out _);
        }, TaskScheduler.Default);
        return task;
    }

    private static async Task<Bitmap?> LoadAsync(string resized)
    {
        try
        {
            using var res = await Http.GetAsync(resized);
            if (!res.IsSuccessStatusCode) return null;
            await using var stream = await res.Content.ReadAsStreamAsync();
            return new Bitmap(stream);
        }
        catch
        {
            return null;
        }
    }
}

// An Image that loads its artwork asynchronously and ignores stale results.
public sealed class ArtImage : Image
{
    private int _version;
    private string? _url;
    private int _px = 256;

    public ArtImage()
    {
        Stretch = Stretch.UniformToFill;
    }

    public ArtImage(string? url, int px = 256) : this()
    {
        SetUrl(url, px);
    }

    public void SetUrl(string? url, int px = 256)
    {
        var version = ++_version;
        _url = url;
        _px = px;
        Source = Thumbnails.GetCached(url, px);
        if (Source is not null || string.IsNullOrEmpty(url)) return;
        _ = LoadAsync(version, url, px);
    }

    private async Task LoadAsync(int version, string? url, int px)
    {
        var bitmap = await Thumbnails.GetAsync(url, px);
        if (version != _version || bitmap is null) return;
        global::Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (version == _version) Source = bitmap;
        });
    }
}
