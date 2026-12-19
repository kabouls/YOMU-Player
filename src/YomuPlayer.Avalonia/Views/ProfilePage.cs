using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

// Basic account page: profile, Liked Music, Google account, sign out.
public sealed class ProfilePage : UserControl
{
    private bool _subscribed;

    private readonly StackPanel _signedInPanel;
    private readonly StackPanel _signedOutPanel;
    private readonly TextBlock _nameText;
    private readonly TextBlock _emailText;
    private readonly Border _avatarHost;
    private readonly TextBlock _versionLabel;
    private readonly StackPanel _changelogPanel;
    private readonly TextBlock _updateStatusText;
    private readonly CheckBox _discordEnabledBox;
    private readonly TextBox _discordClientIdBox;
    private readonly CheckBox _lastFmEnabledBox;
    private readonly TextBox _lastFmKeyBox;
    private readonly TextBox _lastFmSecretBox;
    private readonly TextBlock _lastFmStatus;
    private readonly TextBlock _dataStatus;
    private readonly TextBox _ytCookieBox;
    private readonly TextBlock _ytCookieStatus;

    public ProfilePage()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        var pageStack = new StackPanel { Margin = new Thickness(28, 8, 28, 24), Spacing = 16 };
        scroll.Content = pageStack;
        SmoothScroll.Attach(scroll);
        pageStack.Children.Add(Ui.Text("Profile", size: 28, weight: FontWeight.SemiBold));

        _signedOutPanel = new StackPanel { Spacing = 10, IsVisible = false };
        _signedOutPanel.Children.Add(Ui.Text("You're browsing anonymously. Sign in from the Library tab to use Liked Music, your playlists and ratings."));
        _signedOutPanel.Children.Add(Ui.AccentButton("Go to Library to sign in", SignIn));
        pageStack.Children.Add(_signedOutPanel);

