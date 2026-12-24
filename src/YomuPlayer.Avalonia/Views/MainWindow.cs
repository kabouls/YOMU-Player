using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using YomuPlayer.Avalonia.Auth;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

public static class MainWindowInstance
{
    public static MainWindow? Current { get; set; }
}

// The main window: title bar with search, library sidebar, page host, player bar, and Lite mode.
// Navigation is an explicit back/forward history (top-level sidebar picks reset it), exactly like the WinUI Frame.
public sealed partial class MainWindow : Window
{
    private static string? _pendingExternal;

    private readonly Grid _rootGrid;
    private readonly Button _menuButton;
    private readonly Button _updateChip;
    private readonly Button _backButton;
    private readonly TextBlock _wordmark;
    private readonly Button _liteExitButton;
    private readonly TextBox _searchBox;
    private readonly Popup _suggestPopup;
    private readonly Border _suggestBorder;
    private readonly StackPanel _suggestHost;
    private readonly Button _profileButton;
    private readonly Border _profileAvatarHost;
    private readonly Button _liteButton;
    private Button _liteDevicesButton = null!;
    private readonly StackPanel _titleLeft;
    private readonly StackPanel _titleRight;

    private readonly Border _sidebar;
    private readonly StackPanel _sidebarStack;
    private readonly StackPanel _libraryPlaylistsHost = new();
    private readonly Button _homeNav;
    private readonly Button _exploreNav;
    private readonly Button _libraryNav;
    private readonly TextBlock _libraryHeader;
    private readonly Button _newPlaylistNav;
    private readonly Button _likedMusicNav;
    private bool _sidebarCollapsed;

    private readonly Grid _contentHost;
    private Control? _currentPageControl;
    private readonly Border _errorBar;
    private readonly TextBlock _errorBarText;

    private readonly PlayerBar _bar;
    private readonly MprisService _mpris;
    private readonly TrackNotifier _trackNotifier;
    private readonly GlobalShortcutsService _globalShortcuts;
    private readonly DiscordPresenceService _discord;

    private PageRequest? _currentRequest;
    private readonly Stack<PageRequest> _backStack = new();
    private readonly Stack<PageRequest> _forwardStack = new();
    private HomePage? _homePage;
    private bool _isPlayerOpen;

    private CancellationTokenSource? _suggestCts;
    private string _lastSearchText = "";

    // Lite mode state
    private bool _lite;
    private bool _allowClose;
    private bool _initialized;
    private Size _savedSize;
    private PixelPoint _savedPosition;
    private bool _maximizedBeforeLite;
    private string? _liteTrackId;
    private string? _liteRatingTrackId;
    private TrackRating _liteRating;
    private CancellationTokenSource? _liteRatingCts;
    private Grid _litePanel;
    private TextBlock _liteTitle = null!;
    private TextBlock _liteArtist = null!;
    private global::Avalonia.Controls.Shapes.Path _litePlayIcon = null!;
    private ToggleButton _liteShuffle = null!;
    private Button _liteRepeatButton = null!;
    private global::Avalonia.Controls.Shapes.Path _liteRepeatIcon = null!;
    private Button _liteLikeButton = null!;
    private global::Avalonia.Controls.Shapes.Path _liteLikeIcon = null!;
    private Button _liteDislikeButton = null!;
    private global::Avalonia.Controls.Shapes.Path _liteDislikeIcon = null!;
    private global::Avalonia.Controls.Shapes.Path _liteVolumeIcon = null!;
    private Slider _liteVolume = null!;
    private TextBlock _liteVolumeText = null!;
    private readonly StackPanel _liteQueueHost = new();
    private string? _liteQueueKey;
    private bool _liteVolumeSync;

    private UpdateInfo? _availableUpdate;
    private int _sidebarVersion;

