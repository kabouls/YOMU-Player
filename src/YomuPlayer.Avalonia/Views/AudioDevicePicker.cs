using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

// Audio output picker shared by the player bar and Lite mode. Choices apply through LibVLC
// immediately when playback is active; the saved preference is restored on the next start.
public static class AudioDevicePicker
{
    public static void Show(Control anchor)
    {
        var flyout = new Flyout { Placement = PlacementMode.Top };
        flyout.Closed += (_, _) => { };

        void Rebuild()
        {
            var state = AppServices.RefreshAudioDevicePicker();
            flyout.Content = BuildContent(state, flyout, Rebuild);
        }

        Rebuild();
        flyout.ShowAt(anchor);
    }

    private static Control BuildContent(AudioDevicePickerState state, Flyout flyout, Action rebuild)
    {
        var panel = new StackPanel { Spacing = 4, Width = 300, Margin = new Thickness(12) };
        panel.Children.Add(Ui.Text("Audio device", weight: FontWeight.SemiBold));
        panel.Children.Add(Ui.Secondary("Choose where YOMU Player plays sound.", size: 12));

        var selected = state.SelectedDeviceId;
        AddChoice(panel, "System default", null,
            string.IsNullOrWhiteSpace(selected), flyout, rebuild);
        foreach (var device in state.Devices)
            AddChoice(panel, device.Name, device.Id,
                !string.IsNullOrWhiteSpace(selected)
                && string.Equals(selected, device.Id, StringComparison.Ordinal),
                flyout, rebuild);

        if (!string.IsNullOrWhiteSpace(selected)
            && !state.Devices.Any(device => string.Equals(device.Id, selected, StringComparison.Ordinal)))
        {
            panel.Children.Add(Ui.Secondary("Saved output is not in the current device list.", size: 12));
        }

        if (!string.IsNullOrWhiteSpace(state.Notice))
        {
            panel.Children.Add(new TextBlock
            {
                Text = state.Notice,
                FontSize = 12,
                Foreground = Ui.Brush(0xFF, 0xE0, 0xA0, 0x40),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 0)
            });
        }

        panel.Children.Add(new Border
        {
            Height = 1,
            Margin = new Thickness(0, 6, 0, 4),
            Background = Ui.Brush(0xFF, 0x2A, 0x2A, 0x2A)
        });
        panel.Children.Add(Ui.Secondary("Live: changes apply during playback. Idle: next playback.", size: 11));
        panel.Children.Add(Ui.Secondary("Phone/TV playback is planned; none are available today.", size: 11));

        return new ScrollViewer
        {
            Content = panel,
            MaxHeight = 420,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
    }

    private static void AddChoice(StackPanel panel, string text, string? deviceId, bool isSelected,
        Flyout flyout, Action rebuild)
    {
        var check = Icons.Create("check", 16);
        check.Opacity = isSelected ? 1 : 0;
        check.VerticalAlignment = VerticalAlignment.Center;
        check.HorizontalAlignment = HorizontalAlignment.Left;

        var label = new TextBlock
        {
            Text = text,
            FontSize = 13,
            Foreground = Ui.White,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            MaxLines = 2,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("24,*"),
            ColumnSpacing = 4
        };
        grid.Children.Add(check);
        Grid.SetColumn(label, 1);
        grid.Children.Add(label);

        var row = new Button
        {
            Content = grid,
            Padding = new Thickness(8, 7),
            MinWidth = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            CornerRadius = new CornerRadius(6),
            Background = isSelected ? Ui.Brush(0xFF, 0x2E, 0x2E, 0x2E) : Ui.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        ToolTip.SetTip(row, text);
        row.Click += (_, _) =>
        {
            if (!AppServices.SelectAudioOutputDevice(deviceId))
            {
                rebuild();
                return;
            }
            flyout.Hide();
        };
        panel.Children.Add(row);
    }
}