        _signedInPanel = new StackPanel { Spacing = 12, IsVisible = false };
        var profileRow = new Grid();
        profileRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        profileRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _avatarHost = new Border { Width = 72, Height = 72, CornerRadius = new CornerRadius(36), ClipToBounds = true, Background = Ui.CardBrush };
        profileRow.Children.Add(_avatarHost);
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2, Margin = new Thickness(16, 0, 0, 0) };
        _nameText = Ui.Text("", size: 20, weight: FontWeight.SemiBold);
        texts.Children.Add(_nameText);
        _emailText = Ui.Secondary("");
        texts.Children.Add(_emailText);
        Grid.SetColumn(texts, 1);
        profileRow.Children.Add(texts);
        _signedInPanel.Children.Add(profileRow);

        var buttons = new WrapPanel { Orientation = Orientation.Horizontal };
        void AddButton(string label, Action onClick)
        {
            var b = Ui.Button(label, onClick);
            b.Margin = new Thickness(0, 0, 8, 8);
            buttons.Children.Add(b);
        }
        AddButton("Liked Music", Liked);
        AddButton("Manage Google account", () => Ui.Fire(ManageAccountAsync));
        AddButton("Sign out", SignOut);
        _signedInPanel.Children.Add(buttons);
        _updateStatusText = Ui.Secondary("");
        _signedInPanel.Children.Add(_updateStatusText);
        pageStack.Children.Add(_signedInPanel);

        // Updates + changelog (always visible, like the WinUI page)
        var updatesPanel = new StackPanel { Spacing = 8, Margin = new Thickness(0, 12, 0, 0) };
        updatesPanel.Children.Add(Ui.Heading("Updates"));
        _versionLabel = Ui.Secondary("");
        updatesPanel.Children.Add(_versionLabel);
        updatesPanel.Children.Add(Ui.Button("Check for updates", () => Ui.Fire(CheckUpdatesAsync)));
        pageStack.Children.Add(updatesPanel);

        // Integrations + data (always visible)
        var integrations = new StackPanel { Spacing = 8, Margin = new Thickness(0, 12, 0, 0), MaxWidth = 520 };
        integrations.Children.Add(Ui.Heading("Integrations"));

        _discordEnabledBox = new CheckBox
        {
            Content = "Show what's playing on Discord (Rich Presence)",
            IsChecked = AppSettings.Current.DiscordEnabled,
            Foreground = Ui.White
        };
        _discordEnabledBox.IsCheckedChanged += (_, _) =>
        {
            AppSettings.Current.DiscordEnabled = _discordEnabledBox.IsChecked == true;
            AppSettings.Save();
        };
        integrations.Children.Add(_discordEnabledBox);

        _discordClientIdBox = new TextBox
        {
            Watermark = "Discord Application ID",
            Text = AppSettings.Current.DiscordClientId,
            MaxWidth = 340,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        _discordClientIdBox.LostFocus += (_, _) =>
        {
            AppSettings.Current.DiscordClientId = string.IsNullOrWhiteSpace(_discordClientIdBox.Text) ? null : _discordClientIdBox.Text.Trim();
            AppSettings.Save();
        };
        integrations.Children.Add(_discordClientIdBox);
        integrations.Children.Add(Ui.Secondary("Create an app at discord.com/developers/applications, copy its Application ID here. Discord desktop must be running."));

        _lastFmEnabledBox = new CheckBox
        {
            Content = "Scrobble to Last.fm",
            IsChecked = AppSettings.Current.LastFmEnabled,
            Foreground = Ui.White
        };
        _lastFmEnabledBox.IsCheckedChanged += (_, _) =>
        {
            AppSettings.Current.LastFmEnabled = _lastFmEnabledBox.IsChecked == true;
            AppSettings.Save();
        };
        integrations.Children.Add(_lastFmEnabledBox);

        _lastFmKeyBox = new TextBox
        {
            Watermark = "Last.fm API key",
            Text = AppSettings.Current.LastFmApiKey,
            MaxWidth = 340,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        _lastFmKeyBox.LostFocus += (_, _) =>
        {
            AppSettings.Current.LastFmApiKey = string.IsNullOrWhiteSpace(_lastFmKeyBox.Text) ? null : _lastFmKeyBox.Text.Trim();
            AppSettings.Save();
        };
        integrations.Children.Add(_lastFmKeyBox);

        _lastFmSecretBox = new TextBox
        {
            Watermark = "Last.fm API secret",
            PasswordChar = '\u2022',
            Text = AppSettings.Current.LastFmApiSecret,
            MaxWidth = 340,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        _lastFmSecretBox.LostFocus += (_, _) =>
        {
            AppSettings.Current.LastFmApiSecret = string.IsNullOrWhiteSpace(_lastFmSecretBox.Text) ? null : _lastFmSecretBox.Text.Trim();
            AppSettings.Save();
        };
        integrations.Children.Add(_lastFmSecretBox);
        integrations.Children.Add(Ui.Button("Connect Last.fm", () => Ui.Fire(ConnectLastFmAsync)));
        _lastFmStatus = Ui.Secondary("");
        integrations.Children.Add(_lastFmStatus);
        integrations.Children.Add(Ui.Secondary("Get a free keypair at last.fm/api/account/create. Connecting opens your browser to approve access."));

        integrations.Children.Add(Ui.Text("YouTube Music personalization (cookie)", weight: FontWeight.SemiBold));
        _ytCookieBox = new TextBox
        {
            Watermark = "Paste SAPISID cookie value or full Cookie header",
            PasswordChar = '\u2022',
            MaxWidth = 340,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        integrations.Children.Add(_ytCookieBox);
        var ytCookieButtons = new WrapPanel { Orientation = Orientation.Horizontal };
        var ytSave = Ui.Button("Save cookie", () => Ui.Fire(SaveYtCookieAsync));
        ytSave.Margin = new Thickness(0, 0, 8, 0);
        ytCookieButtons.Children.Add(ytSave);
        ytCookieButtons.Children.Add(Ui.Button("Clear", ClearYtCookie));
        integrations.Children.Add(ytCookieButtons);
        _ytCookieStatus = Ui.Secondary(AppServices.HasYtCookie
            ? "Cookie saved \u2014 Home and Radio are personalized for your account."
            : "Not connected \u2014 Home shows generic charts.");
        integrations.Children.Add(_ytCookieStatus);
        integrations.Children.Add(Ui.Secondary("In your browser, signed in at music.youtube.com: press F12 \u2192 Application \u2192 Cookies \u2192 copy the SAPISID value (or copy the full Cookie header from any music.youtube.com request in the Network tab). Stored in your system keyring, never in backups; clear it here anytime."));

        integrations.Children.Add(Ui.Heading("Your data"));
        var dataButtons = new WrapPanel { Orientation = Orientation.Horizontal };
        var backupButton = Ui.Button("Back up settings & history\u2026", () => Ui.Fire(BackupAsync));
        backupButton.Margin = new Thickness(0, 0, 8, 0);
        dataButtons.Children.Add(backupButton);
        dataButtons.Children.Add(Ui.Button("Restore from backup\u2026", () => Ui.Fire(RestoreBackupAsync)));
        integrations.Children.Add(dataButtons);
        _dataStatus = Ui.Secondary("");
        integrations.Children.Add(_dataStatus);
        integrations.Children.Add(Ui.Secondary("Backups never include your Google sign-in or integration secrets."));
        pageStack.Children.Add(integrations);

        pageStack.Children.Add(Ui.Heading("What's new"));
        _changelogPanel = new StackPanel { Spacing = 12 };
        pageStack.Children.Add(_changelogPanel);

        Content = scroll;
        DetachedFromVisualTree += (_, _) => Unsubscribe();
    }

    public void Load()
    {
        Subscribe();
        RefreshUi();
        RefreshIntegrations();
        BuildChangelog();
    }

    private void RefreshIntegrations()
    {
        var settings = AppSettings.Current;
        _discordEnabledBox.IsChecked = settings.DiscordEnabled;
        _discordClientIdBox.Text = settings.DiscordClientId;
        _lastFmEnabledBox.IsChecked = settings.LastFmEnabled;
        _lastFmKeyBox.Text = settings.LastFmApiKey;
        _lastFmSecretBox.Text = settings.LastFmApiSecret;
        _ytCookieStatus.Text = AppServices.HasYtCookie
            ? "Cookie saved \u2014 Home and Radio are personalized for your account."
            : "Not connected \u2014 Home shows generic charts.";
        _lastFmStatus.Text = string.IsNullOrWhiteSpace(settings.LastFmUsername)
            ? (string.IsNullOrWhiteSpace(settings.LastFmSessionKey) ? "Not connected." : "Connected.")
            : $"Connected as {settings.LastFmUsername}.";
    }

    private void SaveLastFmCredentialsFromBoxes()
    {
        AppSettings.Current.LastFmApiKey = string.IsNullOrWhiteSpace(_lastFmKeyBox.Text) ? null : _lastFmKeyBox.Text.Trim();
        AppSettings.Current.LastFmApiSecret = string.IsNullOrWhiteSpace(_lastFmSecretBox.Text) ? null : _lastFmSecretBox.Text.Trim();
        AppSettings.Save();
    }

    private async Task SaveYtCookieAsync()
    {
        var value = _ytCookieBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            _ytCookieStatus.Text = "Paste a SAPISID value or Cookie header first.";
            return;
        }
        AppServices.SetYtCookie(value);
        _ytCookieBox.Text = "";
        _ytCookieStatus.Text = "Verifying against your YouTube Music home\u2026";
        try
        {
            var titles = await AppServices.VerifyYtCookieAsync();
            var personalized = titles.Any(t =>
                t.Contains("Quick picks", StringComparison.OrdinalIgnoreCase)
                || t.Contains("Listen again", StringComparison.OrdinalIgnoreCase)
                || t.Contains("Your ", StringComparison.OrdinalIgnoreCase));
            _ytCookieStatus.Text = personalized
                ? "Connected \u2014 your personalized Home is active (Quick picks, mixes, and more)."
                : $"Saved. Home shelves right now: {string.Join(", ", titles.Take(3))}.";
        }
        catch (Exception e)
        {
            _ytCookieStatus.Text = "Saved, but verification failed: " + e.Message;
        }
    }

    private void ClearYtCookie()
    {
        AppServices.SetYtCookie(null);
        _ytCookieBox.Text = "";
        _ytCookieStatus.Text = "Cookie cleared \u2014 Home shows generic charts.";
    }

    private async Task ConnectLastFmAsync()
    {
        SaveLastFmCredentialsFromBoxes();
        _lastFmStatus.Text = "Opening your browser \u2014 approve access there\u2026";
        try
        {
            var name = await AppServices.LastFm.ConnectAsync();
            _lastFmStatus.Text = $"Connected as {name}.";
        }
        catch (Exception e)
        {
            _lastFmStatus.Text = e.Message;
        }
    }

    private static readonly FilePickerFileType ZipFileType = new("Zip backup") { Patterns = new[] { "*.zip" } };

    private async Task BackupAsync()
    {
        var top = TopLevel.GetTopLevel(this);
        if (top?.StorageProvider is null) return;
        var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = $"yomu-backup-{DateTime.Now:yyyyMMdd-HHmm}.zip",
            DefaultExtension = "zip",
            FileTypeChoices = new[] { ZipFileType }
        });
        var path = file?.TryGetLocalPath();
        if (path is null) return;
        try
        {
            var summary = BackupService.Create(path);
            _dataStatus.Text = $"Backup saved ({summary.Bytes / 1024} KB): {string.Join(", ", summary.Files)}.";
        }
        catch (Exception e)
        {
            _dataStatus.Text = "Backup failed: " + e.Message;
        }
    }

    private async Task RestoreBackupAsync()
    {
        var top = TopLevel.GetTopLevel(this);
        if (top?.StorageProvider is null) return;
        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = new[] { ZipFileType }
        });
        var path = files.FirstOrDefault()?.TryGetLocalPath();
        if (path is null) return;

        var confirm = await Dialogs.ConfirmAsync("Restore backup?",
            "This replaces your current settings, play history and podcast positions with the ones in the backup. Your Google sign-in is not affected.",
            primary: "Restore");
        if (confirm != DialogResult.Primary) return;

        try
        {
            var restored = BackupService.Restore(path, AppServices.PodcastResume);
            _dataStatus.Text = $"Restored: {string.Join(", ", restored)}.";
            RefreshIntegrations();
        }
        catch (Exception e)
        {
            _dataStatus.Text = "Restore failed: " + e.Message;
        }
    }

    private void Subscribe()
    {
        if (_subscribed) return;
        _subscribed = true;
        AppServices.Auth.Changed += OnAuthChanged;
    }

    private void Unsubscribe()
    {
        if (!_subscribed) return;
        _subscribed = false;
        AppServices.Auth.Changed -= OnAuthChanged;
    }

    private void OnAuthChanged() => Dispatcher.UIThread.Post(RefreshUi);

    private void RefreshUi()
    {
        var auth = AppServices.Auth;
        var signedIn = auth.IsSignedIn;
        _signedInPanel.IsVisible = signedIn;
        _signedOutPanel.IsVisible = !signedIn;
        if (!signedIn) return;

        var name = auth.Name;
        if (string.IsNullOrWhiteSpace(name))
            name = auth.Email?.Split('@')[0];
        if (string.IsNullOrWhiteSpace(name)) name = "Account";
        _nameText.Text = name;
        _emailText.Text = auth.Email ?? "";
        _avatarHost.Child = Ui.Avatar(name, auth.PhotoUrl, 72);
    }

    private void Liked() =>
        AppServices.Navigate(new PageRequest("Liked Music", PageKind.Collection, Item: AppServices.LikedMusic));

    private Task ManageAccountAsync()
    {
        SingleInstance.OpenExternal("https://myaccount.google.com/");
        return Task.CompletedTask;
    }

    private void SignOut()
    {
        AppServices.Auth.SignOut();
        RefreshUi();
    }

    private void SignIn() =>
        AppServices.Navigate(new PageRequest("Library", PageKind.Library));

    private async Task CheckUpdatesAsync()
    {
        _updateStatusText.Text = "Checking...";
        if (MainWindowInstance.Current is { } window) await window.CheckForUpdatesAsync(manual: true);
        _updateStatusText.Text = "Check complete.";
    }

    private void BuildChangelog()
    {
        _versionLabel.Text = $"{AppPaths.ProductName} {AppPaths.Version}  ·  {AppPaths.Channel}";
        _changelogPanel.Children.Clear();

        var entries = ChangelogService.Entries;
        if (entries.Count == 0)
        {
            _changelogPanel.Children.Add(Ui.Secondary("No changelog is bundled with this build."));
            return;
        }

        foreach (var entry in entries)
        {
            var block = new StackPanel { Spacing = 4 };
            block.Children.Add(Ui.Text($"Version {entry.Version}  ·  {entry.Date}  ·  {entry.Channel}", weight: FontWeight.SemiBold));
            foreach (var note in entry.Notes)
                block.Children.Add(Ui.Secondary("•  " + note));
            _changelogPanel.Children.Add(block);
        }
    }
}
