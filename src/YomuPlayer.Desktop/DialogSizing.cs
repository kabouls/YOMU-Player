using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace YomuPlayer.Desktop;

// Keeps a dialog's content within the current window, including when the window is resized while open.
public static class DialogSizing
{
    public static void Fit(ContentDialog dialog, FrameworkElement body, Action<Size> apply)
    {
        XamlRoot? root = null;

        void Apply()
        {
            if (root is not null) apply(root.Size);
        }

        void OnChanged(XamlRoot sender, XamlRootChangedEventArgs args) => Apply();

        dialog.Loaded += (_, _) =>
        {
            root = body.XamlRoot ?? dialog.XamlRoot;
            if (root is null) return;
            root.Changed -= OnChanged;
            root.Changed += OnChanged;
            Apply();
        };
        dialog.Closed += (_, _) =>
        {
            if (root is not null) root.Changed -= OnChanged;
            root = null;
        };
    }
}
