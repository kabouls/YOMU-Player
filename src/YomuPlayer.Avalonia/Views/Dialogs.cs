using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

// Modal dialogs (the Avalonia stand-in for WinUI ContentDialog): one at a time, dark chrome,
// a red primary action. The main window is the owner.
public enum DialogResult { None, Primary, Secondary }

public class DialogWindow : Window
{
    public DialogResult Result { get; private set; } = DialogResult.None;
    public bool AllowClose { get; set; } = true;

    public DialogWindow(string title, Control content, string primaryText,
        string? secondaryText = null, string closeText = "Cancel", bool primaryIsDefault = true)
    {
        Title = title;
        SizeToContent = SizeToContent.WidthAndHeight;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Ui.Brush(0xFF, 0x12, 0x12, 0x12);

        var root = new StackPanel { Margin = new Thickness(24), Spacing = 16, MinWidth = 340 };
        root.Children.Add(content);

        // WrapPanel keeps three-button rows (e.g. Clear / Cancel / Use genre) inside a narrow
        // dialog when the window is only 420px wide (Lite) or the display is scaled.
        var buttons = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        if (!string.IsNullOrEmpty(secondaryText))
        {
            var secondary = Ui.Button(secondaryText, () =>
            {
                Result = DialogResult.Secondary;
                Close();
            });
            secondary.Tag = "secondary";
            secondary.Margin = new Thickness(0, 0, 8, 4);
            buttons.Children.Add(secondary);
            SecondaryButton = secondary;
        }

        if (!string.IsNullOrEmpty(closeText))
        {
            var close = Ui.Button(closeText, () =>
            {
                Result = DialogResult.None;
                Close();
            });
            close.Margin = new Thickness(0, 0, 8, 4);
            buttons.Children.Add(close);
            CloseButton = close;
        }

        if (!string.IsNullOrEmpty(primaryText))
        {
            var primary = Ui.Button(primaryText, () => { }, accent: true);
            primary.Click += (_, _) => OnPrimaryClicked(primary);
            primary.Margin = new Thickness(0, 0, 0, 4);
            buttons.Children.Add(primary);
            PrimaryButton = primary;
            if (primaryIsDefault) primary.IsDefault = true;
        }

        root.Children.Add(buttons);
        // The scroll host lets tall dialogs (Google setup, update notes, long playlist lists) fit
        // a short owner window such as 420x360 Lite instead of clipping actions off-screen.
        Content = new ScrollViewer
        {
            Content = root,
            HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
        };
        Closing += (_, e) =>
        {
            if (AllowClose || SessionClose.AllowsImmediateClose(e)) return;
            e.Cancel = true;
        };
    }

    public Button? PrimaryButton { get; }
    public Button? SecondaryButton { get; }
    public Button? CloseButton { get; }

    // Subclasses / async flows override this: return false to keep the dialog open (validation, busy saves).
    public virtual bool OnPrimary() => true;

    private void OnPrimaryClicked(Button primary)
    {
        if (OnPrimary())
        {
            Result = DialogResult.Primary;
            Close();
        }
    }

    public async Task<DialogResult> ShowAsync(Window? owner)
    {
        var o = owner ?? Dialogs.OwnerWindow();
        if (o is not null && o != this)
        {
            // Never open a dialog larger than the owner window, so 420x360 Lite and narrow
            // desktops keep the dialog fully reachable (content scrolls within the frame).
            if (o.Bounds.Width > 0) MaxWidth = Math.Min(MaxWidth, Math.Max(360, o.Bounds.Width));
            if (o.Bounds.Height > 0) MaxHeight = Math.Min(MaxHeight, Math.Max(280, o.Bounds.Height));
            await ShowDialog(o);
        }
        else
            Show();
        return Result;
    }

    public void Finish(DialogResult result)
    {
        Result = result;
        AllowClose = true;
        Close();
    }
}

public static class Dialogs
{
    private static bool _open;

