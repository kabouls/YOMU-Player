using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

public sealed class PlayerBar : UserControl
{
    private readonly PlayerService _player = AppServices.Player;
    private bool _initialized;
    private bool _updating;
    private bool _dragging;
    private string _artist = "";
    private bool _active = true;
    private bool _syncingVolume;
    private string? _ratingTrackId;
    private TrackRating _rating;
    private CancellationTokenSource? _ratingCts;

    // Raised on every UI tick so the window can keep MPRIS/Lite in sync with the same clock.
    public event Action? Ticked;

    // Raised when the bar asks for the full player page (art/title).
    public event Action<PlayerTab>? OpenPlayerRequested;

    // Asks the window to open the player page, or close it when it is already open.
    public event Action? TogglePlayerRequested;

    private readonly Border _loadingSegment;
    private readonly DispatcherTimer _loadingSweep = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private DateTime _loadingStartedAt;
    private readonly Slider _positionSlider;
    private readonly global::Avalonia.Controls.Shapes.Path _playPauseIcon;
    private readonly ProgressBar _playRing;
    private readonly ProgressBar _artRing;
    private readonly Border _artScrim;
    private readonly Border _artHost;
    private readonly TextBlock _nowTitle;
    private readonly TextBlock _nowArtist;
    private readonly Border _nowExplicitBadge;
    private readonly TextBlock _timeText = Ui.Secondary("0:00 / 0:00");
    private readonly Button _likeButton;
    private readonly global::Avalonia.Controls.Shapes.Path _likeIcon;
    private readonly Button _dislikeButton;
    private readonly global::Avalonia.Controls.Shapes.Path _dislikeIcon;
    private readonly Button _shuffleToggle;
    private readonly Button _repeatButton;
    private readonly global::Avalonia.Controls.Shapes.Path _repeatIcon;
    private readonly StackPanel _volumePanel;
    private readonly Slider _volumeSlider;
    private readonly global::Avalonia.Controls.Shapes.Path _volumeIcon;
    private readonly Button _devicesButton;
    private readonly Button _togglePlayerButton;
    private readonly global::Avalonia.Controls.Shapes.Path _togglePlayerIcon;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private bool _isNarrow;

    // Sleep timer: wall-clock deadline; in the last 10 seconds the volume fades to zero,
    // then playback pauses and the volume is restored.
    private static readonly int[] SleepOptionsMinutes = { 0, 5, 10, 15, 30, 45, 60 };
    private int _sleepMinutes;
    private DateTime? _sleepEndsAt;
    private bool _sleepFading;
    private int _sleepFadeFromVolume;
    private DateTime _sleepFadeEndsAt;
    private Button? _settingsButton;
    private TextBlock? _sleepStatusText;

