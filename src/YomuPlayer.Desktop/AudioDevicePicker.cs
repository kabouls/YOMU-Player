using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using YomuPlayer.Core;

namespace YomuPlayer.Desktop;

internal static class AudioDevicePicker
{
    public static void Show(FrameworkElement anchor)
    {
        var state = AppServices.RefreshAudioDevicePicker();
        var flyout = new MenuFlyout();
        flyout.Items.Add(Section("Audio device"));

        var defaultItem = Choice("System default", null, state.SelectedDeviceId is null);
        flyout.Items.Add(defaultItem);
        foreach (var device in state.Devices)
            flyout.Items.Add(Choice(device.Name, device.Id,
                string.Equals(state.SelectedDeviceId, device.Id, StringComparison.Ordinal)));

        if (state.SelectedDeviceId is not null
            && !state.Devices.Any(device => string.Equals(device.Id, state.SelectedDeviceId, StringComparison.Ordinal)))
            flyout.Items.Add(Section("Saved output is not in the current device list."));

        if (!string.IsNullOrWhiteSpace(state.Notice))
            flyout.Items.Add(Section(state.Notice));
        flyout.Items.Add(Section("Live: changes apply during playback. Idle: next playback."));
        flyout.Items.Add(new MenuFlyoutSeparator());
        flyout.Items.Add(Section("Available devices"));
        flyout.Items.Add(Section("Remote phone/TV playback is planned; none are available today."));
        flyout.ShowAt(anchor);
    }

    private static MenuFlyoutItem Section(string text)
    {
        var item = new MenuFlyoutItem { Text = text, IsEnabled = false };
        AutomationProperties.SetName(item, text);
        return item;
    }

    private static RadioMenuFlyoutItem Choice(string text, string? deviceId, bool selected)
    {
        var item = new RadioMenuFlyoutItem
        {
            Text = text,
            GroupName = "YomuAudioOutputDevice",
            IsChecked = selected
        };
        item.Click += (_, _) => AppServices.SelectAudioOutputDevice(deviceId);
        return item;
    }
}