    public MainWindow()
    {
        Title = AppPaths.ProductName;
        Background = Ui.Brush(0xFF, 0x00, 0x00, 0x00);
        MinWidth = 640;
        MinHeight = 480;
        try
        {
            if (File.Exists(AppPaths.AppIconPath))
                Icon = new WindowIcon(new global::Avalonia.Media.Imaging.Bitmap(AppPaths.AppIconPath));
        }
        catch { /* cosmetic */ }

        // Service wiring that pages rely on.
        AppServices.ConfirmLink = preview => Dialogs.LinkConfirmAsync(preview);
        GoogleAuth.BringToFront = () => Dispatcher.UIThread.Post(() => { Activate(); });

        _rootGrid = new Grid();
        _rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) });
        _rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Content = _rootGrid;

        // ---------- title bar ----------
        var titleBar = new Grid { Margin = new Thickness(6, 0, 12, 0) };
        titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetRow(titleBar, 0);
        _rootGrid.Children.Add(titleBar);

        _titleLeft = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        _menuButton = Ui.IconButton("menu", ToggleSidebar, tooltip: "Menu", size: 44);
        _titleLeft.Children.Add(_menuButton);

        _updateChip = new Button
        {
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children =
                {
                    Icons.Create("download", 14),
                    new TextBlock { Text = "Update available", FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = Ui.White, VerticalAlignment = VerticalAlignment.Center }
                }
            },
            Height = 32,
            Padding = new Thickness(12, 0),
            Margin = new Thickness(6, 0, 2, 0),
            CornerRadius = new CornerRadius(16),
            Background = Ui.Brush(0x33, 0xE0, 0x00, 0x2D),
            BorderThickness = new Thickness(1),
            BorderBrush = Ui.Brush(0x66, 0xE0, 0x00, 0x2D),
            Foreground = Ui.White,
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false
        };
        ToolTip.SetTip(_updateChip, "Update available");
        _updateChip.Click += (_, _) => Ui.Fire(UpdateChipClickedAsync);
        _titleLeft.Children.Add(_updateChip);

        _backButton = Ui.IconButton("arrow_back", GoBack, tooltip: "Back", size: 44);
        _backButton.IsVisible = false;
        _titleLeft.Children.Add(_backButton);

        _wordmark = Ui.Text(AppPaths.ProductName, weight: FontWeight.SemiBold);
        _wordmark.VerticalAlignment = VerticalAlignment.Center;
        _wordmark.Margin = new Thickness(8, 0, 0, 0);
        _titleLeft.Children.Add(_wordmark);
        titleBar.Children.Add(_titleLeft);

        _liteExitButton = Ui.IconTextButton("arrow_back", "Back to normal mode", ExitLite);
        _liteExitButton.VerticalAlignment = VerticalAlignment.Center;
        _liteExitButton.Margin = new Thickness(10, 0, 0, 0);
        _liteExitButton.IsVisible = false;
        titleBar.Children.Add(_liteExitButton);

        _searchBox = new TextBox
        {
            Watermark = "Search, or paste a YouTube Music link  ( / )",
            MinWidth = 0,
            MaxWidth = 560,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            CornerRadius = new CornerRadius(18),
            Background = Ui.Brush(0xFF, 0x1A, 0x1A, 0x1A)
        };
        ToolTip.SetTip(_searchBox, "Search, or paste a YouTube Music link");
        _searchBox.TextChanged += SearchBox_TextChanged;
        _searchBox.KeyDown += SearchBox_KeyDown;
        var searchHost = new Grid { Margin = new Thickness(16, 0) };
        Grid.SetColumn(searchHost, 1);
        searchHost.Children.Add(_searchBox);
        searchHost.SizeChanged += (_, e) =>
        {
            if (e.NewSize.Width > 0)
                _searchBox.Width = Math.Min(560, e.NewSize.Width);
        };
        titleBar.Children.Add(searchHost);

        _suggestHost = new StackPanel { Spacing = 2 };
        _suggestBorder = new Border
        {
            Background = Ui.Brush(0xFF, 0x18, 0x18, 0x18),
            BorderBrush = Ui.Brush(0xFF, 0x2A, 0x2A, 0x2A),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(6),
            Child = new ScrollViewer
            {
                Content = _suggestHost,
                MaxHeight = 380,
                VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
            }
        };
        _suggestPopup = new Popup
        {
            PlacementTarget = _searchBox,
            Placement = PlacementMode.Bottom,
            IsLightDismissEnabled = true,
            Child = _suggestBorder,
            MinWidth = 240,
            MaxWidth = 560
        };

        _titleRight = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        _titleRight.Margin = new Thickness(8, 0, 0, 0);
        Grid.SetColumn(_titleRight, 2);
        _profileAvatarHost = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), ClipToBounds = true, Background = Ui.CardBrush };
        _profileButton = new Button
        {
            Content = _profileAvatarHost,
            Width = 36,
            Height = 36,
            MinWidth = 0,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(18),
            Background = Ui.Transparent,
            BorderThickness = new Thickness(0),
            IsVisible = false
        };
        ToolTip.SetTip(_profileButton, "Account and sign out");
        _profileButton.Click += (_, _) =>
            AppServices.Navigate(new PageRequest("Profile", PageKind.Profile));
        _titleRight.Children.Add(_profileButton);

        _liteButton = Ui.AccentButton("Lite mode", () => Ui.Fire(LiteButtonClickedAsync), tooltip: "Lite mode: tiny window, lowest memory use");
        _liteButton.Height = 32;
        _liteButton.CornerRadius = new CornerRadius(16);
        _titleRight.Children.Add(_liteButton);
        titleBar.Children.Add(_titleRight);

        // ---------- sidebar + content ----------
        var middle = new Grid();
        Grid.SetRow(middle, 1);
        _rootGrid.Children.Add(middle);
        middle.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
        middle.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _sidebar = new Border { Background = Ui.Brush(0xFF, 0x0A, 0x0A, 0x0A), Padding = new Thickness(8, 8, 8, 8) };
        middle.Children.Add(_sidebar);
        var sidebarScroll = new ScrollViewer { VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        _sidebar.Child = sidebarScroll;
        _sidebarStack = new StackPanel { Spacing = 2 };
        sidebarScroll.Content = _sidebarStack;
        SmoothScroll.Attach(sidebarScroll);

        _homeNav = NavButton("home", "Home", () => Navigate(new PageRequest("Home", PageKind.Home, "FEmusic_home"), top: true));
        _exploreNav = NavButton("explore", "Explore", () => Navigate(new PageRequest("Explore", PageKind.Browse, "FEmusic_explore"), top: true));
        _libraryNav = NavButton("library_music", "Library", () => Navigate(new PageRequest("Library", PageKind.Library), top: true));
        _sidebarStack.Children.Add(_homeNav);
        _sidebarStack.Children.Add(_exploreNav);
        _sidebarStack.Children.Add(_libraryNav);

        _libraryHeader = Ui.Secondary("YOUR LIBRARY", size: 11);
        _libraryHeader.Margin = new Thickness(10, 16, 0, 4);
        _libraryHeader.IsVisible = false;
        _sidebarStack.Children.Add(_libraryHeader);

        _newPlaylistNav = NavButton("playlist_add", "New playlist", () => Ui.Fire(CreatePlaylistAsync));
        _newPlaylistNav.IsVisible = false;
        _sidebarStack.Children.Add(_newPlaylistNav);

        _likedMusicNav = NavButton("favorite", "Liked Music", () =>
            Navigate(new PageRequest("Liked Music", PageKind.Collection, Item: AppServices.LikedMusic), top: true));
        _likedMusicNav.IsVisible = false;
        _sidebarStack.Children.Add(_likedMusicNav);

        _sidebarStack.Children.Add(_libraryPlaylistsHost);

        _contentHost = new Grid();
        Grid.SetColumn(_contentHost, 1);
        middle.Children.Add(_contentHost);

        _errorBarText = Ui.Text("", size: 13);
        var errorClose = Ui.IconButton("close", HideErrorBar, tooltip: "Dismiss", size: 28, iconSize: 18);
        var errorRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        errorRow.Children.Add(_errorBarText);
        errorRow.Children.Add(errorClose);
        _errorBar = new Border
        {
            Child = errorRow,
            Background = Ui.Brush(0xFF, 0x5A, 0x1A, 0x1A),
            BorderBrush = Ui.Brush(0xFF, 0x8A, 0x2A, 0x2A),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 8),
            Margin = new Thickness(0, 8, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            MaxWidth = 640,
            IsVisible = false,
            ZIndex = 10
        };
        _contentHost.Children.Add(_errorBar);

        // ---------- player bar ----------
        _bar = new PlayerBar();
        Grid.SetRow(_bar, 2);
        _rootGrid.Children.Add(_bar);

        // ---------- lite panel ----------
        _litePanel = BuildLitePanel();
        Grid.SetRow(_litePanel, 1);
        Grid.SetRowSpan(_litePanel, 2);
        _litePanel.IsVisible = false;
        _rootGrid.Children.Add(_litePanel);

        // ---------- services / events ----------
        _bar.OpenPlayerRequested += tab => OpenPlayer(tab);
        _bar.TogglePlayerRequested += TogglePlayer;
        _bar.Ticked += () =>
        {
            _mpris?.Sync();
            AppServices.LastFm.Tick(AppServices.Player);
            AppServices.PodcastResume.Tick();
            if (_lite) UpdateLite();
        };

        AppServices.NavigateRequested += r =>
            Dispatcher.UIThread.Post(() => Navigate(r, top: false));
        AppServices.PlayerRequested += tab =>
            Dispatcher.UIThread.Post(() => OpenPlayer(tab));
        AppServices.ErrorRaised += m => Dispatcher.UIThread.Post(() => ShowError(m));
        AppServices.InfoRaised += m => Dispatcher.UIThread.Post(() => ShowInfo(m));
        AppServices.Auth.Changed += () => Dispatcher.UIThread.Post(() =>
        {
            UpdateProfileButton();
            if (_lite)
            {
                _liteRatingTrackId = null;
                UpdateLite();
            }
            Ui.Fire(RefreshSidebarLibraryAsync);
        });
        AppServices.RatingChanged += (videoId, rating) => Dispatcher.UIThread.Post(() =>
        {
            if (_lite && _liteRatingTrackId == videoId)
            {
                _liteRating = rating;
                UpdateLiteRating();
            }
            if (_lite) UpdateLiteQueue();
        });
        AppServices.LibraryChanged += () =>
            Dispatcher.UIThread.Post(() => Ui.Fire(RefreshSidebarLibraryAsync));
        AppServices.Player.TrackChanged += t => Dispatcher.UIThread.Post(() =>
        {
            Title = t is null ? AppPaths.ProductName : $"{t.Title} - {t.ArtistLine}";
            if (_lite) UpdateLite();
        });
        AppServices.Player.Queue.Changed += () => Dispatcher.UIThread.Post(() =>
        {
            if (_lite) UpdateLiteQueue();
        });
        AppServices.Player.VolumeChanged += _ => Dispatcher.UIThread.Post(SyncLiteVolume);
        UpdateService.UpdateAvailable += info =>
            Dispatcher.UIThread.Post(() => ShowUpdateChip(info));

        _mpris = new MprisService(AppServices.Player);
        _trackNotifier = new TrackNotifier(AppServices.Player);
        _globalShortcuts = new GlobalShortcutsService(AppServices.Player);
        _discord = new DiscordPresenceService(AppServices.Player);
        Topmost = AppSettings.Current.KeepOnTop;

        SizeChanged += (_, e) => ApplyWindowLayout(e.NewSize.Width);
        ApplyWindowState();
        _initialized = true;
        SyncLiteVolume();
        UpdateProfileButton();

        KeyDown += Root_KeyDown;
        PointerPressed += Root_PointerPressed;
        Closing += MainWindow_Closing;
        Closed += (_, _) =>
        {
            SaveWindowState();
            MemoryTrimmer.Stop();
            _mpris?.Dispose();
            _trackNotifier?.Dispose();
            _globalShortcuts?.Dispose();
            _discord?.Dispose();
            AppServices.Shutdown();
            SingleInstance.Release();
            if (ReferenceEquals(MainWindowInstance.Current, this)) MainWindowInstance.Current = null;
        };
        Opened += (_, _) =>
        {
            MainWindowInstance.Current = this;
            Navigate(new PageRequest("Home", PageKind.Home, "FEmusic_home"), top: true);
            Ui.Fire(RefreshSidebarLibraryAsync);
            Ui.Fire(() => CheckForUpdatesAsync(manual: false));
            Ui.Fire(ShowPostUpdateChangelogAsync);
            if (_pendingExternal is { } pending)
            {
                _pendingExternal = null;
                HandleExternal(pending);
            }
        };
    }

    // A link arrived from another launch (yomu://, the bookmarklet, a second start). It was a deliberate
    // action in the browser, so it opens without the paste confirmation.
    public static void HandleExternalMessage(string message)
    {
        if (MainWindowInstance.Current is { } window)
        {
            Dispatcher.UIThread.Post(() => window.HandleExternal(message));
            return;
        }
        _pendingExternal = message;
    }

    public void HandleExternal(string message)
    {
        Activate();
        if (message != "focus") Ui.Fire(() => AppServices.OpenLinkAsync(message, confirm: false));
    }

    private Button NavButton(string icon, string label, Action onClick)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        var iconPath = Icons.Create(icon, 24);
        iconPath.HorizontalAlignment = HorizontalAlignment.Center;
        content.Children.Add(iconPath);
        var text = new TextBlock
        {
            Text = label,
            FontSize = 14,
            Foreground = Ui.White,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        content.Children.Add(text);
        content.Tag = "nav-label";

        var button = new Button
        {
            Content = content,
            Padding = new Thickness(10, 8),
            CornerRadius = new CornerRadius(8),
            Background = Ui.Transparent,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Tag = label
        };
        button.Click += (_, _) => onClick();
        return button;
    }

    private void SetSidebarCollapsed(bool collapsed)
    {
        _sidebarCollapsed = collapsed;
        var middle = (Grid)_sidebar.Parent!;
        middle.ColumnDefinitions[0].Width = new GridLength(collapsed ? 56 : 220);
        foreach (var child in _sidebarStack.Children)
        {
            if (child is Button b && b.Content is StackPanel sp)
            {
                foreach (var inner in sp.Children)
                    if (inner is TextBlock tb && Equals(tb.Tag, "nav-label"))
                        tb.IsVisible = !collapsed;
            }
        }
        _libraryHeader.IsVisible = !collapsed && AppServices.Auth.IsSignedIn;
        _libraryPlaylistsHost.IsVisible = !collapsed;
    }

    private void ToggleSidebar() => SetSidebarCollapsed(!_sidebarCollapsed);

    private void ApplyWindowLayout(double width)
    {
        if (width <= 0) return;
        // Below this width the wordmark would squeeze the search field; the menu button still
        // identifies the window and the tooltip/title bar keep the product name discoverable.
        _wordmark.IsVisible = width >= 760;
    }

    // ---- window state ----

    private void ApplyWindowState()
    {
        var s = AppSettings.Current;
        var width = Math.Clamp(s.WindowWidth > 0 ? s.WindowWidth : 1280, 640, 3840);
        var height = Math.Clamp(s.WindowHeight > 0 ? s.WindowHeight : 820, 480, 2160);
        Width = width;
        Height = height;

        if (s.WindowX != int.MinValue && s.WindowY != int.MinValue)
        {
            try { Position = new PixelPoint(s.WindowX, s.WindowY); } catch { }
        }

        if (s.WindowMaximized)
        {
            try { WindowState = WindowState.Maximized; } catch { }
        }
    }

    private void SaveWindowState()
    {
        var s = AppSettings.Current;
        s.WindowMaximized = _lite ? _maximizedBeforeLite : WindowState == WindowState.Maximized;

        if (!_lite && WindowState == WindowState.Normal && Width > 0 && Height > 0)
        {
            s.WindowWidth = (int)Width;
            s.WindowHeight = (int)Height;
            s.WindowX = Position.X;
            s.WindowY = Position.Y;
        }
        else if (_lite)
        {
            s.WindowWidth = (int)_savedSize.Width;
            s.WindowHeight = (int)_savedSize.Height;
            s.WindowX = _savedPosition.X;
            s.WindowY = _savedPosition.Y;
        }
        AppSettings.Save();
    }

    // ---- close confirmation ----

    private async void MainWindow_Closing(object? sender, WindowClosingEventArgs args)
    {
        if (_allowClose) return;

        // Logout/reboot/shutdown must close immediately. The exit confirmation is only for
        // the user clicking the window close button.
        if (SessionClose.AllowsImmediateClose(args))
        {
            _allowClose = true;
            return;
        }

        args.Cancel = true;
        Activate();

        var result = await Dialogs.ConfirmAsync(
            "Exit YOMU Player?",
            "Playback will stop and the queue will be cleared.",
            primary: "Exit",
            secondary: _lite ? null : "Lite mode instead",
            close: "Cancel",
            defaultPrimary: false);

        if (result == DialogResult.Primary)
        {
            _allowClose = true;
            Close();
        }
        else if (result == DialogResult.Secondary)
        {
            EnterLite();
        }
    }

    // ---- navigation ----

    private void Navigate(PageRequest request, bool top)
    {
        if (_lite) ExitLite();

        if (request.Kind == PageKind.Home && _currentRequest?.Kind != PageKind.Home)
            AppServices.ClearSearchCache();

        if (!top && _currentRequest is { } current && !SameRequest(current, request))
        {
            _backStack.Push(current);
            _forwardStack.Clear();
        }
        if (top)
        {
            _backStack.Clear();
            _forwardStack.Clear();
        }

        ShowRequest(request);
    }

    private static bool SameRequest(PageRequest a, PageRequest b) => a.Equals(b);

    private void ShowRequest(PageRequest request)
    {
        _currentRequest = request;
        HideErrorBar();

        // Remove the previous page control (keeping the error bar on top).
        // Pages unsubscribe themselves from DetachedFromVisualTree.
        for (var i = _contentHost.Children.Count - 1; i >= 0; i--)
        {
            if (!ReferenceEquals(_contentHost.Children[i], _errorBar))
                _contentHost.Children.RemoveAt(i);
        }

        Control page = request.Kind switch
        {
            PageKind.Home => _homePage ??= new HomePage(),
            PageKind.Search => new SearchPage(),
            PageKind.Library => new LibraryPage(),
            PageKind.Collection => new CollectionPage(),
            PageKind.Artist => new ArtistPage(),
            PageKind.Player => new PlayerPage(),
            PageKind.Profile => new ProfilePage(),
            _ => new ShelvesPage()
        };
        _currentPageControl = page;
        _contentHost.Children.Insert(0, page);

        _isPlayerOpen = page is PlayerPage;
        _bar.SetPlayerOpen(_isPlayerOpen);
        SyncSidebarSelection(request);
        UpdateBackButton();

        switch (page)
        {
            case HomePage home: Ui.Fire(home.LoadAsync); break;
            case SearchPage search: Ui.Fire(() => search.LoadAsync(request)); break;
            case LibraryPage library: library.Load(); break;
            case CollectionPage collection: Ui.Fire(() => collection.LoadAsync(request)); break;
            case ArtistPage artist: Ui.Fire(() => artist.LoadAsync(request)); break;
            case PlayerPage player: player.Load(request.Tab); break;
            case ProfilePage profile: profile.Load(); break;
            case ShelvesPage shelves: Ui.Fire(() => shelves.LoadAsync(request)); break;
        }
    }

    private void UpdateBackButton()
    {
        _backButton.IsVisible = _backStack.Count > 0 && !_lite;
    }

    private void GoBack()
    {
        if (_lite || _backStack.Count == 0) return;
        var previous = _backStack.Pop();
        if (_currentRequest is { } current) _forwardStack.Push(current);
        ShowRequest(previous);
    }

    private void GoForward()
    {
        if (_lite || _forwardStack.Count == 0) return;
        var next = _forwardStack.Pop();
        if (_currentRequest is { } current) _backStack.Push(current);
        ShowRequest(next);
    }

    // The bar's art/title and the chevron land here. Opening the page keeps the sidebar visible.
    private void OpenPlayer(PlayerTab tab)
    {
        if (_lite) ExitLite();

        if (_currentPageControl is PlayerPage page)
        {
            page.SelectTab(tab);
            return;
        }
        Navigate(new PageRequest("Now playing", PageKind.Player, Tab: tab), top: false);
    }

    // One chevron: open the player page, or close it back to wherever it was opened from.
    private void TogglePlayer()
    {
        if (_lite) ExitLite();

        if (_currentPageControl is PlayerPage)
        {
            if (_backStack.Count > 0) GoBack();
            else Navigate(new PageRequest("Home", PageKind.Home, "FEmusic_home"), top: true);
            return;
        }
        OpenPlayer(PlayerTab.Queue);
    }

    private void SyncSidebarSelection(PageRequest? request)
    {
        SetNavActive(_homeNav, request?.Kind == PageKind.Home);
        SetNavActive(_exploreNav, request?.Kind == PageKind.Browse && request.BrowseId == "FEmusic_explore");
        SetNavActive(_libraryNav, request?.Kind == PageKind.Library
                                  || request?.Kind == PageKind.Profile
                                  || (request?.Kind == PageKind.Browse && request.BrowseId == "yomu_library_playlists"));
        SetNavActive(_likedMusicNav, request?.Kind == PageKind.Collection && request.Item?.PlaylistId == "LM");

        foreach (var child in _libraryPlaylistsHost.Children)
        {
            if (child is Button b && b.Tag is MediaItem playlist)
                SetNavActive(b, request?.Item?.PlaylistId == playlist.PlaylistId && playlist.PlaylistId is not null);
        }
    }

    private static void SetNavActive(Button button, bool active)
    {
        button.Background = active ? Ui.Brush(0xFF, 0x2A, 0x2A, 0x2A) : Ui.Transparent;
    }

    // ---- signed-in sidebar library ----

    private async Task RefreshSidebarLibraryAsync()
    {
        var version = ++_sidebarVersion;
        var signedIn = AppServices.Auth.IsSignedIn;

        _libraryHeader.IsVisible = signedIn && !_sidebarCollapsed;
        _newPlaylistNav.IsVisible = signedIn;
        _likedMusicNav.IsVisible = signedIn;
        _libraryPlaylistsHost.Children.Clear();
        if (_currentRequest is not null) SyncSidebarSelection(_currentRequest);
        if (!signedIn) return;

        try
        {
            var playlists = await AppServices.GetLibraryPlaylistsAsync();
            if (version != _sidebarVersion || !AppServices.Auth.IsSignedIn) return;

            foreach (var playlist in playlists.Take(30))
            {
                var item = NavButton("queue_music", playlist.Title, () =>
                    Navigate(new PageRequest(playlist.Title, PageKind.Collection, Item: playlist), top: true));
                item.Tag = playlist;
                ToolTip.SetTip(item, playlist.Title);
                _libraryPlaylistsHost.Children.Add(item);
            }
            if (_currentRequest is not null) SyncSidebarSelection(_currentRequest);
        }
        catch (Exception e)
        {
            Log.Write("sidebar playlists: " + e.Message);
        }
    }

    private async Task CreatePlaylistAsync()
    {
        if (!AppServices.Auth.IsSignedIn)
        {
            ShowError("Sign in with Google to create a playlist.");
            return;
        }

        var name = await Dialogs.PromptAsync("New playlist", "Playlist name", "Create",
            validate: s => string.IsNullOrWhiteSpace(s) ? "Enter a playlist name." : null);
        if (name is null) return;

        try
        {
            var playlist = await AppServices.CreatePlaylistAsync(name);
            AppServices.ReportInfo($"Created playlist \u201C{playlist.Title}\u201D.");
        }
        catch (Exception e)
        {
            ShowError(e.Message);
        }
    }

    private void UpdateProfileButton()
    {
        var auth = AppServices.Auth;
        var signedIn = auth.IsSignedIn;
        _profileButton.IsVisible = signedIn;
        if (!signedIn) return;

        var name = auth.Name;
        if (string.IsNullOrWhiteSpace(name))
            name = auth.Email?.Split('@')[0];
        if (string.IsNullOrWhiteSpace(name)) name = "Account";
        _profileAvatarHost.Child = Ui.Avatar(name, auth.PhotoUrl, 28);
        ToolTip.SetTip(_profileButton, name + " - account and sign out");
    }

    // ---- updates ----

    private void ShowUpdateChip(UpdateInfo info)
    {
        _availableUpdate = info;
        _updateChip.IsVisible = true;
        ToolTip.SetTip(_updateChip, $"YOMU Player {info.Version} is available");
    }

    private async Task UpdateChipClickedAsync()
    {
        if (_availableUpdate is { } info) await ShowUpdateDialogAsync(info);
        else await CheckForUpdatesAsync(manual: true);
    }

    public async Task CheckForUpdatesAsync(bool manual)
    {
        try
        {
            var info = await UpdateService.CheckAsync(manual);
            if (info is not null)
            {
                ShowUpdateChip(info);
                if (manual) await ShowUpdateDialogAsync(info);
            }
            else if (manual)
            {
                ShowInfo($"{AppPaths.ProductName} {AppPaths.Version} is up to date.");
            }
        }
        catch (Exception e)
        {
            if (manual) ShowError(e.Message);
        }
    }

    private async Task ShowUpdateDialogAsync(UpdateInfo info)
    {
        await Dialogs.ShowUpdateAsync(info, () =>
        {
            _allowClose = true;
            Close();
            return Task.CompletedTask;
        });
    }

    public void CloseForUpdate()
    {
        _allowClose = true;
        Close();
    }

    private async Task ShowPostUpdateChangelogAsync()
    {
        await Task.Delay(900);
        var settings = AppSettings.Current;
        var current = AppPaths.Version;

        if (string.IsNullOrWhiteSpace(settings.LastSeenVersion))
        {
            settings.LastSeenVersion = current;
            AppSettings.Save();
            return;
        }
        if (string.Equals(settings.LastSeenVersion, current, StringComparison.OrdinalIgnoreCase)) return;
        if (Dialogs.IsOpen) return;

        var entry = ChangelogService.ForVersion(current);
        var notes = entry?.Notes ?? new[] { $"Updated to {AppPaths.ProductName} {current}." };

        var body = $"You're now on {AppPaths.ProductName} {current}.\n\n" +
                   string.Join("\n", notes.Select(n => "•  " + n));
        await Dialogs.InfoAsync("What's new", body);
        settings.LastSeenVersion = current;
        AppSettings.Save();
    }

    // ---- info / error bar ----

    private void HideErrorBar() => _errorBar.IsVisible = false;

    private void ShowError(string message)
    {
        if (message.Contains("insufficient authentication scopes", StringComparison.OrdinalIgnoreCase)
            || message.Contains("insufficientPermissions", StringComparison.OrdinalIgnoreCase))
        {
            message = "Google did not grant YouTube access. In Google Auth Platform -> Data Access, add " +
                      "https://www.googleapis.com/auth/youtube. Then revoke YOMU Player at " +
                      "myaccount.google.com/permissions, sign out of the app, and sign in again. " +
                      "On the Google consent screen, tick the YouTube permission before continuing.";
        }

        _errorBar.Background = Ui.Brush(0xFF, 0x5A, 0x1A, 0x1A);
        _errorBarText.Foreground = Ui.White;
        _errorBarText.Text = message;
        _errorBarText.MaxWidth = 560;
        _errorBarText.TextWrapping = TextWrapping.Wrap;
        _errorBar.IsVisible = true;
        if (_lite) ExitLite();
    }

    private void ShowInfo(string message)
    {
        if (_lite) return;
        _errorBar.Background = Ui.Brush(0xFF, 0x17, 0x35, 0x1F);
        _errorBarText.Foreground = Ui.White;
        _errorBarText.Text = message;
        _errorBarText.MaxWidth = 560;
        _errorBarText.TextWrapping = TextWrapping.Wrap;
        _errorBar.IsVisible = true;
    }

    // ---- search: predictive dropdown and pasted links ----

    private async void SearchBox_TextChanged(object? sender, TextChangedEventArgs args)
    {
        var queryAll = _searchBox.Text ?? "";
        _suggestCts?.Cancel();
        var query = queryAll.Trim();

        var pasted = query.Length - _lastSearchText.Length > 8;
        _lastSearchText = query;
        if (pasted && LinkParser.LooksLikeLink(query))
        {
            _suggestPopup.IsOpen = false;
            _searchBox.Text = "";
            _lastSearchText = "";
            Ui.Fire(() => AppServices.OpenLinkAsync(query, confirm: true));
            return;
        }

        if (query.Length < 2 || LinkParser.LooksLikeLink(query))
        {
            _suggestPopup.IsOpen = false;
            return;
        }

        var cts = _suggestCts = new CancellationTokenSource();
        try
        {
            await Task.Delay(220, cts.Token);

            var rich = AppServices.GetSearchAsync(query);
            var text = AppServices.Yt.GetSearchSuggestionsAsync(query, cts.Token);

            IReadOnlyList<string> suggestions;
            try { suggestions = await text; }
            catch (OperationCanceledException) { throw; }
            catch { suggestions = Array.Empty<string>(); }

            cts.Token.ThrowIfCancellationRequested();

            var quick = suggestions
                .Where(s => !string.Equals(s, query, StringComparison.OrdinalIgnoreCase))
                .Take(3)
                .ToList();
            if (quick.Count > 0)
            {
                ShowSuggestions(Array.Empty<MediaItem>(), quick);
            }

            IReadOnlyList<MediaItem> results;
            try { results = await rich; }
            catch { results = Array.Empty<MediaItem>(); }

            cts.Token.ThrowIfCancellationRequested();

            var textSuggestions = suggestions
                .Where(s => !string.Equals(s, query, StringComparison.OrdinalIgnoreCase)).Take(3).ToList();
            ShowSuggestions(results.Take(3).ToList(), textSuggestions);

            AppServices.Prefetch(results.FirstOrDefault(r => r.IsTrack)?.Track);
        }
        catch (OperationCanceledException)
        {
            // a newer keystroke superseded this one
        }
        catch
        {
            // predictions are optional; Enter still works
        }
    }

    private void ShowSuggestions(IReadOnlyList<MediaItem> rich, IReadOnlyList<string> text)
    {
        _suggestHost.Children.Clear();
        foreach (var r in rich)
        {
            var captured = r;
            var row = Ui.ListRow(captured);
            // ListRow already activates on click; also close the popup.
            row.PointerPressed += (_, _) => _suggestPopup.IsOpen = false;
            _suggestHost.Children.Add(row);
        }
        foreach (var s in text)
        {
            var suggestion = s;
            var button = new Button
            {
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 12,
                    Children =
                    {
                        Icons.Create("search", 18),
                        new TextBlock { Text = suggestion, FontSize = 14, Foreground = Ui.White, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }
                    }
                },
                Padding = new Thickness(10, 8),
                Background = Ui.Transparent,
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(8),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left
            };
            button.Click += (_, _) =>
            {
                _suggestPopup.IsOpen = false;
                _searchBox.Text = suggestion;
                _lastSearchText = suggestion;
                Navigate(new PageRequest($"Results for \u201C{suggestion}\u201D", PageKind.Search, Query: suggestion), top: false);
            };
            _suggestHost.Children.Add(button);
        }

        if (_suggestHost.Children.Count == 0)
        {
            _suggestPopup.IsOpen = false;
            return;
        }

        _suggestBorder.Width = Math.Min(560, Math.Max(240, _searchBox.Bounds.Width));
        _suggestPopup.IsOpen = true;
    }

    private void SearchBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            Ui.Fire(SubmitSearchAsync);
        }
        else if (e.Key == Key.Escape)
        {
            _suggestPopup.IsOpen = false;
        }
    }

    private async Task SubmitSearchAsync()
    {
        _suggestCts?.Cancel();
        _suggestPopup.IsOpen = false;

        var query = _searchBox.Text?.Trim();
        if (string.IsNullOrEmpty(query)) return;

        if (LinkParser.LooksLikeLink(query))
        {
            _searchBox.Text = "";
            _lastSearchText = "";
            await AppServices.OpenLinkAsync(query, confirm: true);
            return;
        }

        _lastSearchText = query;
        Navigate(new PageRequest($"Results for \u201C{query}\u201D", PageKind.Search, Query: query), top: false);
    }

    private async Task OpenClipboardLinkAsync()
    {
        try
        {
            if (Clipboard is null) return;
            var text = await Clipboard.GetTextAsync();
            if (string.IsNullOrWhiteSpace(text)) return;
            text = text.Trim();
            if (LinkParser.LooksLikeLink(text)) await AppServices.OpenLinkAsync(text, confirm: true);
        }
        catch
        {
            // clipboard can be busy; ignore
        }
    }

    // ---- keyboard / mouse ----
    // Follows YouTube's published shortcuts (YouTube Music uses the same set):
    //   Space / K play-pause   N/P next/previous   J / L -10 s / +10 s   M mute   0-9 jump to 0-90%   / search
    //   Shift+N/P next/previous   Ctrl+Left/Right seek 5 s   Ctrl+Up/Down volume 5%   Ctrl+V open a copied link
    // Plain arrows seek/adjust volume only when focus isn't inside a text field.
    // Alt+Left / Alt+Right: history back / forward.

    private void Root_KeyDown(object? sender, KeyEventArgs e)
    {
        var focused = FocusManager?.GetFocusedElement();
        var typing = focused is TextBox;
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        var p = AppServices.Player;

        // Hardware media keys (via MPRIS / the compositor) and the fallback global combos work anywhere.
        var media = e.Key switch
        {
            Key.MediaPlayPause => (Action?)(() => p.TogglePause()),
            Key.MediaNextTrack => (Action?)(() => Ui.Fire(() => p.NextAsync())),
            Key.MediaPreviousTrack => (Action?)(() => Ui.Fire(() => p.PreviousAsync())),
            Key.MediaStop => (Action?)(() => { if (p.IsPlaying) p.TogglePause(); }),
            _ => null
        };
        if (media is not null)
        {
            media();
            e.Handled = true;
            return;
        }

        if (ctrl && alt)
        {
            Action? combo = e.Key switch
            {
                Key.Space => () => p.TogglePause(),
                Key.Right => () => Ui.Fire(() => p.NextAsync()),
                Key.Left => () => Ui.Fire(() => p.PreviousAsync()),
                Key.Up => () => p.Volume += 5,
                Key.Down => () => p.Volume -= 5,
                Key.M => () => p.ToggleMute(),
                _ => null
            };
            if (combo is not null)
            {
                combo();
                e.Handled = true;
                return;
            }
        }

        if (alt && !ctrl && e.Key == Key.Left) { GoBack(); e.Handled = true; return; }
        if (alt && !ctrl && e.Key == Key.Right) { GoForward(); e.Handled = true; return; }
        if (typing || alt) return;

        var handled = true;
        if (ctrl)
        {
            switch (e.Key)
            {
                case Key.V: Ui.Fire(OpenClipboardLinkAsync); break;
                case Key.Left: p.SeekRelative(TimeSpan.FromSeconds(-5)); break;
                case Key.Right: p.SeekRelative(TimeSpan.FromSeconds(5)); break;
                case Key.Up: p.Volume += 5; break;
                case Key.Down: p.Volume -= 5; break;
                default: handled = false; break;
            }
        }
        else if (shift)
        {
            switch (e.Key)
            {
                case Key.N: Ui.Fire(() => p.NextAsync()); break;
                case Key.P: Ui.Fire(() => p.PreviousAsync()); break;
                default: handled = false; break;
            }
        }
        else
        {
            switch (e.Key)
            {
                case Key.Space:
                case Key.K: p.TogglePause(); break;
                case Key.N: Ui.Fire(() => p.NextAsync()); break;
                case Key.P: Ui.Fire(() => p.PreviousAsync()); break;
                case Key.J: p.SeekRelative(TimeSpan.FromSeconds(-10)); break;
                case Key.L: p.SeekRelative(TimeSpan.FromSeconds(10)); break;
                case Key.M: p.ToggleMute(); break;
                case Key.Divide:
                case Key.OemQuestion:
                    if (!_lite) _searchBox.Focus();
                    break;
                case Key.Left: p.SeekRelative(TimeSpan.FromSeconds(-5)); break;
                case Key.Right: p.SeekRelative(TimeSpan.FromSeconds(5)); break;
                case Key.Up: p.Volume += 5; break;
                case Key.Down: p.Volume -= 5; break;
                default:
                    if (e.Key is >= Key.D0 and <= Key.D9)
                        p.SeekFraction((e.Key - Key.D0) / 10.0);
                    else if (e.Key is >= Key.NumPad0 and <= Key.NumPad9)
                        p.SeekFraction((e.Key - Key.NumPad0) / 10.0);
                    else
                        handled = false;
                    break;
            }
        }
        if (handled) e.Handled = true;
    }

    private void Root_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var props = e.GetCurrentPoint(this).Properties;
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        if (ctrl)
        {
            if (props.IsXButton1Pressed) { PlaybackShortcut(PlaybackAction.Previous); e.Handled = true; return; }
            if (props.IsXButton2Pressed) { PlaybackShortcut(PlaybackAction.Next); e.Handled = true; return; }
            if (props.IsMiddleButtonPressed) { PlaybackShortcut(PlaybackAction.PlayPause); e.Handled = true; return; }
        }
        if (props.IsXButton1Pressed) { GoBack(); e.Handled = true; }
        else if (props.IsXButton2Pressed) { GoForward(); e.Handled = true; }
    }

    private enum PlaybackAction { PlayPause, Next, Previous }

    private void PlaybackShortcut(PlaybackAction action)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => PlaybackShortcut(action));
            return;
        }

        var p = AppServices.Player;
        switch (action)
        {
            case PlaybackAction.PlayPause: p.TogglePause(); break;
            case PlaybackAction.Next: Ui.Fire(() => p.NextAsync()); break;
            case PlaybackAction.Previous: Ui.Fire(() => p.PreviousAsync()); break;
        }
    }
}
