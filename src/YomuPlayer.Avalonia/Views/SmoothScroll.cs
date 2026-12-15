using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using System.Runtime.CompilerServices;

namespace YomuPlayer.Avalonia;

// Smooth wheel scrolling: Avalonia applies wheel deltas instantly, which feels steppy (and
// touchpad deltas arrive as a stream of small jumps). We intercept wheel input in the tunnel
// phase, accumulate a target offset, and animate toward it with an ease-out. Rapid events
// retarget the running animation instead of queueing jumps; a press/drag cancels it.
// Horizontal shelf scrollers are intentionally not attached here - they scroll via arrows.
public static class SmoothScroll
{
    private const int DurationMs = 220;
    private const double PixelsPerNotch = 120;

    private sealed class State
    {
        public bool HasTarget;
        public Vector From;
        public Vector Target;
        public long StartTick;
        public DispatcherTimer? Timer;
    }

    private static readonly ConditionalWeakTable<ScrollViewer, State> States = new();

    private static State StateFor(ScrollViewer viewer) =>
        States.GetValue(viewer, static _ => new State());

    private static DispatcherTimer CreateTimer(ScrollViewer viewer, State state)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        timer.Tick += (_, _) =>
        {
            var elapsed = Environment.TickCount64 - state.StartTick;
            var t = Math.Clamp(elapsed / (double)DurationMs, 0, 1);
            var ease = 1 - Math.Pow(1 - t, 3);
            viewer.Offset = new Vector(
                state.From.X + (state.Target.X - state.From.X) * ease,
                state.From.Y + (state.Target.Y - state.From.Y) * ease);

            if (t >= 1)
            {
                viewer.Offset = state.Target;
                state.HasTarget = false;
                timer.Stop();
            }
        };
        return timer;
    }

    private static void Begin(ScrollViewer viewer, State state, Vector target)
    {
        state.From = viewer.Offset;
        state.Target = target;
        state.StartTick = Environment.TickCount64;
        state.HasTarget = true;
        state.Timer ??= CreateTimer(viewer, state);
        state.Timer.Start();
    }

    private static void Stop(State state)
    {
        state.HasTarget = false;
        state.Timer?.Stop();
    }

    public static void Attach(ScrollViewer viewer)
    {
        var state = StateFor(viewer);
        viewer.AddHandler(global::Avalonia.Input.InputElement.PointerWheelChangedEvent, (_, e) =>
        {
            if (Math.Abs(e.Delta.Y) < 0.001) return;
            var maximum = viewer.ScrollBarMaximum;
            if (maximum.Y <= 0) return; // nothing to scroll: let the event bubble to an outer scroller

            var baseY = state.HasTarget ? state.Target.Y : viewer.Offset.Y;
            var targetY = Math.Clamp(baseY - e.Delta.Y * PixelsPerNotch, 0, maximum.Y);
            Begin(viewer, state, new Vector(viewer.Offset.X, targetY));
            e.Handled = true;
        }, RoutingStrategies.Tunnel);

        // Pressing/dragging takes over from the animation immediately.
        viewer.AddHandler(global::Avalonia.Input.InputElement.PointerPressedEvent, (_, _) => Stop(state), RoutingStrategies.Tunnel);
    }

    // Animates to an absolute offset (used by shelf arrow buttons).
    public static void AnimateTo(ScrollViewer viewer, Vector target)
    {
        var state = StateFor(viewer);
        Begin(viewer, state, target);
    }
}
