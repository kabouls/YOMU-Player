using LibVLCSharp.Shared;
using System.Runtime.InteropServices;
using YomuPlayer.Core;
using VlcCore = LibVLCSharp.Shared.Core;

namespace YomuPlayer.Audio.Vlc;

public sealed class VlcAudioPlayer : IAudioPlayer
{
    private readonly LibVLC _vlc;
    private readonly MediaPlayer _player;
    private Media? _media;
    private float _rate = 1f;
    private Equalizer? _equalizer;

    public VlcAudioPlayer()
    {
        InitializeNative();

        _vlc = new LibVLC("--no-video", "--no-video-title-show", "--no-snapshot-preview", "--no-osd", "--no-stats", "--no-spu", "--network-caching=600");
        _player = new MediaPlayer(_vlc);
        _player.EndReached += (_, _) => Ended?.Invoke();
        _player.EncounteredError += (_, _) => Error?.Invoke("LibVLC could not play the stream");
        _player.TimeChanged += (_, e) => PositionChanged?.Invoke(TimeSpan.FromMilliseconds(e.Time));
    }

    // Windows builds bundle native libvlc via VideoLAN.LibVLC.Windows. There is no equivalent NuGet
    // package for Linux: distros ship libvlc.so.5 (e.g. Fedora/Bazzite vlc-libs in /usr/lib64), which
    // neither LibVLCSharp's path overload (unsupported on Linux) nor .NET's P/Invoke probing finds.
    // A small DllImportResolver maps "libvlc" onto a bundled copy next to the app when present, else
    // the system library. Any other library name falls back to default probing (returns IntPtr.Zero).
    private static bool _nativeInitialized;

    private static void InitializeNative()
    {
        if (_nativeInitialized) return;
        _nativeInitialized = true;

        if (OperatingSystem.IsLinux())
        {
            try
            {
                NativeLibrary.SetDllImportResolver(typeof(VlcCore).Assembly, ResolveLibVlc);
            }
            catch (InvalidOperationException)
            {
                // A resolver is already registered (e.g. by a host); leave probing to it.
            }
        }

        VlcCore.Initialize();
    }

    private static IntPtr ResolveLibVlc(string libraryName, System.Reflection.Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (!libraryName.Contains("vlc", StringComparison.OrdinalIgnoreCase))
            return IntPtr.Zero;

        foreach (var candidate in LibVlcCandidates())
        {
            try
            {
                if (NativeLibrary.TryLoad(candidate, out var handle))
                    return handle;
            }
            catch
            {
                // try the next candidate
            }
        }

        return IntPtr.Zero;
    }

    private static IEnumerable<string> LibVlcCandidates()
    {
        var env = Environment.GetEnvironmentVariable("YOMU_LIBVLC");
        if (!string.IsNullOrWhiteSpace(env)) yield return env;

        var baseDir = AppContext.BaseDirectory;
        var rid = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.Arm64 => "linux-arm64",
            Architecture.Arm => "linux-arm",
            _ => "linux-x64"
        };

        string[] dirs =
        {
            baseDir,
            Path.Combine(baseDir, "runtimes", rid, "native"),
            "/usr/lib64",
            "/usr/lib/x86_64-linux-gnu",
            "/usr/lib/aarch64-linux-gnu",
            "/usr/lib",
            "/usr/local/lib",
            "/lib64",
            "/lib/x86_64-linux-gnu"
        };
        string[] files = { "libvlc.so.5", "libvlc.so" };

        foreach (var dir in dirs)
            foreach (var file in files)
                yield return Path.Combine(dir, file);

        yield return "libvlc.so.5";
        yield return "libvlc.so";
    }

    public event Action? Ended;
    public event Action<string>? Error;
    public event Action<TimeSpan>? PositionChanged;

    public bool IsPlaying => _player.IsPlaying;
    public TimeSpan Position => TimeSpan.FromMilliseconds(Math.Max(0, _player.Time));

    public TimeSpan? Duration => _player.Length > 0 ? TimeSpan.FromMilliseconds(_player.Length) : null;

    public int Volume
    {
        get => _player.Volume;
        set => _player.Volume = Math.Clamp(value, 0, 100);
    }

    public IReadOnlyList<AudioDeviceOption> GetAudioOutputDevices()
    {
        var devices = _player.AudioOutputDeviceEnum;
        return devices is null
            ? Array.Empty<AudioDeviceOption>()
            : devices
                .Where(device => !string.IsNullOrWhiteSpace(device.DeviceIdentifier))
                .Select(device => new AudioDeviceOption(device.DeviceIdentifier!,
                    string.IsNullOrWhiteSpace(device.Description) ? device.DeviceIdentifier! : device.Description!))
                .DistinctBy(device => device.Id, StringComparer.Ordinal)
                .ToArray();
    }

    public string? CurrentAudioOutputDeviceId
    {
        get
        {
            try { return _player.OutputDevice; }
            catch { return null; }
        }
    }

    public bool TrySetAudioOutputDevice(string? deviceId)
    {
        try
        {
            // LibVLC applies an explicit output-device change immediately, including during playback.
            _player.SetOutputDevice(deviceId!, null);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public float Rate
    {
        get => _rate;
        set
        {
            _rate = Math.Clamp(value, 0.25f, 4f);
            try { _player.SetRate(_rate); } catch { }
        }
    }

    public bool CompressorEnabled { get; set; }

    public void SetEqualizerBands(float[]? bandsDb)
    {
        try
        {
            if (bandsDb is null || bandsDb.Length == 0)
            {
                _player.UnsetEqualizer();
                _equalizer?.Dispose();
                _equalizer = null;
                return;
            }

            _equalizer ??= new Equalizer();
            var count = (int)Math.Min(bandsDb.Length, _equalizer.BandCount);
            for (var i = 0; i < count; i++)
                _equalizer.SetAmp(Math.Clamp(bandsDb[i], -20f, 20f), (uint)i);
            _player.SetEqualizer(_equalizer);
        }
        catch
        {
            // Equalizer is cosmetic: never let it break playback.
        }
    }

    public void Load(ResolvedStream stream)
    {
        _player.Stop();
        var old = _media;
        var media = new Media(_vlc, new Uri(stream.Url));
        if (stream.Headers.TryGetValue("User-Agent", out var ua))
            media.AddOption($":http-user-agent={ua}");
        if (CompressorEnabled)
            media.AddOption(":audio-filter=compressor");
        _player.Media = media;
        _media = media;
        try { _player.SetRate(_rate); } catch { }
        old?.Dispose();
    }

    public void Play() => _player.Play();
    public void Pause() => _player.SetPause(true);
    public void Stop() => _player.Stop();
    public void Seek(TimeSpan position) => _player.Time = (long)position.TotalMilliseconds;

    public void Dispose()
    {
        _player.Stop();
        _player.Dispose();
        _media?.Dispose();
        _equalizer?.Dispose();
        _vlc.Dispose();
    }
}
