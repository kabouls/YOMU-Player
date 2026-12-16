using System.Diagnostics;
using System.Text.Json;

namespace YomuPlayer.Avalonia.Auth;

// Everything persisted between launches. The access token is deliberately not stored: it is short-lived and is
// refreshed from the refresh token on demand.
public sealed class AuthState
{
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
    public string? RefreshToken { get; set; }
    public string? Name { get; set; }
    public string? Email { get; set; }
    public string? PhotoUrl { get; set; }

    public bool HasClient => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
    public bool IsSignedIn => !string.IsNullOrWhiteSpace(RefreshToken);
}

// The OAuth state is a credential, so on Linux it goes to the freedesktop Secret Service
// (GNOME Keyring / KWallet) via `secret-tool` when available. Without a keyring it falls back to a
// 0600 file in the data folder — the same posture as a DPAPI file with no unlock guarantee.
internal static class AuthStore
{
    private static readonly string DirectoryPath = AppPaths.DataRoot;
    private static readonly string FilePath = AppPaths.AuthPath;
    private const string Service = "yomu-player";
    private const string Account = "oauth-state-v1";

    public static AuthState Load()
    {
        try
        {
            var fromSecret = SecretToolLookup();
            if (!string.IsNullOrWhiteSpace(fromSecret))
                return JsonSerializer.Deserialize<AuthState>(fromSecret) ?? new AuthState();

            if (!File.Exists(FilePath)) return new AuthState();
            return JsonSerializer.Deserialize<AuthState>(File.ReadAllText(FilePath)) ?? new AuthState();
        }
        catch (Exception e)
        {
            Log.Write("auth load failed: " + e.Message);
            return new AuthState();
        }
    }

    public static void Save(AuthState state)
    {
        var json = JsonSerializer.Serialize(state);
        if (SecretToolStore(json))
        {
            try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch { }
            return;
        }

        Directory.CreateDirectory(DirectoryPath);
        File.WriteAllText(FilePath, json);
        try
        {
            var mode = OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()
                ? UnixFileMode.UserRead | UnixFileMode.UserWrite
                : (UnixFileMode)(-1);
            if (mode != (UnixFileMode)(-1)) File.SetUnixFileMode(FilePath, mode);
        }
        catch
        {
            // best effort permission tightening
        }
    }

    public static void Clear()
    {
        try { SecretToolClear(); } catch (Exception e) { Log.Write("auth clear (secret-tool) failed: " + e.Message); }
        try
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
        }
        catch (Exception e)
        {
            Log.Write("auth clear failed: " + e.Message);
        }
    }

    private static string? RunSecretTool(string args, string? stdin = null)
    {
        try
        {
            var psi = new ProcessStartInfo("secret-tool")
            {
                RedirectStandardInput = stdin is not null,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            foreach (var part in args.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                psi.ArgumentList.Add(part);

            using var p = Process.Start(psi);
            if (p is null) return null;
            if (stdin is not null)
            {
                var w = p.StandardInput;
                w.Write(stdin);
                w.Close();
            }
            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(5000);
            return p.ExitCode == 0 ? output.Trim() : null;
        }
        catch
        {
            return null;
        }
    }

    // Generic named secrets (e.g. the YouTube Music cookie): same Secret Service first,
    // 0600-file fallback posture as the OAuth state.
    public static string? LoadSecret(string account)
    {
        try
        {
            var fromSecret = RunSecretTool($"lookup service {Service} account {account}");
            if (!string.IsNullOrWhiteSpace(fromSecret)) return fromSecret;
            var path = SecretFilePath(account);
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception e)
        {
            Log.Write("secret load failed: " + e.Message);
            return null;
        }
    }

    public static void SaveSecret(string account, string value)
    {
        if (RunSecretTool($"store --label=YOMU-Player service {Service} account {account}", value) is not null)
        {
            try { var path = SecretFilePath(account); if (File.Exists(path)) File.Delete(path); } catch { }
            return;
        }
        WriteSecretFile(account, value);
    }

    public static void ClearSecret(string account)
    {
        try { RunSecretTool($"clear service {Service} account {account}"); } catch (Exception e) { Log.Write("secret clear failed: " + e.Message); }
        try { var path = SecretFilePath(account); if (File.Exists(path)) File.Delete(path); } catch { }
    }

    private static string SecretFilePath(string account) => Path.Combine(DirectoryPath, account + ".secret");

    private static void WriteSecretFile(string account, string value)
    {
        var path = SecretFilePath(account);
        Directory.CreateDirectory(DirectoryPath);
        File.WriteAllText(path, value);
        try
        {
            var mode = OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()
                ? UnixFileMode.UserRead | UnixFileMode.UserWrite
                : (UnixFileMode)(-1);
            if (mode != (UnixFileMode)(-1)) File.SetUnixFileMode(path, mode);
        }
        catch
        {
        }
    }

    private static string? SecretToolLookup() => RunSecretTool($"lookup service {Service} account {Account}");

    private static bool SecretToolStore(string json) =>
        RunSecretTool($"store --label=YOMU-Player service {Service} account {Account}", json) is not null
        || SecretToolLookup() is not null;

    private static void SecretToolClear() =>
        RunSecretTool($"clear service {Service} account {Account}");
}
