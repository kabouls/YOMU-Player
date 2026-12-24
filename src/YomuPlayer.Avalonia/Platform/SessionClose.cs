using Avalonia.Controls;

namespace YomuPlayer.Avalonia;

// Linux session managers (KDE ksmserver / X11 ICE) ask Avalonia to close windows on
// logout, reboot, and shutdown. Avalonia 11.3.x reports that as ApplicationShutdown
// rather than OSShutdown. Cancelling the close makes the session manager abort, which
// is what the user sees as an interrupted shutdown while YOMU is open.
internal static class SessionClose
{
    public static bool Ending { get; private set; }

    public static void MarkEnding() => Ending = true;

    public static bool AllowsImmediateClose(WindowClosingEventArgs args) =>
        Ending ||
        args.CloseReason is WindowCloseReason.ApplicationShutdown
            or WindowCloseReason.OSShutdown;
}
