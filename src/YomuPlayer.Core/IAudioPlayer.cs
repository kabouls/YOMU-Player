namespace YomuPlayer.Core;

public sealed record AudioDeviceOption(string Id, string Name);

public sealed record AudioDevicePickerState(
    IReadOnlyList<AudioDeviceOption> Devices,
    string? SelectedDeviceId,
    string? Notice);

public interface IAudioPlayer : IDisposable
{
    // Events may fire on a native audio thread. Never call back into the player synchronously from a handler.
    event Action? Ended;
    event Action<string>? Error;
    event Action<TimeSpan>? PositionChanged;

    bool IsPlaying { get; }
    TimeSpan Position { get; }
    TimeSpan? Duration { get; }
    int Volume { get; set; }

    void Load(ResolvedStream stream);
    void Play();
    void Pause();
    void Stop();
    void Seek(TimeSpan position);

    // Output device selection. Backends without explicit routing keep the defaults.
    IReadOnlyList<AudioDeviceOption> GetAudioOutputDevices() => Array.Empty<AudioDeviceOption>();
    string? CurrentAudioOutputDeviceId => null;
    bool TrySetAudioOutputDevice(string? deviceId) => false;

    // Playback rate (podcast/audiobook speed). Default implementation is a no-op for
    // backends without rate support.
    float Rate
    {
        get => 1f;
        set { }
    }

    // 10-band equalizer gains in dB (index 0 = lowest band), or null to bypass.
    void SetEqualizerBands(float[]? bandsDb) { }

    // Loudness leveling (dynamic range compression) applied to newly loaded media.
    bool CompressorEnabled
    {
        get => false;
        set { }
    }
}