    public static Window? OwnerWindow()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            return desktop.MainWindow;
        return null;
    }

    public static bool IsOpen => _open;

    public static Task<DialogResult> ShowDialogWindowAsync(DialogWindow dialog) => Show(dialog);

    private static async Task<DialogResult> Show(DialogWindow dialog)
    {
        if (_open) return DialogResult.None;
        _open = true;
        try { return await dialog.ShowAsync(OwnerWindow()); }
        finally { _open = false; }
    }

    public static async Task<DialogResult> ConfirmAsync(string title, string body,
        string primary = "OK", string? secondary = null, string close = "Cancel", bool defaultPrimary = true)
    {
        var text = new TextBlock { Text = body, TextWrapping = TextWrapping.Wrap, MaxWidth = 460 };
        return await Show(new DialogWindow(title, text, primary, secondary, close, defaultPrimary));
    }

    public static async Task<bool> ConfirmDeletePlaylistAsync(string title) =>
        await ConfirmAsync("Delete playlist?",
            $"Delete \u201C{title}\u201D?\n\nThis removes the playlist from your YouTube Music library. The songs themselves are not deleted.",
            primary: "Delete") == DialogResult.Primary;

    public static async Task InfoAsync(string title, string body, string close = "Close")
    {
        var text = new TextBlock { Text = body, TextWrapping = TextWrapping.Wrap, MaxWidth = 460 };
        await Show(new DialogWindow(title, text, "", null, close));
    }

    // Text prompt with optional validation. Returns null on cancel.
    public static async Task<string?> PromptAsync(string title, string label, string primary = "OK",
        string initial = "", bool password = false, Func<string, string?>? validate = null)
    {
        var box = new TextBox
        {
            Text = initial,
            PasswordChar = password ? '•' : '\0',
            MinWidth = 240,
            MaxWidth = 420
        };
        var error = Ui.Secondary("", 12);
        error.Foreground = Ui.Brush(0xFF, 0xE0, 0x6A, 0x6A);
        error.IsVisible = false;
        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(Ui.Text(label));
        body.Children.Add(box);
        body.Children.Add(error);

        var dialog = new PromptDialog(title, body, box, error, primary, validate);
        var result = await Show(dialog);
        return result == DialogResult.Primary ? box.Text?.Trim() : null;
    }

    private sealed class PromptDialog : DialogWindow
    {
        private readonly TextBox _box;
        private readonly TextBlock _error;
        private readonly Func<string, string?>? _validate;

        public PromptDialog(string title, Control body, TextBox box, TextBlock error, string primary,
            Func<string, string?>? validate) : base(title, body, primary)
        {
            _box = box;
            _error = error;
            _validate = validate;
        }

        public override bool OnPrimary()
        {
            var message = _validate?.Invoke(_box.Text?.Trim() ?? "");
            if (message is not null)
            {
                _error.Text = message;
                _error.IsVisible = true;
                return false;
            }
            return true;
        }
    }

    // One-time Google Cloud OAuth client setup. Returns (clientId, clientSecret) or null.
    public static async Task<(string Id, string Secret)?> GoogleSetupAsync()
    {
        var idBox = new TextBox { MinWidth = 260, MaxWidth = 420, Watermark = "Client ID" };
        var secretBox = new TextBox { MinWidth = 260, MaxWidth = 420, Watermark = "Client secret", PasswordChar = '•' };
        var error = Ui.Secondary("", 12);
        error.Foreground = Ui.Brush(0xFF, 0xE0, 0x6A, 0x6A);
        error.IsVisible = false;

        var body = new StackPanel { Spacing = 10, MaxWidth = 420 };
        body.Children.Add(Ui.Text(
            "Create a Google Cloud OAuth client of type \u201CDesktop app\u201D, enable the YouTube Data API v3, " +
            "then paste both values here. They are stored in your system keyring and never leave this PC."));
        var credBtn = Ui.Button("Open Google Cloud Console (credentials)", () =>
            SingleInstance.OpenExternal("https://console.cloud.google.com/apis/credentials"));
        var apiBtn = Ui.Button("Open YouTube Data API library", () =>
            SingleInstance.OpenExternal("https://console.cloud.google.com/apis/library/youtube.googleapis.com"));
        body.Children.Add(credBtn);
        body.Children.Add(apiBtn);
        body.Children.Add(Ui.Text("Client ID"));
        body.Children.Add(idBox);
        body.Children.Add(Ui.Text("Client secret"));
        body.Children.Add(secretBox);
        body.Children.Add(error);

        var dialog = new GoogleSetupDialog(body, idBox, secretBox, error);
        var result = await Show(dialog);
        return result == DialogResult.Primary
            ? (idBox.Text?.Trim() ?? "", secretBox.Text?.Trim() ?? "")
            : null;
    }

    private sealed class GoogleSetupDialog : DialogWindow
    {
        private readonly TextBox _id;
        private readonly TextBox _secret;
        private readonly TextBlock _error;

        public GoogleSetupDialog(Control body, TextBox id, TextBox secret, TextBlock error)
            : base("Google sign-in setup", body, "Save")
        {
            _id = id;
            _secret = secret;
            _error = error;
        }

        public override bool OnPrimary()
        {
            var clientId = _id.Text?.Trim() ?? "";
            var clientSecret = _secret.Text?.Trim() ?? "";
            string? message = null;
            if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
                message = "Paste both the OAuth client ID and the client secret.";
            else if (!clientId.Contains(".apps.googleusercontent.com", StringComparison.OrdinalIgnoreCase))
                message = "That does not look like a Google OAuth client ID. It usually ends with .apps.googleusercontent.com.";

            if (message is not null)
            {
                _error.Text = message;
                _error.IsVisible = true;
                return false;
            }
            return true;
        }
    }

    // "This is what we found in your pasted link. Open it?"
    public static async Task<bool> LinkConfirmAsync(LinkPreview preview)
    {
        var title = preview.Kind switch
        {
            MediaKind.Song or MediaKind.Video => "Play this song?",
            MediaKind.Playlist => "Open this playlist?",
            MediaKind.Album => "Open this album?",
            MediaKind.Artist => "Open this artist?",
            _ => "Open this link?"
        };

        // Star-sized text column shrinks and wraps with the dialog instead of a fixed 320px panel
        // beside the 96px art (which used to overflow a 420px window).
        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.Children.Add(Ui.ArtBox(preview.ThumbnailUrl, 96, preview.Kind == MediaKind.Artist ? 48 : 10, 240));
        var texts = new StackPanel { Spacing = 6, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
        texts.Children.Add(Ui.Pill(Kinds.Label(preview.Kind), Kinds.Brush(preview.Kind)));
        texts.Children.Add(Ui.Text(preview.Title, size: 17, weight: FontWeight.SemiBold));
        texts.Children.Add(Ui.Secondary(preview.Detail));
        Grid.SetColumn(texts, 1);
        body.Children.Add(texts);

        var result = await Show(new DialogWindow(title, body, preview.ActionText, null, "Cancel"));
        return result == DialogResult.Primary;
    }

    // Genre picker. Primary = use selected, Secondary = clear.
    public static async Task<(DialogResult Result, MediaItem? Genre)> GenrePickerAsync(
        IReadOnlyList<MediaItem> genres, string? selectedBrowseId)
    {
        var list = new ListBox { MinHeight = 160, MaxHeight = 300, MinWidth = 240 };
        foreach (var g in genres) list.Items.Add(g.Title);
        var index = -1;
        for (var i = 0; i < genres.Count; i++)
            if (string.Equals(genres[i].BrowseId, selectedBrowseId, StringComparison.Ordinal)) index = i;
        if (index >= 0) list.SelectedIndex = index;

        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(Ui.Text(
            "Choose a YouTube Music mood or genre. This adds a manual genre row to Home; it does not change your account recommendations."));
        body.Children.Add(list);

        var result = await Show(new DialogWindow("Pick a genre", body, "Use genre", "Clear", "Cancel"));
        var genre = result == DialogResult.Primary && list.SelectedIndex >= 0
            ? genres[list.SelectedIndex]
            : null;
        return (result, genre);
    }

    // Saves tracks to an existing playlist or a new one. Returns a user-facing message on success.
    public static async Task<string?> SaveToPlaylistAsync(IReadOnlyList<Track> tracks, string? title = null)
    {
        var nameBox = new TextBox { MinWidth = 260, MaxWidth = 420, Watermark = "Or enter a name for a new playlist" };
        var list = new ListBox { MinHeight = 140, MaxHeight = 240 };
        var error = Ui.Secondary("", 12);
        error.Foreground = Ui.Brush(0xFF, 0xE0, 0x6A, 0x6A);
        error.IsVisible = false;
        var countText = tracks.Count == 1 ? "1 song" : $"{tracks.Count} songs";

        var body = new StackPanel { Spacing = 10, MaxWidth = 420 };
        body.Children.Add(Ui.Text($"Save {countText} to:"));
        body.Children.Add(list);
        body.Children.Add(new TextBlock { Text = "No playlists yet.", IsVisible = false });
        body.Children.Add(nameBox);
        body.Children.Add(error);

        var dialog = new SavePlaylistDialog(title ?? "Add to playlist", body, list, nameBox, error, tracks);
        _ = dialog.LoadAsync();
        var result = await Show(dialog);
        return result == DialogResult.Primary ? dialog.SavedMessage : null;
    }

    private sealed class SavePlaylistDialog : DialogWindow
    {
        private readonly ListBox _list;
        private readonly TextBox _name;
        private readonly TextBlock _error;
        private readonly IReadOnlyList<Track> _tracks;
        private IReadOnlyList<MediaItem> _playlists = Array.Empty<MediaItem>();
        private bool _busy;

        public string? SavedMessage { get; private set; }

        public SavePlaylistDialog(string title, Control body, ListBox list, TextBox name,
            TextBlock error, IReadOnlyList<Track> tracks)
            : base(title, body, "Save")
        {
            _list = list;
            _name = name;
            _error = error;
            _tracks = tracks;
        }

        public async Task LoadAsync()
        {
            SetBusy(true);
            try
            {
                _playlists = await AppServices.GetLibraryPlaylistsAsync();
                _list.Items.Clear();
                foreach (var p in _playlists) _list.Items.Add(p.Title);
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        public override bool OnPrimary()
        {
            if (_busy) return false;
            _ = SaveAsync();
            return false; // closes itself via Finish() on success
        }

        private async Task SaveAsync()
        {
            var name = _name.Text?.Trim() ?? "";
            var selected = _list.SelectedIndex >= 0 && _list.SelectedIndex < _playlists.Count
                ? _playlists[_list.SelectedIndex]
                : null;
            if (name.Length == 0 && selected is null)
            {
                ShowError("Choose a playlist or enter a name for a new one.");
                return;
            }

            AllowClose = false;
            SetBusy(true);
            _error.IsVisible = false;
            try
            {
                var countText = _tracks.Count == 1 ? "1 song" : $"{_tracks.Count} songs";
                if (name.Length > 0)
                {
                    var created = await AppServices.CreatePlaylistAsync(name, _tracks);
                    SavedMessage = $"Saved {countText} to \u201C{created.Title}\u201D.";
                }
                else
                {
                    await AppServices.AddToPlaylistAsync(selected!, _tracks);
                    SavedMessage = $"Saved {countText} to \u201C{selected!.Title}\u201D.";
                }
                Finish(DialogResult.Primary);
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
            finally
            {
                AllowClose = true;
                SetBusy(false);
            }
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            _list.IsEnabled = !busy;
            _name.IsEnabled = !busy;
            if (PrimaryButton is { } primary) primary.IsEnabled = !busy;
        }

        private void ShowError(string message)
        {
            _error.Text = message;
            _error.IsVisible = true;
        }
    }

    // Update dialog: downloads in the background while reporting progress, then restarts into the new build.
    public static async Task ShowUpdateAsync(UpdateInfo info, Func<Task> closeForUpdate)
    {
        var progress = new ProgressBar { Minimum = 0, Maximum = 100, Value = 0, IsVisible = false };
        var status = Ui.Secondary("", size: 12);
        status.IsVisible = false;

        var body = new StackPanel { Spacing = 10, MaxWidth = 440 };
        body.Children.Add(Ui.Text($"Version {info.Version}", size: 17, weight: FontWeight.SemiBold));
        body.Children.Add(Ui.Secondary(
            $"{AppPaths.ProductName}  ·  {info.Channel} channel  ·  {info.Published.LocalDateTime:g}"));
        var notes = new TextBlock
        {
            Text = info.Notes.Count > 0 ? info.NotesText : "No release notes were provided.",
            TextWrapping = TextWrapping.Wrap
        };
        body.Children.Add(notes);
        body.Children.Add(progress);
        body.Children.Add(status);

        var dialog = new UpdateDialogWindow(body, info, progress, status, closeForUpdate);
        await Show(dialog);
    }

    private sealed class UpdateDialogWindow : DialogWindow
    {
        private readonly UpdateInfo _info;
        private readonly ProgressBar _progress;
        private readonly TextBlock _status;
        private readonly Func<Task> _closeForUpdate;
        private bool _busy;
        private CancellationTokenSource? _cts;

        public UpdateDialogWindow(Control body, UpdateInfo info, ProgressBar progress, TextBlock status, Func<Task> closeForUpdate)
            : base("Update available", body, "Download & install", null, "Later")
        {
            _info = info;
            _progress = progress;
            _status = status;
            _closeForUpdate = closeForUpdate;
        }

        public override bool OnPrimary()
        {
            if (_busy) return false;
            _ = DownloadAsync();
            return false;
        }

        private async Task DownloadAsync()
        {
            _busy = true;
            AllowClose = false;
            if (PrimaryButton is { } primary)
            {
                primary.IsEnabled = false;
                primary.Content = "Downloading…";
            }
            if (CloseButton is { } close) close.Content = "Cancel";
            _progress.IsVisible = true;
            _progress.Value = 0;
            _status.IsVisible = true;
            _status.Text = "Downloading update…";

            try
            {
                _cts = new CancellationTokenSource();
                long downloadedBytes = 0;
                var result = await UpdateService.DownloadAndInstallAsync(
                    _info, new Progress<UpdateDownloadProgress>(p =>
                    {
                        downloadedBytes = p.Bytes;
                        _progress.Value = p.Fraction * 100;
                        var downloadedMb = p.Bytes / 1048576.0;
                        _status.Text = p.Total > 0
                            ? $"Downloading update… {p.Fraction:P0}  ·  {downloadedMb:0.0} / {p.Total / 1048576.0:0.0} MB"
                            : $"Downloading update… {downloadedMb:0.0} MB";
                    }), _cts.Token);

                if (result == UpdateLaunchResult.ExitApp)
                {
                    _status.Text = downloadedBytes > 0
                        ? $"Downloaded {downloadedBytes / 1048576.0:0.0} MB. Restarting YOMU Player…"
                        : "Update ready. Restarting YOMU Player…";
                    AllowClose = true;
                    Finish(DialogResult.Primary);
                    await _closeForUpdate();
                }
            }
            catch (OperationCanceledException)
            {
                _status.Text = "Update cancelled.";
                Reset();
            }
            catch (Exception e)
            {
                _status.Text = "Update failed: " + e.Message;
                Reset();
            }
            finally
            {
                AllowClose = true;
            }
        }

        private void Reset()
        {
            _busy = false;
            if (PrimaryButton is { } primary)
            {
                primary.Content = "Download & install";
                primary.IsEnabled = true;
            }
            if (CloseButton is { } close) close.Content = "Later";
            _progress.IsVisible = false;
        }
    }
}
