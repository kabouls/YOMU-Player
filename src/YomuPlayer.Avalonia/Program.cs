using Avalonia;
using Avalonia.X11;
using System;

namespace YomuPlayer.Avalonia;

public class Program
{
    public static string? StartupLink { get; private set; }

    [STAThread]
    public static void Main(string[] args)
    {
        // A second launch (e.g. a yomu:// link from the browser) hands its link to the running window
        // and exits. The socket bind is acquired before any window or startup work.
        StartupLink = SingleInstance.FindLinkArg(args);
        if (!SingleInstance.Acquire())
        {
            SingleInstance.TryForward(StartupLink);
            return;
        }

        try
        {
            Log.Write("starting");
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
                Log.Write("unhandled: " + e.ExceptionObject);

            AppSettings.Load();
            AppServices.Init();

            // Start listening immediately; a link can arrive while MainWindow is still being built
            // (HandleExternalMessage queues it until the window exists).
            SingleInstance.StartServer(MainWindow.HandleExternalMessage);

            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            SingleInstance.Release();
        }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(new X11PlatformOptions { WmClass = "io.github.kabouls.YOMUPlayer" })
            .LogToTrace();
}
