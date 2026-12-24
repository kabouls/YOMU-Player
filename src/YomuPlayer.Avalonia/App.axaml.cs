using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;

namespace YomuPlayer.Avalonia;

public partial class App : Application
{
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownRequested += (_, _) => SessionClose.MarkEnding();

            var window = new MainWindow();
            desktop.MainWindow = window;

            if (Program.StartupLink is { } link)
                window.HandleExternal(link);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
