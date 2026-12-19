using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

// Account entry point: profile, playlists, and local listening history.
public sealed class LibraryPage : UserControl
{
    private CancellationTokenSource? _signInCts;
    private bool _loading;
    private bool _subscribed;

    private readonly StackPanel _signedOutPanel;
    private readonly StackPanel _signedInPanel;
    private readonly Button _signInButton;
    private readonly Button _cancelSignInButton;
    private readonly ProgressBar _signInBusy;
    private readonly TextBlock _signInStatus;
    private readonly Button _resetClientLink;
    private readonly TextBlock _nameText;
    private readonly TextBlock _emailText;
    private readonly Border _avatarHost;
    private readonly WrapPanel _playlistsHost = new();
    private readonly TextBlock _playlistsEmpty;
    private readonly WrapPanel _historyHost = new();
    private readonly List<Border> _historyCards = new();
    private readonly TextBlock _historyEmpty;

    public LibraryPage()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        var pageStack = new StackPanel
        {
            Margin = new Thickness(28, 8, 28, 24),
            Spacing = 18,
            MaxWidth = 920,
            HorizontalAlignment = HorizontalAlignment.Left
        };
        scroll.Content = pageStack;
        SmoothScroll.Attach(scroll);
        pageStack.Children.Add(Ui.Text("Library", size: 28, weight: FontWeight.SemiBold));

        // Signed out
        _signedOutPanel = new StackPanel { Spacing = 12, MaxWidth = 640, HorizontalAlignment = HorizontalAlignment.Left };
        _signedOutPanel.Children.Add(Ui.Secondary(
            "Sign in with your Google account to see your liked songs, playlists and recommendations."));
        var signInRow = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _signInButton = Ui.AccentButton("Sign in with Google", () => Ui.Fire(SignInAsync));
        _signInButton.Margin = new Thickness(0, 0, 12, 8);
        signInRow.Children.Add(_signInButton);
        _signInBusy = new ProgressBar { IsIndeterminate = true, Width = 24, Height = 24, IsVisible = false };
        _signInBusy.Margin = new Thickness(0, 0, 12, 8);
        signInRow.Children.Add(_signInBusy);
        _cancelSignInButton = Ui.Button("Cancel", CancelSignIn);
        _cancelSignInButton.Margin = new Thickness(0, 0, 0, 8);
        _cancelSignInButton.IsVisible = false;
        signInRow.Children.Add(_cancelSignInButton);
        _signedOutPanel.Children.Add(signInRow);
        _signInStatus = Ui.Secondary("");
        _signedOutPanel.Children.Add(_signInStatus);

