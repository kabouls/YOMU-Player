using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

// Lite mode: a tiny window with only the playback essentials. The page, thumbnails and caches are released
// and the process is trimmed, while playback, queue, autoplay, shuffle and repeat carry on exactly as before.
public sealed partial class MainWindow
{
    private Grid BuildLitePanel()
    {
        var panel = new Grid { Background = Ui.Brush(0xFF, 0x00, 0x00, 0x00), Margin = new Thickness(20, 8, 26, 14) };
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Spacing = 8 };
        panel.Children.Add(stack);

        _liteTitle = Ui.Text("Nothing playing", size: 16, weight: FontWeight.SemiBold);
        _liteTitle.MaxLines = 1;
        _liteArtist = Ui.Secondary("", size: 12);
        _liteArtist.MaxLines = 1;
        var titles = new StackPanel { Spacing = 2 };
        titles.Children.Add(_liteTitle);
        titles.Children.Add(_liteArtist);
        stack.Children.Add(titles);

        var controls = new Grid();
        for (var i = 0; i < 7; i++)
            controls.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _liteShuffle = Ui.IconToggle("🔀", () =>
        {
            // ToggleButton flips IsChecked before Click; sync the queue to it.
            AppServices.Player.Queue.Shuffle = _liteShuffle.IsChecked == true;
        }, tooltip: "Shuffle", size: 40);
        _liteShuffle.HorizontalAlignment = HorizontalAlignment.Center;
        Grid.SetColumn(_liteShuffle, 0);
        controls.Children.Add(_liteShuffle);

        var prev = Ui.IconButton("⏮", () => Ui.Fire(() => AppServices.Player.PreviousAsync()), tooltip: "Previous", size: 40, fontSize: 14);
        prev.HorizontalAlignment = HorizontalAlignment.Center;
        Grid.SetColumn(prev, 1);
        controls.Children.Add(prev);

