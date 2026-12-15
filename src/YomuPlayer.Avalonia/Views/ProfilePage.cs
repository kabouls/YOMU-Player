using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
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
        var profileRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
        _avatarHost = new Border { Width = 72, Height = 72, CornerRadius = new CornerRadius(36), ClipToBounds = true, Background = Ui.CardBrush };
        profileRow.Children.Add(_avatarHost);
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
        _nameText = Ui.Text("", size: 20, weight: FontWeight.SemiBold);
        texts.Children.Add(_nameText);
        _emailText = Ui.Secondary("");
        texts.Children.Add(_emailText);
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
        AddButton("Check for updates", () => Ui.Fire(CheckUpdatesAsync));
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
        BuildChangelog();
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