        var howBorder = new Border
        {
            Background = Ui.CardBrush,
            BorderBrush = Ui.Brush(0xFF, 0x2A, 0x2A, 0x2A),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14)
        };
        var howStack = new StackPanel { Spacing = 4 };
        howStack.Children.Add(Ui.Text("How sign-in works", weight: FontWeight.SemiBold));
        howStack.Children.Add(Ui.Secondary(
            "Press the button: your default browser opens Google's page, reuses the session you are already signed in to, and returns here. No password is typed into this app. Release builds include the app's Google client, so no Google Cloud setup is needed; source builds ask for one once.", size: 12));
        howBorder.Child = howStack;
        _signedOutPanel.Children.Add(howBorder);

        _resetClientLink = new Button
        {
            Content = new TextBlock
            {
                Text = "Use different Google app credentials (advanced)",
                Foreground = Ui.Brush(0xFF, 0x7A, 0xB8, 0xFF)
            },
            Padding = new Thickness(0),
            MinHeight = 0,
            Background = Ui.Transparent,
            BorderThickness = new Thickness(0)
        };
        _resetClientLink.Click += (_, _) => ResetClient();
        _resetClientLink.IsVisible = false;
        _signedOutPanel.Children.Add(_resetClientLink);
        pageStack.Children.Add(_signedOutPanel);

        // Signed in
        _signedInPanel = new StackPanel { Spacing = 16, IsVisible = false };
        var profileRow = new Grid();
        profileRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        profileRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _avatarHost = new Border { Width = 56, Height = 56, CornerRadius = new CornerRadius(28), ClipToBounds = true, Background = Ui.CardBrush };
        profileRow.Children.Add(_avatarHost);
        var profileTexts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2, Margin = new Thickness(14, 0, 0, 0) };
        _nameText = Ui.Text("", size: 20, weight: FontWeight.SemiBold);
        profileTexts.Children.Add(_nameText);
        _emailText = Ui.Secondary("", size: 12);
        profileTexts.Children.Add(_emailText);
        Grid.SetColumn(profileTexts, 1);
        profileRow.Children.Add(profileTexts);
        _signedInPanel.Children.Add(profileRow);

        var accountButtons = new WrapPanel { Orientation = Orientation.Horizontal };
        var likedButton = Ui.AccentButton("Liked songs", LikedSongs);
        likedButton.Margin = new Thickness(0, 0, 10, 8);
        accountButtons.Children.Add(likedButton);
        var signOutButton = Ui.Button("Sign out", SignOut);
        signOutButton.Margin = new Thickness(0, 0, 0, 8);
        accountButtons.Children.Add(signOutButton);
        _signedInPanel.Children.Add(accountButtons);

        var playlistsHeader = new Grid();
        playlistsHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        playlistsHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        playlistsHeader.Children.Add(Ui.Heading("Your playlists"));
        var newPlaylist = Ui.Button("New playlist", () => Ui.Fire(NewPlaylistAsync));
        newPlaylist.Margin = new Thickness(12, 0, 0, 0);
        Grid.SetColumn(newPlaylist, 1);
        playlistsHeader.Children.Add(newPlaylist);
        _signedInPanel.Children.Add(playlistsHeader);

        _signedInPanel.Children.Add(_playlistsHost);
        _playlistsEmpty = Ui.Secondary("No playlists yet. Create one above.");
        _playlistsEmpty.IsVisible = false;
        _signedInPanel.Children.Add(_playlistsEmpty);

        var historyHeader = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        historyHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        historyHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        historyHeader.Children.Add(Ui.Heading("Recently played"));
        var clearHistory = Ui.Button("Clear", () => Ui.Fire(ClearHistoryAsync));
        clearHistory.Margin = new Thickness(12, 0, 0, 0);
        Grid.SetColumn(clearHistory, 1);
        historyHeader.Children.Add(clearHistory);
        _signedInPanel.Children.Add(historyHeader);
        _signedInPanel.Children.Add(Ui.Secondary("Local to this PC — not synced with your YouTube account history.", size: 12));
        _signedInPanel.Children.Add(_historyHost);
        _historyEmpty = Ui.Secondary("Nothing played yet.");
        _historyEmpty.IsVisible = false;
        _signedInPanel.Children.Add(_historyEmpty);
        _signedInPanel.Children.Add(Ui.Secondary(
            "Your library is loaded from your Google account. Playlists open in the normal browse view; liked songs open as a collection you can play or shuffle."));
        pageStack.Children.Add(_signedInPanel);

        _historyHost.SizeChanged += (_, e) => UpdateHistoryWidths(e.NewSize.Width);
        Content = scroll;
        DetachedFromVisualTree += (_, _) =>
        {
            Unsubscribe();
            _signInCts?.Cancel();
        };
    }

    public void Load()
    {
        Subscribe();
        RefreshUi();
    }

    private void Subscribe()
    {
        if (_subscribed) return;
        _subscribed = true;
        AppServices.Auth.Changed += OnAuthChanged;
        AppServices.LibraryChanged += OnLibraryChanged;
        PlaybackHistory.Changed += OnHistoryChanged;
    }

    private void Unsubscribe()
    {
        if (!_subscribed) return;
        _subscribed = false;
        AppServices.Auth.Changed -= OnAuthChanged;
        AppServices.LibraryChanged -= OnLibraryChanged;
        PlaybackHistory.Changed -= OnHistoryChanged;
    }

    private void OnAuthChanged() => Dispatcher.UIThread.Post(RefreshUi);
    private void OnLibraryChanged() => Dispatcher.UIThread.Post(() => Ui.Fire(LoadLibraryAsync));
    private void OnHistoryChanged() => Dispatcher.UIThread.Post(FillHistory);

    private void RefreshUi()
    {
        var auth = AppServices.Auth;
        var signedIn = auth.IsSignedIn;

        _signedOutPanel.IsVisible = !signedIn;
        _signedInPanel.IsVisible = signedIn;

        if (signedIn)
        {
            _nameText.Text = string.IsNullOrWhiteSpace(auth.Name) ? "Signed in" : auth.Name;
            _emailText.Text = auth.Email ?? "";
            _emailText.IsVisible = !string.IsNullOrWhiteSpace(_emailText.Text);
            _avatarHost.Child = Ui.Avatar(_nameText.Text, auth.PhotoUrl, 56);
            Ui.Fire(LoadLibraryAsync);
        }
        else
        {
            _playlistsHost.Children.Clear();
            _historyHost.Children.Clear();
            _historyCards.Clear();
            _playlistsEmpty.IsVisible = false;
            _historyEmpty.IsVisible = false;
            _resetClientLink.IsVisible = auth.HasClient;
            if (string.IsNullOrEmpty(_signInStatus.Text))
                _signInStatus.Text = auth.HasClient ? "" : "One-time Google Cloud setup is needed first.";
        }
    }

    private async Task LoadLibraryAsync()
    {
        if (_loading || !AppServices.Auth.IsSignedIn) return;
        _loading = true;
        try
        {
            var playlists = await AppServices.GetLibraryPlaylistsAsync();
            _playlistsHost.Children.Clear();
            foreach (var playlist in playlists)
            {
                var host = new Border { Margin = new Thickness(0, 0, 8, 8), Child = Ui.Card(playlist) };
                _playlistsHost.Children.Add(host);
            }
            _playlistsEmpty.IsVisible = _playlistsHost.Children.Count == 0;
            FillHistory();
        }
        catch (Exception ex)
        {
            AppServices.ReportError(ex.Message);
        }
        finally
        {
            _loading = false;
        }
    }

    private void FillHistory()
    {
        _historyHost.Children.Clear();
        _historyCards.Clear();
        foreach (var entry in PlaybackHistory.Items.Where(e => !AppServices.IsDisliked(e.VideoId)).Take(20))
        {
            var track = PlaybackHistory.ToTrack(entry);
            var subtitle = string.IsNullOrWhiteSpace(entry.Album) ? entry.Artists : $"{entry.Artists} • {entry.Album}";
            var item = new MediaItem(MediaKind.Song, entry.Title, subtitle,
                entry.ThumbnailUrl, VideoId: entry.VideoId, Track: track);
            var host = new Border { Margin = new Thickness(0, 0, 12, 4), Child = Ui.ListRow(item) };
            _historyCards.Add(host);
            _historyHost.Children.Add(host);
        }
        UpdateHistoryWidths(_historyHost.Bounds.Width);
        _historyEmpty.IsVisible = _historyHost.Children.Count == 0;
    }

    private void UpdateHistoryWidths(double available)
    {
        if (available <= 0 || _historyCards.Count == 0) return;
        var columns = available >= 760 ? 2 : 1;
        const double gap = 12;
        var width = (available - columns * gap) / columns;
        if (width <= 0) return;
        foreach (var card in _historyCards) card.Width = width;
    }

    private async Task NewPlaylistAsync()
    {
        try
        {
            var name = await Dialogs.PromptAsync("New playlist", "Playlist name", "Create",
                validate: s => string.IsNullOrWhiteSpace(s) ? "Enter a playlist name." : null);
            if (name is null) return;
            await AppServices.CreatePlaylistAsync(name);
            await LoadLibraryAsync();
        }
        catch (Exception ex)
        {
            AppServices.ReportError(ex.Message);
        }
    }

    private async Task ClearHistoryAsync()
    {
        var result = await Dialogs.ConfirmAsync("Clear local history?",
            "This clears the play history stored on this PC. Your YouTube account history is not touched.",
            primary: "Clear", defaultPrimary: false);
        if (result == DialogResult.Primary)
        {
            PlaybackHistory.Clear();
            FillHistory();
        }
    }

    private async Task SignInAsync()
    {
        var auth = AppServices.Auth;

        if (!auth.HasClient)
        {
            var setup = await Dialogs.GoogleSetupAsync();
            if (setup is null) return;
            try
            {
                auth.ConfigureClient(setup.Value.Id, setup.Value.Secret);
            }
            catch (Exception ex)
            {
                _signInStatus.Text = "Could not store the Google app credentials: " + ex.Message;
                AppServices.ReportError(_signInStatus.Text);
                return;
            }
        }

        _signInCts?.Cancel();
        var cts = _signInCts = new CancellationTokenSource();
        SetBusy(true, "Opening your default browser…");

        // If the browser doesn't appear (some opener setups silently do nothing), the link is on
        // the clipboard and named in the status line so it can be pasted into any browser manually;
        // the loopback listener accepts the redirect either way.
        auth.BrowserOpening = authUrl =>
        {
            _signInStatus.Text = "Waiting for your browser… If no tab opened, the sign-in link was copied to your clipboard — paste it into your browser.";
            Ui.Fire(async () =>
            {
                if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
                    await clipboard.SetTextAsync(authUrl);
            });
        };

        try
        {
            await auth.SignInAsync(cts.Token);
            _signInStatus.Text = "Signed in.";
        }
        catch (OperationCanceledException)
        {
            _signInStatus.Text = "Sign-in was cancelled or timed out. Press Sign in to try again.";
        }
        catch (Exception ex)
        {
            _signInStatus.Text = ex.Message;
            AppServices.ReportError(ex.Message);
        }
        finally
        {
            if (_signInCts == cts)
            {
                _signInCts = null;
                auth.BrowserOpening = null;
                SetBusy(false, _signInStatus.Text ?? "");
            }
        }

        RefreshUi();
    }

    private void CancelSignIn()
    {
        _signInCts?.Cancel();
        _signInStatus.Text = "Cancelling…";
    }

    private void SetBusy(bool busy, string status)
    {
        _signInButton.IsEnabled = !busy;
        _cancelSignInButton.IsVisible = busy;
        _signInBusy.IsVisible = busy;
        if (!string.IsNullOrWhiteSpace(status)) _signInStatus.Text = status;
    }

    private void LikedSongs() =>
        AppServices.Navigate(new PageRequest("Liked Music", PageKind.Collection, Item: AppServices.LikedMusic));

    private void SignOut()
    {
        AppServices.Auth.SignOut();
        _signInStatus.Text = "Signed out.";
        RefreshUi();
    }

    private void ResetClient()
    {
        AppServices.Auth.ResetAll();
        _signInStatus.Text = "Google app credentials cleared. Press Sign in to set them up again.";
        RefreshUi();
    }
}
