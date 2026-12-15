using System.Runtime.InteropServices;

namespace YomuPlayer.Avalonia;

// Lite mode memory trimmer. Windows called K32EmptyWorkingSet; the Linux equivalent is a full GC
// plus returning freed heap pages to the OS with malloc_trim(0) from libc.
public static class MemoryTrimmer
{
    private static CancellationTokenSource? _cts;

    [DllImport("libc.so.6", EntryPoint = "malloc_trim")]
    private static extern int MallocTrim(nuint pad);

    public static void Start()
    {
        Stop();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        _ = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                try { await Task.Delay(TimeSpan.FromSeconds(30), ct); }
                catch (OperationCanceledException) { break; }
                TrimNow();
            }
        }, ct);
    }

    public static void Stop()
    {
        try { _cts?.Cancel(); } catch { }
        _cts = null;
    }

    public static void TrimNow()
    {
        try
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        }
        catch
        {
            // best effort
        }

        try { MallocTrim(0); }
        catch
        {
            // no libc trim on this platform
        }
    }
}