    public PlayerBar()
    {

        var root = new Border
        {
            Background = Ui.Brush(0xFF, 0x12, 0x12, 0x12),
            BorderBrush = Ui.Brush(0xFF, 0x2A, 0x2A, 0x2A),
            BorderThickness = new Thickness(0, 1, 0, 0)
        };
        var barGrid = new Grid();
        barGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        barGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Seek bar along the top edge. While a track is being prepared, a minimal 2px
        // dash sweeps along the top edge (replaces the old full-width Fluent bar).
        var seekGrid = new Grid { Height = 32 };
        _loadingSegment = new Border
        {
            Height = 2,
            Width = 56,
            IsVisible = false,
            Background = Ui.AccentBrush,
            Opacity = 0.5,
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Left
        };
        seekGrid.Children.Add(_loadingSegment);
        _loadingSweep.Tick += (_, _) =>
        {
            var width = seekGrid.Bounds.Width;
            if (width <= 56) return;
            const double cycleMs = 1400;
            var frac = ((DateTime.UtcNow - _loadingStartedAt).TotalMilliseconds % cycleMs) / cycleMs;
            _loadingSegment.Margin = new Thickness(frac * (width - 56), 0, 0, 0);
        };
        _positionSlider = new Slider
        {
            Minimum = 0,
            Maximum = 1,
            Value = 0,
            Margin = new Thickness(12, 0),
            Height = 32,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Ui.StyleSlider(_positionSlider);
        ToolTip.SetTip(_positionSlider, "Seek");
        _positionSlider.PointerPressed += (_, _) => _dragging = true;
        _positionSlider.PointerReleased += (_, _) => EndDrag();
        _positionSlider.PointerCaptureLost += (_, _) => EndDrag();
        _positionSlider.ValueChanged += (_, _) =>
        {
            if (!_initialized || _updating) return;
            if (_dragging)
            {
                _timeText.Text = $"{Fmt.Time(TimeSpan.FromSeconds(_positionSlider.Value))} / {Fmt.Time(_player.Duration ?? _player.Queue.Current?.Duration)}";
                return;
            }
            _player.Seek(TimeSpan.FromSeconds(_positionSlider.Value)); // keyboard arrows
        };
        seekGrid.Children.Add(_positionSlider);
        Grid.SetRow(seekGrid, 0);
        barGrid.Children.Add(seekGrid);

        var content = new Grid { Margin = new Thickness(16, 2, 16, 12) };
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetRow(content, 1);
        barGrid.Children.Add(content);

        // Transport (left)
        var transport = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        transport.Children.Add(Ui.IconButton("skip_previous", () => Ui.Fire(() => _player.PreviousAsync()), tooltip: "Previous", iconSize: 22));

        _playPauseIcon = Icons.Create("play_arrow", 20);
        _playRing = new ProgressBar { IsIndeterminate = true, Width = 22, Height = 22, IsVisible = false, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var playContent = new Grid { Width = 48, Height = 48 };
        playContent.Children.Add(_playPauseIcon);
        playContent.Children.Add(_playRing);
        var playPauseButton = new Button
        {
            Content = playContent,
            Width = 48,
            Height = 48,
            MinWidth = 0,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(24),
            Background = Ui.AccentBrush,
            Foreground = Ui.White,
            BorderThickness = new Thickness(0),
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        ToolTip.SetTip(playPauseButton, "Play / pause");
        playPauseButton.Click += (_, _) => _player.TogglePause();
        transport.Children.Add(playPauseButton);
        transport.Children.Add(Ui.IconButton("skip_next", () => Ui.Fire(() => _player.NextAsync()), tooltip: "Next", iconSize: 22));
        _timeText.Margin = new Thickness(12, 0, 0, 0);
        _timeText.VerticalAlignment = VerticalAlignment.Center;
        transport.Children.Add(_timeText);
        content.Children.Add(transport);

        // Now playing (center): clicking opens the full player page, like YouTube Music.
        _artHost = new Border
        {
            Width = 52,
            Height = 52,
            CornerRadius = new CornerRadius(6),
            ClipToBounds = true,
            Background = Ui.CardBrush
        };
        _artScrim = new Border
        {
            CornerRadius = new CornerRadius(6),
            Background = Ui.Brush(0xAA, 0x00, 0x00, 0x00),
            IsVisible = false
        };
        _artRing = new ProgressBar
        {
            IsIndeterminate = true, Width = 26, Height = 26, IsVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        var artGrid = new Grid { Width = 52, Height = 52 };
        artGrid.Children.Add(_artHost);
        artGrid.Children.Add(_artScrim);
        artGrid.Children.Add(_artRing);

        _nowTitle = Ui.Text("Nothing playing", weight: FontWeight.SemiBold);
        _nowTitle.MaxLines = 1;
        _nowTitle.TextWrapping = TextWrapping.NoWrap;
        _nowArtist = Ui.Secondary("");
        _nowArtist.MaxLines = 1;
        _nowArtist.TextWrapping = TextWrapping.NoWrap;
        _nowExplicitBadge = Ui.ExplicitBadge();
        _nowExplicitBadge.IsVisible = false;
        var artistRow = new Grid();
        artistRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        artistRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _nowArtist.VerticalAlignment = VerticalAlignment.Center;
        artistRow.Children.Add(_nowArtist);
        _nowExplicitBadge.Margin = new Thickness(6, 0, 0, 0);
        Grid.SetColumn(_nowExplicitBadge, 1);
        artistRow.Children.Add(_nowExplicitBadge);

        var nowStack = new Grid { VerticalAlignment = VerticalAlignment.Center };
        nowStack.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        nowStack.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        nowStack.Children.Add(artGrid);
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 420, Margin = new Thickness(12, 0, 0, 0) };
        texts.Children.Add(_nowTitle);
        texts.Children.Add(artistRow);
        Grid.SetColumn(texts, 1);
        nowStack.Children.Add(texts);

        var nowPlayingButton = new Button
        {
            Content = nowStack,
            Background = Ui.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6),
            CornerRadius = new CornerRadius(8),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        ToolTip.SetTip(nowPlayingButton, "Open now playing");
        nowPlayingButton.Click += (_, _) => OpenPlayerRequested?.Invoke(PlayerTab.Queue);
        nowPlayingButton.Margin = new Thickness(16, 0, 0, 0);
        Grid.SetColumn(nowPlayingButton, 1);
        content.Children.Add(nowPlayingButton);

        // Extras (right)
        var extras = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        extras.Margin = new Thickness(16, 0, 0, 0);
        Grid.SetColumn(extras, 2);
        content.Children.Add(extras);

        _likeIcon = Icons.Create("thumb_up", 22); _likeIcon.Opacity = 0.55;
        _likeButton = MakeRatingButton(_likeIcon, "Like this song");
        _likeButton.Click += (_, _) => Ui.Fire(() => ToggleRatingAsync(TrackRating.Like));
        extras.Children.Add(_likeButton);

        _dislikeIcon = Icons.Create("thumb_down", 22); _dislikeIcon.Opacity = 0.55;
        _dislikeButton = MakeRatingButton(_dislikeIcon, "Dislike this song");
        _dislikeButton.Click += (_, _) => Ui.Fire(() => ToggleRatingAsync(TrackRating.Dislike));
        extras.Children.Add(_dislikeButton);

        _devicesButton = Ui.IconButton("devices", () => ShowDevicesFlyout(), tooltip: "Playback devices");
        extras.Children.Add(_devicesButton);

        // Volume
        _volumePanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Margin = new Thickness(4, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        _volumeIcon = Icons.Create("volume_up", 22);
        var muteButton = new Button
        {
            Content = _volumeIcon,
            Width = 40,
            Height = 40,
            MinWidth = 0,
            Padding = new Thickness(0),
            Background = Ui.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        ToolTip.SetTip(muteButton, "Mute");
        muteButton.Click += (_, _) => _player.ToggleMute();
        _volumePanel.Children.Add(muteButton);
        _volumeSlider = new Slider
        {
            Width = 104,
            Height = 32,
            VerticalAlignment = VerticalAlignment.Center,
            Minimum = 0,
            Maximum = 100,
            Value = _player.Volume
        };
        Ui.StyleSlider(_volumeSlider);
        ToolTip.SetTip(_volumeSlider, "Scroll to adjust volume");
        _volumeSlider.ValueChanged += (_, _) =>
        {
            if (!_initialized || _syncingVolume) return;
            _player.Volume = (int)_volumeSlider.Value;
        };
        _volumePanel.Children.Add(_volumeSlider);
        _volumePanel.PointerWheelChanged += VolumePanel_PointerWheelChanged;
        _volumeSlider.PointerWheelChanged += VolumePanel_PointerWheelChanged;
        extras.Children.Add(_volumePanel);

        _shuffleToggle = Ui.IconButton("shuffle", ToggleShuffle, tooltip: "Shuffle");
        extras.Children.Add(_shuffleToggle);

        _repeatIcon = Icons.Create("repeat", 22); _repeatIcon.Opacity = 0.5;
        _repeatButton = new Button
        {
            Content = _repeatIcon,
            Width = 44,
            Height = 44,
            MinWidth = 0,
            Padding = new Thickness(0),
            Background = Ui.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        ToolTip.SetTip(_repeatButton, "Repeat: off / all / one");
        _repeatButton.Click += (_, _) => CycleRepeat();
        extras.Children.Add(_repeatButton);

        var settingsButton = _settingsButton = Ui.IconButton("settings", () => ShowSettingsFlyout(), tooltip: "Playback settings");
        extras.Children.Add(settingsButton);

        _togglePlayerIcon = Icons.Create("expand_less", 22);
        _togglePlayerButton = new Button
        {
            Content = _togglePlayerIcon,
            Width = 44,
            Height = 44,
            MinWidth = 0,
            Padding = new Thickness(0),
            Background = Ui.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        ToolTip.SetTip(_togglePlayerButton, "Open player");
        _togglePlayerButton.Click += (_, _) => TogglePlayerRequested?.Invoke();
        extras.Children.Add(_togglePlayerButton);

        root.Child = barGrid;
        Content = root;

        _player.TrackChanged += t => Dispatcher.UIThread.Post(() => OnTrackChanged(t));
        _player.VolumeChanged += v => Dispatcher.UIThread.Post(() => SyncVolume(v));
        AppServices.RatingChanged += (videoId, rating) => Dispatcher.UIThread.Post(() =>
        {
            if (_ratingTrackId == videoId)
            {
                _rating = rating;
                UpdateRatingVisuals();
            }
        });
        AppServices.Auth.Changed += () => Dispatcher.UIThread.Post(() => OnTrackChanged(_player.Queue.Current));

        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        SizeChanged += (_, e) => ApplyAdaptiveWidth(e.NewSize.Width);
        ApplyAdaptiveWidth(Bounds.Width);

        _initialized = true;
        SyncVolume(_player.Volume);
        DetachedFromVisualTree += (_, _) => _timer.Stop();
    }

    private Button MakeRatingButton(global::Avalonia.Controls.Shapes.Path icon, string tooltip)
    {
        var button = new Button
        {
            Content = icon,
            Width = 40,
            Height = 44,
            MinWidth = 0,
            Padding = new Thickness(0),
            Background = Ui.Transparent,
            BorderThickness = new Thickness(0),
            IsVisible = false,
            IsEnabled = false
        };
        ToolTip.SetTip(button, tooltip);
        return button;
    }

    private void ApplyAdaptiveWidth(double width)
    {
        var narrow = width > 0 && width < 900;
        if (narrow == _isNarrow) return;
        _isNarrow = narrow;
        _volumePanel.IsVisible = !narrow;
        _timeText.IsVisible = !narrow;
        _shuffleToggle.IsVisible = !narrow;
        // The devices button stays available at 640 px: audio output is a core control, and
        // the now-playing title is constrained/trimmed so the bar still fits.
    }

    // While a track is being prepared the previous audio is already stopped; make that unmistakable.
    private void UpdateLoading()
    {
        var loading = _player.IsLoading;

        var wasLoading = _loadingSegment.IsVisible;
        _loadingSegment.IsVisible = loading;
        if (loading && !wasLoading)
        {
            _loadingStartedAt = DateTime.UtcNow;
            _loadingSweep.Start();
        }
        else if (!loading)
        {
            _loadingSweep.Stop();
        }
        _artScrim.IsVisible = loading;
        _artRing.IsVisible = loading;
        _playRing.IsVisible = loading;
        _playPauseIcon.IsVisible = !loading;
        Icons.Set(_playPauseIcon, _player.IsPlaying ? "pause" : "play_arrow");
        _nowTitle.Opacity = loading ? 0.6 : 1.0;
        _nowArtist.Text = loading ? "Loading…" : _artist;
    }

    // Hidden or minimized: tick slowly and skip drawing. The window still gets Ticked for MPRIS.
    public void SetActive(bool active)
    {
        _active = active;
        _timer.Interval = TimeSpan.FromMilliseconds(active ? 500 : 2000);
    }

    private void EndDrag()
    {
        if (!_dragging) return;
        _dragging = false;
        _player.Seek(TimeSpan.FromSeconds(_positionSlider.Value));
    }

    private void OnTrackChanged(Track? t)
    {
        _nowTitle.Text = t?.Title ?? "Nothing playing";
        _artist = t?.ArtistLine ?? "";
        _nowArtist.Text = _artist;
        _nowExplicitBadge.IsVisible = t?.Explicit == true;
        _artHost.Child = new ArtImage(t?.ThumbnailUrl, 128);
        UpdateLoading();

        _updating = true;
        _positionSlider.Value = 0;
        _updating = false;
        _timeText.Text = $"0:00 / {Fmt.Time(t?.Duration)}";
        UpdateRating(t);
    }

    private void UpdateRating(Track? track)
    {
        _ratingCts?.Cancel();
        _ratingTrackId = track?.VideoId;
        _rating = TrackRating.None;
        var visible = track is not null;
        _likeButton.IsVisible = visible;
        _dislikeButton.IsVisible = visible;
        var enabled = track is not null && AppServices.Auth.IsSignedIn;
        _likeButton.IsEnabled = enabled;
        _dislikeButton.IsEnabled = enabled;
        UpdateRatingVisuals();

        if (track is not null && enabled) Ui.Fire(() => LoadRatingAsync(track));
    }

    private async Task LoadRatingAsync(Track track)
    {
        var cts = new CancellationTokenSource();
        _ratingCts = cts;
        try
        {
            var rating = await AppServices.GetTrackRatingAsync(track, cts.Token);
            if (cts.IsCancellationRequested || _player.Queue.Current?.VideoId != track.VideoId) return;
            _rating = rating;
            UpdateRatingVisuals();
        }
        catch (OperationCanceledException)
        {
            // a new track superseded this lookup
        }
        catch
        {
            // unknown rating: keep neutral buttons
        }
    }

    private void UpdateRatingVisuals()
    {
        var liked = _rating == TrackRating.Like;
        var disliked = _rating == TrackRating.Dislike;
        Icons.Set(_likeIcon, liked ? "thumb_up_filled" : "thumb_up");
        _likeIcon.Opacity = liked ? 1.0 : 0.55;
        Icons.Set(_dislikeIcon, disliked ? "thumb_down_filled" : "thumb_down");
        _dislikeIcon.Opacity = disliked ? 1.0 : 0.55;
        ToolTip.SetTip(_likeButton,
            !AppServices.Auth.IsSignedIn ? "Sign in to like songs"
            : liked ? "Remove like" : "Like this song");
        ToolTip.SetTip(_dislikeButton,
            !AppServices.Auth.IsSignedIn ? "Sign in to dislike songs"
            : disliked ? "Remove dislike" : "Dislike this song");
    }

    private async Task ToggleRatingAsync(TrackRating target)
    {
        var track = _player.Queue.Current;
        if (track is null) return;
        if (!AppServices.Auth.IsSignedIn)
        {
            AppServices.ReportError("Sign in with Google to like or dislike songs.");
            return;
        }

        var next = _rating == target ? TrackRating.None : target;
        _likeButton.IsEnabled = false;
        _dislikeButton.IsEnabled = false;
        try
        {
            await AppServices.SetTrackRatingAsync(track, next);
            if (_player.Queue.Current?.VideoId == track.VideoId)
            {
                _rating = next;
                UpdateRatingVisuals();
            }
        }
        catch (Exception ex)
        {
            AppServices.ReportError(ex.Message);
        }
        finally
        {
            var enabled = AppServices.Auth.IsSignedIn;
            _likeButton.IsEnabled = enabled;
            _dislikeButton.IsEnabled = enabled;
        }
    }

    // Polled: LibVLC reports state changes late, so the bar reads the player directly.
    private void Tick()
    {
        UpdateSleepTimer();

        if (!_active)
        {
            Ticked?.Invoke();
            return;
        }

        UpdateLoading();

        // Reflect shuffle changes made from other pages.
        var shuffleOn = _player.Queue.Shuffle;
        _shuffleToggle.Opacity = shuffleOn ? 1.0 : 0.55;

        if (!_dragging)
        {
            var duration = _player.Duration ?? _player.Queue.Current?.Duration;
            var position = _player.Position;

            _updating = true;
            try
            {
                if (duration is { } d && d > TimeSpan.Zero)
                {
                    _positionSlider.Maximum = d.TotalSeconds;
                    _positionSlider.Value = Math.Min(position.TotalSeconds, d.TotalSeconds);
                }
            }
            finally
            {
                _updating = false;
            }
            _timeText.Text = $"{Fmt.Time(position)} / {Fmt.Time(duration)}";
        }

        // Repeat glyph/opacity can change from Lite mode.
        Icons.Set(_repeatIcon, _player.Queue.Repeat == RepeatMode.One ? "repeat_one" : "repeat");
        _repeatIcon.Opacity = _player.Queue.Repeat == RepeatMode.Off ? 0.5 : 1.0;

        Ticked?.Invoke();
    }

    private void ToggleShuffle() => _player.Queue.Shuffle = !_player.Queue.Shuffle;

    private void CycleRepeat()
    {
        _player.Queue.Repeat = _player.Queue.Repeat switch
        {
            RepeatMode.Off => RepeatMode.All,
            RepeatMode.All => RepeatMode.One,
            _ => RepeatMode.Off
        };
        Icons.Set(_repeatIcon, _player.Queue.Repeat == RepeatMode.One ? "repeat_one" : "repeat");
        _repeatIcon.Opacity = _player.Queue.Repeat == RepeatMode.Off ? 0.5 : 1.0;
    }

    // Called by MainWindow after navigation so the chevron reflects whether the player page is showing.
    public void SetPlayerOpen(bool open)
    {
        Icons.Set(_togglePlayerIcon, open ? "expand_more" : "expand_less");
        ToolTip.SetTip(_togglePlayerButton, open ? "Close player" : "Open player");
    }

    private void ShowDevicesFlyout() => AudioDevicePicker.Show(_devicesButton);

    private void ShowSettingsFlyout()
    {
        var panel = new StackPanel { Spacing = 10, Width = 240, Margin = new Thickness(12) };
        panel.Children.Add(Ui.Text("Audio quality", weight: FontWeight.SemiBold));

        var labels = new[] { "High (opus, ~130 kbps)", "Balanced (opus, ~70 kbps)", "Data saver (~50 kbps)" };
        var radios = new List<RadioButton>();
        for (var i = 0; i < labels.Length; i++)
        {
            var idx = i;
            var radio = new RadioButton
            {
                Content = labels[i],
                GroupName = "YomuQuality",
                IsChecked = (int)_player.Quality == i,
                Foreground = Ui.White
            };
            radio.IsCheckedChanged += (_, _) =>
            {
                if (radio.IsChecked != true || !_initialized) return;
                _player.Quality = (AudioQuality)idx;
                AppSettings.Current.Quality = idx;
                AppSettings.Save();
            };
            radios.Add(radio);
            panel.Children.Add(radio);
        }

        var autoplay = new CheckBox
        {
            Content = "Autoplay similar songs",
            IsChecked = _player.Autoplay,
            Foreground = Ui.White
        };
        autoplay.IsCheckedChanged += (_, _) =>
        {
            if (!_initialized) return;
            AppServices.SetAutoplay(autoplay.IsChecked == true);
        };
        panel.Children.Add(autoplay);

        panel.Children.Add(new Border { Height = 1, Background = Ui.Brush(0xFF, 0x2A, 0x2A, 0x2A) });
        panel.Children.Add(Ui.Text("Sleep timer", weight: FontWeight.SemiBold));

        var sleepLabels = SleepOptionsMinutes.Select(m => m == 0 ? "Off" : $"{m} minutes").ToArray();
        var sleepBox = new ComboBox
        {
            ItemsSource = sleepLabels,
            SelectedIndex = Math.Max(0, Array.IndexOf(SleepOptionsMinutes, _sleepMinutes)),
            Foreground = Ui.White,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        sleepBox.SelectionChanged += (_, _) =>
        {
            if (!_initialized || sleepBox.SelectedIndex < 0) return;
            SetSleepTimer(SleepOptionsMinutes[sleepBox.SelectedIndex]);
        };
        panel.Children.Add(sleepBox);

        _sleepStatusText = Ui.Secondary(SleepStatusText());
        panel.Children.Add(_sleepStatusText);

        var notify = new CheckBox
        {
            Content = "Notify on track change",
            IsChecked = AppSettings.Current.NotifyOnTrackChange,
            Foreground = Ui.White
        };
        notify.IsCheckedChanged += (_, _) =>
        {
            if (!_initialized) return;
            AppSettings.Current.NotifyOnTrackChange = notify.IsChecked == true;
            AppSettings.Save();
        };
        panel.Children.Add(notify);

        void Separator() =>
            panel.Children.Add(new Border { Height = 1, Background = Ui.Brush(0xFF, 0x2A, 0x2A, 0x2A) });
        void Heading(string text) => panel.Children.Add(Ui.Text(text, weight: FontWeight.SemiBold));

        Separator();
        Heading("Crossfade");
        var crossfadeOptions = new[] { 0, 3, 5, 8, 12 };
        var crossfadeBox = new ComboBox
        {
            ItemsSource = crossfadeOptions.Select(s => s == 0 ? "Off" : $"{s} seconds").ToArray(),
            SelectedIndex = Math.Max(0, Array.IndexOf(crossfadeOptions, AppSettings.Current.CrossfadeSeconds)),
            Foreground = Ui.White,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        crossfadeBox.SelectionChanged += (_, _) =>
        {
            if (!_initialized || crossfadeBox.SelectedIndex < 0) return;
            var seconds = crossfadeOptions[crossfadeBox.SelectedIndex];
            _player.CrossfadeSeconds = seconds;
            AppSettings.Current.CrossfadeSeconds = seconds;
            AppSettings.Save();
        };
        panel.Children.Add(crossfadeBox);

        Heading("Playback speed");
        var speedOptions = new[] { 0.5f, 0.75f, 1f, 1.25f, 1.5f, 1.75f, 2f };
        var speedBox = new ComboBox
        {
            ItemsSource = speedOptions.Select(s => s == 1f ? "1× (normal)" : $"{s:0.##}×").ToArray(),
            SelectedIndex = Math.Max(0, Array.IndexOf(speedOptions, AppSettings.Current.PlaybackSpeed)),
            Foreground = Ui.White,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        speedBox.SelectionChanged += (_, _) =>
        {
            if (!_initialized || speedBox.SelectedIndex < 0) return;
            var speed = speedOptions[speedBox.SelectedIndex];
            _player.PlaybackRate = speed;
            AppSettings.Current.PlaybackSpeed = speed;
            AppSettings.Save();
        };
        panel.Children.Add(speedBox);
        panel.Children.Add(Ui.Secondary("Handy for podcasts and audiobooks.", size: 11));

        var normalize = new CheckBox
        {
            Content = "Normalize volume",
            IsChecked = AppSettings.Current.NormalizeAudio,
            Foreground = Ui.White
        };
        normalize.IsCheckedChanged += (_, _) =>
        {
            if (!_initialized) return;
            var on = normalize.IsChecked == true;
            _player.CompressorEnabled = on;
            AppSettings.Current.NormalizeAudio = on;
            AppSettings.Save();
        };
        panel.Children.Add(normalize);
        panel.Children.Add(Ui.Secondary("Levels loud/quiet tracks. Applies from the next track.", size: 11));

        Separator();
        Heading("Equalizer");
        var eqToggle = new CheckBox
        {
            Content = "Enable equalizer",
            IsChecked = AppSettings.Current.EqEnabled,
            Foreground = Ui.White
        };
        panel.Children.Add(eqToggle);

        var eqPanel = new StackPanel { Spacing = 2, IsVisible = AppSettings.Current.EqEnabled };
        var presetBox = new ComboBox
        {
            ItemsSource = EqPresetNames,
            Foreground = Ui.White,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        presetBox.SelectedIndex = Math.Clamp(
            Array.IndexOf(EqPresetNames, AppSettings.Current.EqPreset ?? "Custom"), 0, EqPresetNames.Length - 1);
        eqPanel.Children.Add(presetBox);
        panel.Children.Add(eqPanel);

        var eqValueTexts = new List<TextBlock>();
        var eqSliders = new List<Slider>();
        for (var i = 0; i < 10; i++)
        {
            var index = i;
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("44,*,52") };
            var freq = new TextBlock { Text = EqBandLabels[i], Foreground = Ui.SecondaryTextBrush, FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(freq, 0);
            row.Children.Add(freq);

            var bands = AppSettings.Current.EqBands;
            var slider = new Slider
            {
                Height = 32,
                Minimum = -12,
                Maximum = 12,
                TickFrequency = 0.5,
                IsSnapToTickEnabled = true,
                Value = index < bands.Length ? bands[index] : 0,
                VerticalAlignment = VerticalAlignment.Center
            };
            Ui.StyleSlider(slider);
            Grid.SetColumn(slider, 1);
            row.Children.Add(slider);
            eqSliders.Add(slider);

            var valueText = new TextBlock { FontSize = 11, Foreground = Ui.White, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            valueText.Text = FormatDb(slider.Value);
            Grid.SetColumn(valueText, 2);
            row.Children.Add(valueText);
            eqValueTexts.Add(valueText);

            slider.ValueChanged += (_, _) =>
            {
                valueText.Text = FormatDb(slider.Value);
                if (!_initialized) return;
                var current = AppSettings.Current.EqBands;
                if (current.Length != 10) current = AppSettings.Current.EqBands = new float[10];
                current[index] = (float)slider.Value;
                AppSettings.Current.EqPreset = "Custom";
                if (presetBox.SelectedIndex != EqPresetNames.Length - 1)
                    presetBox.SelectedIndex = EqPresetNames.Length - 1;
                ApplyEqualizer();
                AppSettings.Save();
            };
            eqPanel.Children.Add(row);
        }

        presetBox.SelectionChanged += (_, _) =>
        {
            if (!_initialized || presetBox.SelectedIndex < 0) return;
            var name = EqPresetNames[presetBox.SelectedIndex];
            AppSettings.Current.EqPreset = name;
            if (TryGetEqPreset(name, out var preset))
            {
                AppSettings.Current.EqBands = preset.ToArray();
                for (var i = 0; i < eqSliders.Count; i++)
                {
                    eqSliders[i].Value = preset[i];
                    eqValueTexts[i].Text = FormatDb(preset[i]);
                }
            }
            ApplyEqualizer();
            AppSettings.Save();
        };

        eqToggle.IsCheckedChanged += (_, _) =>
        {
            if (!_initialized) return;
            var on = eqToggle.IsChecked == true;
            eqPanel.IsVisible = on;
            AppSettings.Current.EqEnabled = on;
            ApplyEqualizer();
            AppSettings.Save();
        };

        Separator();
        var tintToggle = new CheckBox
        {
            Content = "Dynamic tint from artwork",
            IsChecked = AppSettings.Current.DynamicTint,
            Foreground = Ui.White
        };
        tintToggle.IsCheckedChanged += (_, _) =>
        {
            if (!_initialized) return;
            AppSettings.Current.DynamicTint = tintToggle.IsChecked == true;
            AppSettings.Save();
        };
        panel.Children.Add(tintToggle);

        var topToggle = new CheckBox
        {
            Content = "Keep window on top",
            IsChecked = AppSettings.Current.KeepOnTop,
            Foreground = Ui.White
        };
        topToggle.IsCheckedChanged += (_, _) =>
        {
            if (!_initialized) return;
            var on = topToggle.IsChecked == true;
            AppSettings.Current.KeepOnTop = on;
            AppSettings.Save();
            if (TopLevel.GetTopLevel(this) is Window window) window.Topmost = on;
        };
        panel.Children.Add(topToggle);

        var top = TopLevel.GetTopLevel(this);
        var availableHeight = top?.ClientSize.Height > 0 ? top.ClientSize.Height : 720;
        var flyout = new Flyout
        {
            Content = new ScrollViewer
            {
                Content = panel,
                MaxHeight = Math.Clamp(availableHeight - 120, 200, 560),
                VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
            }
        };
        flyout.Closed += (_, _) => _sleepStatusText = null;
        flyout.ShowAt(_togglePlayerButton);
    }

    private static string FormatDb(double value) => value > 0 ? $"+{value:0.0} dB" : $"{value:0.0} dB";

    private void ApplyEqualizer() =>
        _player.SetEqualizerBands(AppSettings.Current.EqEnabled ? AppSettings.Current.EqBands : null);

    private static readonly string[] EqBandLabels =
        { "60", "230", "910", "3.6k", "5.6k", "8k", "10k", "12k", "14k", "16k" };

    private static readonly (string Name, float[] Bands)[] EqPresets =
    {
        ("Flat", new float[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }),
        ("Bass boost", new float[] { 6, 5, 3, 1, 0, 0, 0, 0, 0, 0 }),
        ("Treble boost", new float[] { 0, 0, 0, 0, 0, 1, 3, 5, 6, 6 }),
        ("Vocals", new float[] { -2, 1, 3, 5, 4, 2, 0, -1, -2, -2 }),
        ("Rock", new float[] { 5, 3, -1, -2, 0, 2, 4, 5, 6, 6 }),
        ("Classical", new float[] { 4, 3, 2, 1, 0, 0, -1, -2, -1, 3 }),
        ("Pop", new float[] { -1, 1, 3, 3, 1, -1, -1, 0, 1, 2 })
    };

    private static readonly string[] EqPresetNames =
        EqPresets.Select(p => p.Name).Append("Custom").ToArray();

    private static bool TryGetEqPreset(string name, out float[] bands)
    {
        foreach (var (presetName, presetBands) in EqPresets)
        {
            if (presetName == name)
            {
                bands = presetBands;
                return true;
            }
        }
        bands = Array.Empty<float>();
        return false;
    }

    private void SetSleepTimer(int minutes)
    {
        _sleepMinutes = minutes;
        CancelSleepFade(restoreVolume: true);
        _sleepEndsAt = minutes > 0 ? DateTime.UtcNow.AddMinutes(minutes) : null;
        RefreshSleepStatus();
    }

    private void CancelSleepFade(bool restoreVolume)
    {
        if (!_sleepFading) return;
        _sleepFading = false;
        if (restoreVolume) _player.Volume = _sleepFadeFromVolume;
    }

    private string SleepStatusText()
    {
        if (_sleepFading) return "Fading out\u2026";
        if (_sleepEndsAt is { } end)
        {
            var left = end - DateTime.UtcNow;
            if (left < TimeSpan.Zero) left = TimeSpan.Zero;
            return $"Stops in {(int)left.TotalMinutes}:{left.Seconds:00}";
        }
        return "Playback keeps playing";
    }

    private void RefreshSleepStatus()
    {
        if (_sleepStatusText is not null) _sleepStatusText.Text = SleepStatusText();
        if (_settingsButton is not null)
            ToolTip.SetTip(_settingsButton,
                _sleepEndsAt is not null || _sleepFading ? $"Sleep timer: {SleepStatusText()}" : "Playback settings");
    }

    private void UpdateSleepTimer()
    {
        if (_sleepEndsAt is null && !_sleepFading) return;

        var now = DateTime.UtcNow;
        if (_sleepFading)
        {
            var remaining = _sleepFadeEndsAt - now;
            if (remaining <= TimeSpan.Zero)
            {
                if (_player.IsPlaying) _player.TogglePause();
                CancelSleepFade(restoreVolume: true);
                _sleepEndsAt = null;
                _sleepMinutes = 0;
            }
            else
            {
                _player.Volume = (int)Math.Round(_sleepFadeFromVolume * (remaining.TotalSeconds / 10.0));
            }
        }
        else if (_sleepEndsAt is { } end && now >= end)
        {
            _sleepFadeFromVolume = _player.Volume;
            _sleepFading = true;
            _sleepFadeEndsAt = now.AddSeconds(10);
            _player.Volume = _sleepFadeFromVolume; // anchor the fade at the current level
        }

        RefreshSleepStatus();
    }

    private void SyncVolume(int volume)
    {
        if ((int)_volumeSlider.Value != volume)
        {
            _syncingVolume = true;
            _volumeSlider.Value = volume;
            _syncingVolume = false;
        }
        Icons.Set(_volumeIcon, volume == 0 ? "volume_off" : "volume_up");
    }


    private void VolumePanel_PointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        var delta = e.Delta.Y;
        if (Math.Abs(delta) < 0.01) return;

        var next = Math.Clamp(_player.Volume + (delta > 0 ? 5 : -5), 0, 100);
        _player.Volume = next;
        SyncVolume(next);
        e.Handled = true;
    }

}
