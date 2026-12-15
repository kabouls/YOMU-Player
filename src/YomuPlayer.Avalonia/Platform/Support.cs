using System.Text.Json;

namespace YomuPlayer.Avalonia;

// Plain-text diagnostics in the active build's data folder.
public static class Log
{
    private static readonly string Dir = AppPaths.DataRoot;

    public static string FilePath => AppPaths.LogPath;

    public static void Write(string message)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
        }
        catch
        {
        }
    }
}

// Small persisted preferences in the active build's data folder.
public sealed class AppSettings
{
    private static readonly string FilePath = AppPaths.SettingsPath;

    public bool SkipLiteConfirm { get; set; }
    public int Volume { get; set; } = 70;
    public int Quality { get; set; } = 1; // 0 High, 1 Balanced, 2 Data saver
    public bool Autoplay { get; set; } = true;
    public bool NotifyOnTrackChange { get; set; }
    public string? LastSeenVersion { get; set; }

    // "auto" uses the system region, "worldwide" omits the InnerTube country hint,
    // otherwise this is an ISO 3166-1 alpha-2 code.
    public string Region { get; set; } = "auto";

    // The manually selected YouTube Music mood/genre page used for Home's genre row.
    public string? GenreTitle { get; set; }
    public string? GenreBrowseId { get; set; }
    public string? GenreParams { get; set; }

    // Rotates the artist seeds used by For You so a fresh start/refresh does not repeat the same two.
    public int ForYouSeedCursor { get; set; }

    // Last non-maximized window geometry, plus whether the window was maximized at close.
    public int WindowWidth { get; set; } = 1280;
    public int WindowHeight { get; set; } = 820;
    public int WindowX { get; set; } = int.MinValue;
    public int WindowY { get; set; } = int.MinValue;
    public bool WindowMaximized { get; set; }

    public static AppSettings Current { get; private set; } = new();

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
                Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch
        {
            Current = new AppSettings();
        }
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
        }
    }
}