        _litePlayIcon = new TextBlock
        {
            Text = "▶",
            FontSize = 16,
            Foreground = Ui.White,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var play = new Button
        {
            Content = _litePlayIcon,
            Width = 44,
            Height = 44,
            MinWidth = 0,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(22),
            Background = Ui.AccentBrush,
            Foreground = Ui.White,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        ToolTip.SetTip(play, "Play / pause");
        play.Click += (_, _) => AppServices.Player.TogglePause();
        Grid.SetColumn(play, 2);
        controls.Children.Add(play);

        var next = Ui.IconButton("⏭", () => Ui.Fire(() => AppServices.Player.NextAsync()), tooltip: "Next", size: 40, fontSize: 14);
        next.HorizontalAlignment = HorizontalAlignment.Center;
        Grid.SetColumn(next, 3);
        controls.Children.Add(next);

        _liteRepeatIcon = new TextBlock
        {
            Text = "🔁",
            FontSize = 14,
            Foreground = Ui.White,
            Opacity = 0.5,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        _liteRepeatButton = new Button
        {
            Content = _liteRepeatIcon,
            Width = 40,
            Height = 40,
            MinWidth = 0,
            Padding = new Thickness(0),
            Background = Ui.Transparent,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        ToolTip.SetTip(_liteRepeatButton, "Repeat: off / all / one");
        _liteRepeatButton.Click += (_, _) => LiteRepeat();
        Grid.SetColumn(_liteRepeatButton, 4);
        controls.Children.Add(_liteRepeatButton);

        _liteLikeIcon = new TextBlock { Text = "♡", FontSize = 16, Foreground = Ui.White, Opacity = 0.55, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _liteLikeButton = MakeLiteRatingButton(_liteLikeIcon, "Like this song");
        _liteLikeButton.Click += (_, _) => Ui.Fire(() => ToggleLiteRatingAsync(TrackRating.Like));
        Grid.SetColumn(_liteLikeButton, 5);
        controls.Children.Add(_liteLikeButton);

        _liteDislikeIcon = new TextBlock { Text = "👎", FontSize = 14, Foreground = Ui.White, Opacity = 0.55, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _liteDislikeButton = MakeLiteRatingButton(_liteDislikeIcon, "Dislike this song");
        _liteDislikeButton.Click += (_, _) => Ui.Fire(() => ToggleLiteRatingAsync(TrackRating.Dislike));
        Grid.SetColumn(_liteDislikeButton, 6);
        controls.Children.Add(_liteDislikeButton);

        stack.Children.Add(controls);

        // Volume fills the left side; device/settings stay on the right.
        var volumeRow = new Grid();
        volumeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        volumeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var volumeLeft = new Grid();
        volumeLeft.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        volumeLeft.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        volumeLeft.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _liteVolumeIcon = new TextBlock
        {
            Text = "🔊",
            FontSize = 14,
            Foreground = Ui.White,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var mute = new Button
        {
            Content = _liteVolumeIcon,
            Width = 34,
            Height = 34,
            MinWidth = 0,
            Padding = new Thickness(0),
            Background = Ui.Transparent,
            BorderThickness = new Thickness(0)
        };
        ToolTip.SetTip(mute, "Mute");
        mute.Click += (_, _) => AppServices.Player.ToggleMute();
        volumeLeft.Children.Add(mute);

        _liteVolume = new Slider
        {
            Minimum = 0,
            Maximum = 100,
            Value = 70,
            Height = 32,
            Padding = new Thickness(8, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(_liteVolume, 1);
        _liteVolume.ValueChanged += (_, e) =>
        {
            if (!_initialized || _liteVolumeSync) return;
            AppServices.Player.Volume = (int)e.NewValue;
            _liteVolumeText.Text = ((int)e.NewValue).ToString();
        };
        _liteVolume.PointerWheelChanged += (_, e) =>
        {
            var delta = e.Delta.Y;
            if (Math.Abs(delta) < 0.01) return;
            AppServices.Player.Volume += delta > 0 ? 5 : -5;
            e.Handled = true;
        };
        volumeLeft.Children.Add(_liteVolume);

        _liteVolumeText = Ui.Secondary("70", size: 12);
        _liteVolumeText.Width = 26;
        _liteVolumeText.TextAlignment = TextAlignment.Right;
        _liteVolumeText.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_liteVolumeText, 2);
        volumeLeft.Children.Add(_liteVolumeText);
        volumeRow.Children.Add(volumeLeft);

        var rightButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) };
        Grid.SetColumn(rightButtons, 1);
        var devices = Ui.IconButton("🖥", () => Ui.Fire(LiteDevicesAsync), tooltip: "Playback devices", size: 34, fontSize: 14);
        var settings = Ui.IconButton("⚙", () => Ui.Fire(LiteSettingsAsync), tooltip: "Settings", size: 34, fontSize: 14);
        rightButtons.Children.Add(devices);
        rightButtons.Children.Add(settings);
        volumeRow.Children.Add(rightButtons);
        stack.Children.Add(volumeRow);

        var queueScroll = new ScrollViewer
        {
            MaxHeight = 150,
            VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Content = _liteQueueHost
        };
        stack.Children.Add(queueScroll);

        return panel;
    }

    private Button MakeLiteRatingButton(TextBlock icon, string tooltip)
    {
        var button = new Button
        {
            Content = icon,
            Width = 34,
            Height = 34,
            MinWidth = 0,
            Padding = new Thickness(0),
            Background = Ui.Transparent,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Center,
            IsVisible = false,
            IsEnabled = false,
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        ToolTip.SetTip(button, tooltip);
        return button;
    }

    private async Task LiteButtonClickedAsync()
    {
        if (!AppSettings.Current.SkipLiteConfirm)
        {
            var dontAsk = new CheckBox { Content = "Don't show this again", Foreground = Ui.White };
            var body = new StackPanel { Spacing = 14, MaxWidth = 420 };
            body.Children.Add(Ui.Text(
                "Lite mode shrinks the window to basic playback controls and releases the page, pictures and " +
                "caches, so it uses as little memory and CPU as possible.\n\n" +
                "Music keeps playing exactly as before: the queue, related songs, shuffle and repeat all keep " +
                "working. Use \u201CBack to normal mode\u201D to return."));
            body.Children.Add(dontAsk);

            var dialog = new DialogWindow("Switch to Lite mode?", body, "Continue", null, "Cancel");
            var result = await Dialogs.ShowDialogWindowAsync(dialog);
            if (result != DialogResult.Primary) return;

            if (dontAsk.IsChecked == true)
            {
                AppSettings.Current.SkipLiteConfirm = true;
                AppSettings.Save();
            }
        }
        EnterLite();
    }

    private void EnterLite()
    {
        if (_lite) return;

        _maximizedBeforeLite = WindowState == WindowState.Maximized;
        if (WindowState == WindowState.Normal)
        {
            _savedSize = new Size(Width, Height);
            _savedPosition = Position;
        }
        else
        {
            _savedSize = new Size(1280, 820);
            _savedPosition = Position;
        }

        _lite = true;

        _sidebar.IsVisible = false;
        _contentHost.IsVisible = false;
        _bar.IsVisible = false;
        _bar.SetActive(false);
        _searchBox.IsVisible = false;
        _titleLeft.IsVisible = false;
        _titleRight.IsVisible = false;
        _liteExitButton.IsVisible = true;
        _litePanel.IsVisible = true;

        if (WindowState == WindowState.Maximized)
            WindowState = WindowState.Normal;
        CanResize = false;
        Width = 420;
        Height = 360;

        _liteTrackId = null;
        _liteRatingTrackId = null;
        _liteRatingCts?.Cancel();
        UpdateLite();
        AppServices.TrimForLite();
        MemoryTrimmer.Start();
        MemoryTrimmer.TrimNow();
    }

    private void ExitLite()
    {
        if (!_lite) return;
        _lite = false;
        MemoryTrimmer.Stop();

        CanResize = true;
        if (_savedSize.Width > 0)
        {
            Width = _savedSize.Width;
            Height = _savedSize.Height;
        }
        try { Position = _savedPosition; } catch { }
        if (_maximizedBeforeLite)
        {
            try { WindowState = WindowState.Maximized; } catch { }
        }

        _litePanel.IsVisible = false;
        _liteExitButton.IsVisible = false;
        _titleLeft.IsVisible = true;
        _titleRight.IsVisible = true;
        _searchBox.IsVisible = true;
        _sidebar.IsVisible = true;
        _contentHost.IsVisible = true;
        _bar.IsVisible = true;
        _bar.SetActive(true);
        UpdateBackButton();
        if (_currentRequest is { } request && _currentPageControl is PlayerPage)
            _bar.SetPlayerOpen(true);
        else if (_currentRequest is not null)
            _bar.SetPlayerOpen(_currentPageControl is PlayerPage);
    }

    private void UpdateLite()
    {
        var p = AppServices.Player;
        var track = p.Queue.Current;
        if (track?.VideoId != _liteTrackId)
        {
            _liteTrackId = track?.VideoId;
            _liteTitle.Text = track?.Title ?? "Nothing playing";
        }

        if (track?.VideoId != _liteRatingTrackId)
        {
            _liteRatingCts?.Cancel();
            _liteRatingTrackId = track?.VideoId;
            _liteRating = TrackRating.None;
            var visible = track is not null;
            _liteLikeButton.IsVisible = visible;
            _liteDislikeButton.IsVisible = visible;
            if (track is not null && AppServices.Auth.IsSignedIn)
                Ui.Fire(() => LoadLiteRatingAsync(track));
        }
        UpdateLiteRating();

        _liteArtist.Text = p.IsLoading ? "Loading…" : track?.ArtistLine ?? "";
        _litePlayIcon.Text = p.IsPlaying ? "❚❚" : "▶";
        UpdateLiteQueue();

        if ((_liteShuffle.IsChecked == true) != p.Queue.Shuffle)
            _liteShuffle.IsChecked = p.Queue.Shuffle;
        _liteRepeatIcon.Text = p.Queue.Repeat == RepeatMode.One ? "🔂" : "🔁";
        _liteRepeatIcon.Opacity = p.Queue.Repeat == RepeatMode.Off ? 0.5 : 1.0;
        SyncLiteVolume();
    }

    private void UpdateLiteQueue()
    {
        if (!_lite) return;
        var entries = AppServices.Player.Queue.Entries()
            .Where(e => !AppServices.IsDisliked(e.Track.VideoId) &&
                        !NotInterested.IsBlocked(e.Track.VideoId))
            .ToList();
        var position = AppServices.Player.Queue.Position;
        var previous = entries.Where(e => e.OrderIndex < position).TakeLast(10);
        var currentAndNext = entries.Where(e => e.OrderIndex >= position).Take(11);
        var visible = previous.Concat(currentAndNext).ToList();
        var key = string.Join("|", visible.Select(e => e.OrderIndex + ":" + e.Track.VideoId));
        if (key == _liteQueueKey) return;
        _liteQueueKey = key;
        _liteQueueHost.Children.Clear();
        foreach (var entry in visible)
        {
            var captured = entry;
            _liteQueueHost.Children.Add(LiteQueueRow(captured.Track, captured.OrderIndex, captured.IsCurrent,
                captured.OrderIndex < position));
        }
    }

    private Control LiteQueueRow(YomuPlayer.Core.Track track, int orderIndex, bool isCurrent, bool isPlayed)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var status = new TextBlock
        {
            Text = isCurrent ? "▶" : isPlayed ? "✓" : "▶",
            FontSize = 10,
            Foreground = Ui.White,
            Opacity = isCurrent ? 1.0 : isPlayed ? 0.55 : 0.85,
            VerticalAlignment = VerticalAlignment.Center
        };
        grid.Children.Add(status);

        var texts = new StackPanel { Spacing = 1 };
        texts.Margin = new Thickness(7, 0, 0, 0);
        Grid.SetColumn(texts, 1);
        var title = Ui.Text(track.Title, size: 12, weight: isCurrent ? FontWeight.SemiBold : FontWeight.Normal);
        title.MaxLines = 1;
        texts.Children.Add(title);
        var sub = Ui.Secondary(track.ArtistLine, size: 11);
        sub.MaxLines = 1;
        texts.Children.Add(sub);
        grid.Children.Add(texts);

        var row = new Border
        {
            Child = grid,
            Padding = new Thickness(4, 3),
            CornerRadius = new CornerRadius(5),
            Background = isCurrent ? Ui.Brush(0xFF, 0x2A, 0x2A, 0x2A) : Ui.Transparent,
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        row.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(row).Properties.IsLeftButtonPressed)
                Ui.Fire(() => AppServices.Player.PlayOrderIndexAsync(orderIndex));
        };
        return row;
    }

    private async Task LiteDevicesAsync()
    {
        var names = string.Join("\n", AppServices.Devices.Select(d => d.DeviceName));
        await Dialogs.InfoAsync("Playback devices",
            string.IsNullOrWhiteSpace(names) ? "This PC" : "This PC\n" + names);
    }

    private async Task LiteSettingsAsync()
    {
        var settings = AppSettings.Current;
        var labels = new[]
        {
            "High (opus, ~130 kbps)",
            "Balanced (opus, ~70 kbps)",
            "Data saver (~50 kbps)"
        };
        var radios = new List<RadioButton>();
        var body = new StackPanel { Spacing = 12, MinWidth = 320 };
        body.Children.Add(Ui.Text("Audio quality"));
        for (var i = 0; i < labels.Length; i++)
        {
            var radio = new RadioButton
            {
                Content = labels[i],
                GroupName = "LiteQuality",
                IsChecked = Math.Clamp(settings.Quality, 0, 2) == i,
                Foreground = Ui.White
            };
            radios.Add(radio);
            body.Children.Add(radio);
        }
        var autoplay = new CheckBox
        {
            Content = "Autoplay similar songs",
            IsChecked = settings.Autoplay,
            Foreground = Ui.White
        };
        body.Children.Add(autoplay);

        var dialog = new DialogWindow("Playback settings", body, "Save", null, "Cancel");
        var result = await Dialogs.ShowDialogWindowAsync(dialog);
        if (result != DialogResult.Primary) return;

        var quality = radios.FindIndex(r => r.IsChecked == true);
        settings.Quality = Math.Clamp(quality < 0 ? settings.Quality : quality, 0, 2);
        settings.Autoplay = autoplay.IsChecked == true;
        AppSettings.Save();
        AppServices.Player.Quality = (AudioQuality)settings.Quality;
        AppServices.Player.Autoplay = settings.Autoplay;
        AppServices.ReportInfo("Playback settings saved.");
    }

    private void SyncLiteVolume()
    {
        if (!_initialized) return;

        var volume = AppServices.Player.Volume;
        if ((int)_liteVolume.Value != volume)
        {
            _liteVolumeSync = true;
            _liteVolume.Value = volume;
            _liteVolumeSync = false;
        }
        _liteVolumeText.Text = volume.ToString();
        _liteVolumeIcon.Text = volume == 0 ? "🔇" : "🔊";
    }

    private void UpdateLiteRating()
    {
        var enabled = _liteRatingTrackId is not null && AppServices.Auth.IsSignedIn;
        _liteLikeButton.IsEnabled = enabled;
        _liteDislikeButton.IsEnabled = enabled;
        var liked = _liteRating == TrackRating.Like;
        var disliked = _liteRating == TrackRating.Dislike;
        _liteLikeIcon.Text = liked ? "♥" : "♡";
        _liteLikeIcon.Opacity = liked ? 1.0 : 0.55;
        _liteDislikeIcon.Opacity = disliked ? 1.0 : 0.55;
        ToolTip.SetTip(_liteLikeButton,
            !AppServices.Auth.IsSignedIn ? "Sign in to like songs"
            : liked ? "Remove like" : "Like this song");
        ToolTip.SetTip(_liteDislikeButton,
            !AppServices.Auth.IsSignedIn ? "Sign in to dislike songs"
            : disliked ? "Remove dislike" : "Dislike this song");
    }

    private async Task LoadLiteRatingAsync(YomuPlayer.Core.Track track)
    {
        var cts = new CancellationTokenSource();
        _liteRatingCts = cts;
        try
        {
            var rating = await AppServices.GetTrackRatingAsync(track, cts.Token);
            if (cts.IsCancellationRequested || AppServices.Player.Queue.Current?.VideoId != track.VideoId)
                return;
            _liteRating = rating;
            UpdateLiteRating();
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

    private async Task ToggleLiteRatingAsync(TrackRating target)
    {
        var track = AppServices.Player.Queue.Current;
        if (track is null) return;
        if (!AppServices.Auth.IsSignedIn)
        {
            AppServices.ReportError("Sign in with Google to like or dislike songs.");
            return;
        }

        var next = _liteRating == target ? TrackRating.None : target;
        _liteLikeButton.IsEnabled = false;
        _liteDislikeButton.IsEnabled = false;
        try
        {
            await AppServices.SetTrackRatingAsync(track, next);
            if (AppServices.Player.Queue.Current?.VideoId == track.VideoId)
            {
                _liteRating = next;
                UpdateLiteRating();
            }
        }
        catch (Exception ex)
        {
            AppServices.ReportError(ex.Message);
        }
        finally
        {
            UpdateLiteRating();
        }
    }

    private void LiteRepeat()
    {
        var queue = AppServices.Player.Queue;
        queue.Repeat = queue.Repeat switch
        {
            RepeatMode.Off => RepeatMode.All,
            RepeatMode.All => RepeatMode.One,
            _ => RepeatMode.Off
        };
        UpdateLite();
    }
}
