using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace YomuPlayer.Avalonia;

// Backup/restore of local data (settings, play history, podcast resume points) as a zip.
// Credentials are never included: the settings copy has secrets redacted, and the Google
// auth store (Secret Service / auth.bin) is never read or written here.
public static class BackupService
{
    private static readonly string[] Restorable = { "settings.json", "play-history.json", PodcastResumeService.FileName };
    private static readonly string[] RedactedSettingsKeys = { "LastFmSessionKey", "LastFmApiSecret" };

    public sealed record BackupSummary(IReadOnlyList<string> Files, long Bytes);

    public static BackupSummary Create(string zipPath, string? dataRoot = null)
    {
        dataRoot ??= AppPaths.DataRoot;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(zipPath))!);
        var included = new List<string>();

        using var stream = File.Create(zipPath);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create);
        foreach (var name in Restorable)
        {
            var source = Path.Combine(dataRoot, name);
            if (!File.Exists(source)) continue;
            var bytes = name == "settings.json" ? RedactSettings(File.ReadAllText(source)) : File.ReadAllBytes(source);
            using var entryStream = archive.CreateEntry(name).Open();
            entryStream.Write(bytes, 0, bytes.Length);
            included.Add(name);
        }

        var manifest = new JsonObject
        {
            ["app"] = "YOMU Player",
            ["version"] = AppPaths.Version,
            ["channel"] = AppPaths.Channel,
            ["createdUtc"] = DateTimeOffset.UtcNow.ToString("o"),
            ["files"] = new JsonArray(included.Select(f => (JsonNode)JsonValue.Create(f)).ToArray())
        };
        using (var entryStream = archive.CreateEntry("manifest.json").Open())
        {
            var bytes = Encoding.UTF8.GetBytes(manifest.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            entryStream.Write(bytes, 0, bytes.Length);
        }

        return new BackupSummary(included, new FileInfo(zipPath).Length);
    }

    public static IReadOnlyList<string> Restore(string zipPath, PodcastResumeService? resumeService, string? dataRoot = null)
    {
        dataRoot ??= AppPaths.DataRoot;
        Directory.CreateDirectory(dataRoot);
        var restored = new List<string>();

        using var stream = File.OpenRead(zipPath);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        foreach (var entry in archive.Entries)
        {
            var name = Path.GetFileName(entry.FullName);
            if (name != entry.FullName || !Restorable.Contains(name)) continue;
            using var entryStream = entry.Open();
            using var target = File.Create(Path.Combine(dataRoot, name));
            entryStream.CopyTo(target);
            restored.Add(name);
        }

        if (restored.Count == 0)
            throw new InvalidOperationException("This backup contains no YOMU Player data files.");

        if (restored.Contains("settings.json")) AppSettings.Load();
        if (restored.Contains("play-history.json")) PlaybackHistory.Reload();
        if (restored.Contains(PodcastResumeService.FileName)) resumeService?.Reload();
        return restored;
    }

    private static byte[] RedactSettings(string json)
    {
        try
        {
            var node = JsonNode.Parse(json) as JsonObject;
            if (node is null) return Encoding.UTF8.GetBytes(json);
            foreach (var key in RedactedSettingsKeys) node.Remove(key);
            return Encoding.UTF8.GetBytes(node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // Unparseable settings are still backed up verbatim rather than lost.
            return Encoding.UTF8.GetBytes(json);
        }
    }
}
