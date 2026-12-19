using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using System.Runtime.InteropServices;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

// The full player page: a large centered artwork on the left, and Up next / Lyrics on the right.
// The library sidebar stays visible; the bottom bar owns playback and track metadata.
public sealed class PlayerPage : UserControl
{
    private readonly PlayerService _player = AppServices.Player;

    private string? _shownTrackId = "?";
    private string? _lyricsFor;
    private string? _lyricsLoadingFor;
    private CancellationTokenSource? _lyricsCts;
    private bool _loaded;
    private PlayerTab _currentTab = PlayerTab.Queue;
    private bool? _narrow;

    private readonly Grid _layoutGrid;
    private readonly Border _leftPane;
    private readonly Border _artHost;
    private readonly Image _coverImage = new() { Stretch = Stretch.UniformToFill };
    private readonly Border _artPlaceholder;
    private readonly Grid _rightPane;
    private readonly global::Avalonia.Controls.Primitives.ToggleButton _queueTabButton;
    private readonly global::Avalonia.Controls.Primitives.ToggleButton _lyricsTabButton;
    private readonly TextBlock _queueSourceText;
    private readonly Grid _queuePanel;
    private readonly StackPanel _queueRowsHost = new();
    private readonly TextBlock _queueEmpty;
    private readonly Grid _lyricsPanel;
    private readonly ScrollViewer _lyricsScroller;
    private readonly TextBlock _lyricsBlock;
    private readonly TextBlock _lyricsFooter;
    private readonly StackPanel _syncedPanel = new() { Spacing = 6, IsVisible = false };
    private readonly List<TextBlock> _syncedBlocks = new();
    private IReadOnlyList<SyncedLine>? _syncedLines;
    private int _currentLineIndex = -1;
    private readonly DispatcherTimer _lyricsTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly TextBlock _lyricsMessageText;
    private readonly StackPanel _lyricsMessagePanel;
    private readonly Button _lyricsSearchButton;
    private readonly ProgressBar _lyricsBusy;
    private readonly List<(string Url, Image Target)> _coverFallbacks = new();
    private int _coverVersion;

    public PlayerPage()
    {
        _layoutGrid = new Grid();
        _layoutGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _layoutGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(0) });
        _layoutGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _layoutGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(400) });

        // Left: art
        _leftPane = new Border { Background = Ui.Transparent, Padding = new Thickness(24) };
        var leftGrid = new Grid();
        _artHost = new Border
        {
            Width = 120,
            Height = 120,
            CornerRadius = new CornerRadius(12),
            ClipToBounds = true,
            Background = Ui.CardBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = _coverImage
        };
        leftGrid.Children.Add(_artHost);
        _artPlaceholder = new Border
        {
            Width = 120,
            Height = 120,
            CornerRadius = new CornerRadius(12),
            Background = Ui.CardBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
            Child = Icons.Create("music_note", 64, Ui.SecondaryTextBrush)
        };
        leftGrid.Children.Add(_artPlaceholder);
        _leftPane.Child = leftGrid;
        _layoutGrid.Children.Add(_leftPane);

        // Right: tabs + panels
        _rightPane = new Grid { Margin = new Thickness(0, 12, 24, 12), RowSpacing = 10 };
        _rightPane.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _rightPane.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(_rightPane, 1);
        _layoutGrid.Children.Add(_rightPane);

        var tabs = new WrapPanel { Orientation = Orientation.Horizontal };
        _queueTabButton = Ui.IconToggle("queue_music", SelectQueueTab, tooltip: "Up next");
        _queueTabButton.Content = TabContent("queue_music", "Up next");
        _queueTabButton.Width = double.NaN;
        _queueTabButton.Padding = new Thickness(14, 6);
        _queueTabButton.CornerRadius = new CornerRadius(8);
        _queueTabButton.IsChecked = true;
        _lyricsTabButton = Ui.IconToggle("lyrics", SelectLyricsTab, tooltip: "Lyrics");
        _lyricsTabButton.Content = TabContent("lyrics", "Lyrics");
        _lyricsTabButton.Width = double.NaN;
        _lyricsTabButton.Padding = new Thickness(14, 6);
        _lyricsTabButton.CornerRadius = new CornerRadius(8);
        _queueTabButton.Margin = new Thickness(0, 0, 4, 4);
        _lyricsTabButton.Margin = new Thickness(0, 0, 4, 4);
        var saveQueue = Ui.Button("Save queue", () => Ui.Fire(SaveQueueAsync), tooltip: "Save queue to a playlist");
        saveQueue.Margin = new Thickness(0, 0, 4, 4);
        var clearQueue = Ui.Button("Clear queue", () => _player.ClearUpcoming(), tooltip: "Remove everything after the playing track");
        clearQueue.Margin = new Thickness(0, 0, 4, 4);
        tabs.Children.Add(_queueTabButton);
        tabs.Children.Add(_lyricsTabButton);
        tabs.Children.Add(saveQueue);
        tabs.Children.Add(clearQueue);
        _rightPane.Children.Add(tabs);

        // Queue panel (star row keeps the list scrollable at short window heights)
        _queuePanel = new Grid { RowSpacing = 8, MinHeight = 0 };
        _queuePanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _queuePanel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 0 });
        _queuePanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(_queuePanel, 1);
        _queueSourceText = Ui.Secondary("This queue");
        _queuePanel.Children.Add(_queueSourceText);
        var queueScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            MinHeight = 0
        };
        queueScroll.Content = _queueRowsHost;
        SmoothScroll.Attach(queueScroll);
        Grid.SetRow(queueScroll, 1);
        _queuePanel.Children.Add(queueScroll);
        _queueEmpty = Ui.Secondary("Nothing in the queue yet. Play a song to get started.");
        _queueEmpty.IsVisible = false;
        Grid.SetRow(_queueEmpty, 2);
        _queuePanel.Children.Add(_queueEmpty);
        _rightPane.Children.Add(_queuePanel);

        // Lyrics panel
        _lyricsPanel = new Grid { IsVisible = false, MinHeight = 0 };
        Grid.SetRow(_lyricsPanel, 1);
        _lyricsBlock = Ui.Text("", size: 17);
        _lyricsBlock.LineHeight = 28;
        _lyricsFooter = Ui.Secondary("", size: 12);
        var lyricsStack = new StackPanel { Spacing = 16, Margin = new Thickness(0, 8, 0, 16) };
        lyricsStack.Children.Add(_lyricsBlock);
        lyricsStack.Children.Add(_syncedPanel);
        lyricsStack.Children.Add(_lyricsFooter);
        _lyricsScroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Content = lyricsStack,
            IsVisible = false,
            MinHeight = 0
        };
        SmoothScroll.Attach(_lyricsScroller);
        _lyricsTimer.Tick += (_, _) => UpdateSyncedHighlight();
        _lyricsPanel.Children.Add(_lyricsScroller);
        _lyricsMessageText = Ui.Secondary("");
        _lyricsSearchButton = Ui.Button("Search Google for lyrics", () => Ui.Fire(LyricsSearchAsync));
        _lyricsMessagePanel = new StackPanel { Spacing = 10, IsVisible = false };
        _lyricsMessagePanel.Children.Add(_lyricsMessageText);
        _lyricsMessagePanel.Children.Add(_lyricsSearchButton);
        _lyricsPanel.Children.Add(_lyricsMessagePanel);
        _lyricsBusy = new ProgressBar
        {
            IsIndeterminate = true, Width = 32, Height = 32, IsVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        _lyricsPanel.Children.Add(_lyricsBusy);
        _rightPane.Children.Add(_lyricsPanel);

        Content = _layoutGrid;
        SizeChanged += (_, e) =>
        {
            ApplyLayout(e.NewSize.Width);
            Dispatcher.UIThread.Post(FitArt);
        };
        DetachedFromVisualTree += (_, _) => Unsubscribe();
    }

    private static Control TabContent(string icon, string text)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        panel.Children.Add(Icons.Create(icon, 18));
        panel.Children.Add(Ui.Text(text, size: 14, weight: FontWeight.SemiBold));
        return panel;
    }

    private void SelectQueueTab() => SelectTab(PlayerTab.Queue, load: true);
    private void SelectLyricsTab() => SelectTab(PlayerTab.Lyrics, load: true);

    public void Load(PlayerTab? tab)
    {
        Subscribe();
        _loaded = true;
        SelectTab(PlayerTab.Queue, load: false);
        RebuildQueue();
        RefreshTrack(null);
        if (tab is { } t) SelectTab(t, load: true);
        ApplyLayout(Bounds.Width);
        FitArt();
    }

    public void SelectTab(PlayerTab tab) => SelectTab(tab, load: true);

    private void SelectTab(PlayerTab tab, bool load)
    {
        _currentTab = tab;
        _queueTabButton.IsChecked = tab == PlayerTab.Queue;
        _lyricsTabButton.IsChecked = tab == PlayerTab.Lyrics;

        _queuePanel.IsVisible = tab == PlayerTab.Queue;
        _lyricsPanel.IsVisible = tab == PlayerTab.Lyrics;

        if (tab == PlayerTab.Lyrics)
        {
            if (_syncedLines is not null) _lyricsTimer.Start();
        }
        else
        {
            _lyricsTimer.Stop();
        }

        if (!load || !_loaded) return;
        if (tab == PlayerTab.Lyrics) Ui.Fire(LoadLyricsAsync);
    }

    private void Subscribe()
    {
        _player.TrackChanged -= OnTrackChanged;
        _player.Queue.Changed -= OnQueueChanged;
        AppServices.RatingChanged -= OnRatingChanged;
        NotInterested.Changed -= OnNotInterestedChanged;
        _player.TrackChanged += OnTrackChanged;
        _player.Queue.Changed += OnQueueChanged;
        AppServices.RatingChanged += OnRatingChanged;
        NotInterested.Changed += OnNotInterestedChanged;
    }

    private void Unsubscribe()
    {
        _loaded = false;
        _player.TrackChanged -= OnTrackChanged;
        _player.Queue.Changed -= OnQueueChanged;
        AppServices.RatingChanged -= OnRatingChanged;
        NotInterested.Changed -= OnNotInterestedChanged;
        _lyricsCts?.Cancel();
        _lyricsTimer.Stop();
    }

    private void OnTrackChanged(Track? track) => Dispatcher.UIThread.Post(() => RefreshTrack(null));
    private void OnQueueChanged() => Dispatcher.UIThread.Post(RebuildQueue);
    private void OnRatingChanged(string videoId, TrackRating rating) => Dispatcher.UIThread.Post(RebuildQueue);
    private void OnNotInterestedChanged() => Dispatcher.UIThread.Post(RebuildQueue);

    private void RefreshTrack(PlayerTab? requestedTab)
    {
        var track = _player.Queue.Current;
        var changed = track?.VideoId != _shownTrackId;

        SetCover(track);
        _artPlaceholder.IsVisible = string.IsNullOrEmpty(track?.ThumbnailUrl)
                                     && string.IsNullOrWhiteSpace(track?.VideoId);
        UpdateQueueSource();
        Dispatcher.UIThread.Post(FitArt);

        if (changed)
        {
            _shownTrackId = track?.VideoId;
            ResetContent();
        }

        if (requestedTab is null && changed && _currentTab == PlayerTab.Lyrics)
            Ui.Fire(LoadLyricsAsync);
    }

    private void ResetContent()
    {
        _lyricsCts?.Cancel();
        _lyricsTimer.Stop();
        _currentLineIndex = -1;
        _syncedLines = null;
        _syncedBlocks.Clear();
        _syncedPanel.Children.Clear();
        _syncedPanel.IsVisible = false;
        _lyricsBlock.IsVisible = true;
        _lyricsFor = null;
        _lyricsLoadingFor = null;

        _lyricsBlock.Text = "";
        _lyricsFooter.Text = "";
        _lyricsScroller.IsVisible = false;
        _lyricsBusy.IsVisible = false;
        if (_player.Queue.Current is null)
            ShowLyricsMessage("Nothing playing.", offerSearch: false);
        else
            _lyricsMessagePanel.IsVisible = false;
    }

    private void RebuildQueue()
    {
        if (!_loaded) return;

        var entries = _player.Queue.Entries();
        _queueRowsHost.Children.Clear();
        foreach (var entry in entries.Where(e =>
                     !AppServices.IsDisliked(e.Track.VideoId) &&
                     !NotInterested.IsBlocked(e.Track.VideoId)))
        {
            var vmEntry = entry;
            _queueRowsHost.Children.Add(Ui.QueueRow(vmEntry.Track, vmEntry.OrderIndex, vmEntry.IsCurrent,
                PlayAtAsync, isPlayed: vmEntry.OrderIndex < _player.Queue.Position,
                onReorder: (from, to) => _player.Queue.MoveOrderTo(from, to),
                customizeMenu: menu =>
                {
                    menu.Items.Add(new Separator());
                    var remove = new MenuItem { Header = "Remove from queue", IsEnabled = !vmEntry.IsCurrent, Icon = Icons.Create("delete", 16) };
                    remove.Click += (_, _) => _player.Queue.RemoveAt(vmEntry.OrderIndex);
                    menu.Items.Add(remove);
                }));
        }

        UpdateQueueSource();
        _queueEmpty.IsVisible = _queueRowsHost.Children.Count == 0;
    }

    private void UpdateQueueSource()
    {
        var title = _player.Queue.SourceTitle;
        if (string.IsNullOrWhiteSpace(title))
        {
            var track = _player.Queue.Current;
            title = track is null ? null : AppServices.Yt.TryGetCachedExtras(track.VideoId)?.QueueTitle;
        }
        _queueSourceText.Text = string.IsNullOrWhiteSpace(title) ? "This queue" : title;
    }

    private Task PlayAtAsync(int orderIndex) => _player.PlayOrderIndexAsync(orderIndex);

    private async Task SaveQueueAsync()
    {
        var tracks = _player.Queue.OrderedTracks;
        if (tracks.Count == 0)
        {
            AppServices.ReportError("There is nothing in the queue to save.");
            return;
        }
        if (!AppServices.Auth.IsSignedIn)
        {
            AppServices.ReportError("Sign in with Google to save this queue to a playlist.");
            return;
        }

        var saved = await Dialogs.SaveToPlaylistAsync(tracks);
        if (!string.IsNullOrWhiteSpace(saved))
            AppServices.ReportInfo(saved);
    }

    private async Task LoadLyricsAsync()
    {
        var track = _player.Queue.Current;
        if (track is null)
        {
            ShowLyricsMessage("Play a song to see its lyrics.", offerSearch: false);
            return;
        }
        if (_lyricsFor == track.VideoId || _lyricsLoadingFor == track.VideoId)
        {
            if (!string.IsNullOrEmpty(_lyricsBlock.Text)) ShowLyrics();
            return;
        }

        _lyricsCts?.Cancel();
        var cts = _lyricsCts = new CancellationTokenSource();
        _lyricsLoadingFor = track.VideoId;

        _lyricsBusy.IsVisible = true;
        _lyricsScroller.IsVisible = false;
        _lyricsMessagePanel.IsVisible = false;
        _lyricsFooter.Text = "";

        try
        {
            var lyrics = await AppServices.GetLyricsAsync(track, cts.Token);
            if (cts.IsCancellationRequested || _player.Queue.Current?.VideoId != track.VideoId) return;

            _lyricsFor = track.VideoId;
            if (lyrics?.SyncedLines is { Count: > 0 } synced)
            {
                ShowSyncedLyrics(synced);
                _lyricsFooter.Text = lyrics.Footer ?? "";
                ShowLyrics();
            }
            else if (lyrics is null || lyrics.IsEmpty)
            {
                ShowLyricsMessage($"Lyrics aren't available for \u201C{track.Title}\u201D.", offerSearch: true);
            }
            else
            {
                _lyricsBlock.Text = lyrics.Text;
                _lyricsFooter.Text = lyrics.Footer ?? "";
                _lyricsScroller.Offset = new Vector(0, 0);
                ShowLyrics();
            }
        }
        catch (OperationCanceledException)
        {
            // a newer track or tab replaced this request
        }
        catch (Exception ex)
        {
            ShowLyricsMessage(ex.Message, offerSearch: true);
        }
        finally
        {
            if (_lyricsLoadingFor == track.VideoId) _lyricsLoadingFor = null;
            if (!cts.IsCancellationRequested)
                _lyricsBusy.IsVisible = false;
        }
    }

    private void ShowSyncedLyrics(IReadOnlyList<SyncedLine> lines)
    {
        _syncedLines = lines;
        _syncedBlocks.Clear();
        _syncedPanel.Children.Clear();
        _lyricsBlock.IsVisible = false;
        _syncedPanel.IsVisible = true;

        foreach (var line in lines)
        {
            var captured = line;
            var block = new TextBlock
            {
                Text = line.Text,
                FontSize = 17,
                LineHeight = 28,
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Foreground = Ui.Brush(0x8C, 0xFF, 0xFF, 0xFF),
                Cursor = new Cursor(StandardCursorType.Hand)
            };
            block.PointerPressed += (_, e) =>
            {
                if (e.GetCurrentPoint(block).Properties.IsLeftButtonPressed)
                    _player.Seek(captured.Time);
            };
            _syncedBlocks.Add(block);
            _syncedPanel.Children.Add(block);
        }

        _currentLineIndex = -1;
        _lyricsScroller.Offset = new Vector(0, 0);
        UpdateSyncedHighlight();
        _lyricsTimer.Start();
    }

    private void UpdateSyncedHighlight()
    {
        if (_syncedLines is null || _syncedBlocks.Count == 0) return;

        var pos = _player.Position;
        var index = -1;
        for (var i = 0; i < _syncedLines.Count; i++)
        {
            if (_syncedLines[i].Time <= pos) index = i;
            else break;
        }
        if (index == _currentLineIndex) return;
        _currentLineIndex = index;

        for (var i = 0; i < _syncedBlocks.Count; i++)
        {
            var block = _syncedBlocks[i];
            if (i == index)
            {
                block.Foreground = Ui.White;
                block.FontWeight = FontWeight.SemiBold;
            }
            else if (i < index)
            {
                block.Foreground = Ui.Brush(0x59, 0xFF, 0xFF, 0xFF);
                block.FontWeight = FontWeight.Normal;
            }
            else
            {
                block.Foreground = Ui.Brush(0x8C, 0xFF, 0xFF, 0xFF);
                block.FontWeight = FontWeight.Normal;
            }
        }

        if (index >= 0 && _currentTab == PlayerTab.Lyrics && _lyricsPanel.IsVisible)
        {
            var target = Math.Max(0, _syncedBlocks[index].Bounds.Y - _lyricsScroller.Viewport.Height * 0.35);
            SmoothScroll.AnimateTo(_lyricsScroller, new Vector(0, target));
        }
    }

    private void ApplyTint(Bitmap? bitmap)
    {
        if (!AppSettings.Current.DynamicTint || bitmap is null)
        {
            _layoutGrid.Background = null;
            return;
        }

        try
        {
            var size = bitmap.PixelSize;
            if (size.Width <= 0 || size.Height <= 0)
            {
                _layoutGrid.Background = null;
                return;
            }

            var stride = size.Width * 4;
            var buffer = new byte[stride * size.Height];
            var handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
            try
            {
                bitmap.CopyPixels(new PixelRect(0, 0, size.Width, size.Height), handle.AddrOfPinnedObject(), stride, 0);
            }
            finally
            {
                handle.Free();
            }

            double r = 0, g = 0, b = 0, w = 0;
            var pixels = size.Width * size.Height;
            var step = Math.Max(1, pixels / 4096);
            for (var i = 0; i < pixels; i += step)
            {
                var o = i * 4; // BGRA8888
                var bb = buffer[o];
                var gg = buffer[o + 1];
                var rr = buffer[o + 2];
                var max = Math.Max(rr, Math.Max(gg, bb));
                var min = Math.Min(rr, Math.Min(gg, bb));
                if (max < 24) continue;
                var sat = (double)(max - min) / max;
                var weight = 0.25 + sat * sat * 2.0;
                r += rr * weight;
                g += gg * weight;
                b += bb * weight;
                w += weight;
            }
            if (w == 0)
            {
                _layoutGrid.Background = null;
                return;
            }

            var avg = Color.FromRgb((byte)(r / w), (byte)(g / w), (byte)(b / w));
            static Color Scale(Color c, double f) =>
                Color.FromRgb((byte)(c.R * f), (byte)(c.G * f), (byte)(c.B * f));

            _layoutGrid.Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops = new GradientStops
                {
                    new GradientStop(Scale(avg, 0.38), 0),
                    new GradientStop(Scale(avg, 0.20), 0.55),
                    new GradientStop(Color.FromRgb(0x12, 0x12, 0x12), 1)
                }
            };
        }
        catch
        {
            _layoutGrid.Background = null;
        }
    }

    private void ShowLyrics()
    {
        _lyricsScroller.IsVisible = true;
        _lyricsMessagePanel.IsVisible = false;
        _lyricsBusy.IsVisible = false;
    }

    private void ShowLyricsMessage(string text, bool offerSearch)
    {
        _lyricsMessageText.Text = text;
        _lyricsSearchButton.IsVisible = offerSearch;
        _lyricsMessagePanel.IsVisible = true;
        _lyricsScroller.IsVisible = false;
    }

    private async Task LyricsSearchAsync()
    {
        var track = _player.Queue.Current;
        if (track is null) return;
        var query = Uri.EscapeDataString($"{track.Title} {track.ArtistLine} lyrics");
        try
        {
            SingleInstance.OpenExternal("https://www.google.com/search?q=" + query);
        }
        catch (Exception ex)
        {
            AppServices.ReportError(ex.Message);
        }
        await Task.CompletedTask;
    }

    private void ApplyLayout(double width)
    {
        if (width <= 0) return;

        var narrow = width < 760;
        if (_narrow == narrow) return;
        _narrow = narrow;
        if (narrow)
        {
            _layoutGrid.RowDefinitions[0].Height = new GridLength(55, GridUnitType.Star);
            _layoutGrid.RowDefinitions[1].Height = new GridLength(45, GridUnitType.Star);
            _layoutGrid.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
            _layoutGrid.ColumnDefinitions[1].Width = new GridLength(0);

            Grid.SetRow(_leftPane, 0);
            Grid.SetColumn(_leftPane, 0);
            Grid.SetRow(_rightPane, 1);
            Grid.SetColumn(_rightPane, 0);
            _rightPane.Margin = new Thickness(24, 10, 24, 12);
        }
        else
        {
            _layoutGrid.RowDefinitions[0].Height = new GridLength(1, GridUnitType.Star);
            _layoutGrid.RowDefinitions[1].Height = new GridLength(0);
            _layoutGrid.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
            _layoutGrid.ColumnDefinitions[1].Width = new GridLength(400);

            Grid.SetRow(_leftPane, 0);
            Grid.SetColumn(_leftPane, 0);
            Grid.SetRow(_rightPane, 0);
            Grid.SetColumn(_rightPane, 1);
            _rightPane.Margin = new Thickness(0, 12, 24, 12);
        }

        FitArt();
    }

    private void SetCover(Track? track)
    {
        var version = ++_coverVersion;
        if (track is null)
        {
            _coverImage.Source = null;
            ApplyTint(null);
            return;
        }

        var candidates = new List<string>();
        var thumb = track.ThumbnailUrl;
        var isYoutubeThumb = thumb?.Contains("i.ytimg.com", StringComparison.OrdinalIgnoreCase) == true
                             || thumb?.Contains("yt3.googleusercontent.com", StringComparison.OrdinalIgnoreCase) == true;

        if (!string.IsNullOrWhiteSpace(track.VideoId) && (isYoutubeThumb || string.IsNullOrWhiteSpace(thumb)))
            candidates.Add($"https://i.ytimg.com/vi/{track.VideoId}/maxresdefault.jpg");
        if (!string.IsNullOrWhiteSpace(track.VideoId))
            candidates.Add($"https://i.ytimg.com/vi/{track.VideoId}/sddefault.jpg");
        if (!string.IsNullOrWhiteSpace(thumb)) candidates.Add(thumb);

        _ = TryCoverAsync(version, track, candidates.Distinct(StringComparer.OrdinalIgnoreCase).ToList());
    }

    private async Task TryCoverAsync(int version, Track track, IReadOnlyList<string> candidates)
    {
        foreach (var candidate in candidates)
        {
            var bitmap = await Thumbnails.GetAsync(candidate, 1200);
            if (bitmap is null) continue;
            if (version != _coverVersion) return;
            Dispatcher.UIThread.Post(() =>
            {
                if (version == _coverVersion)
                {
                    _coverImage.Source = bitmap;
                    ApplyTint(bitmap);
                }
            });
            return;
        }

        if (version != _coverVersion) return;
        var fallback = await Thumbnails.GetAsync(track.ThumbnailUrl, 544);
        if (version == _coverVersion && fallback is not null)
            Dispatcher.UIThread.Post(() =>
            {
                _coverImage.Source = fallback;
                ApplyTint(fallback);
            });
    }

    private void FitArt()
    {
        var width = _leftPane.Bounds.Width;
        var height = _leftPane.Bounds.Height;
        if (width <= 0 || height <= 0) return;

        var size = Math.Max(120, Math.Min(width, height) - 48);
        if (Math.Abs(_artHost.Width - size) < 1) return;
        _artHost.Width = size;
        _artHost.Height = size;
        _artPlaceholder.Width = size;
        _artPlaceholder.Height = size;
        _artPlaceholder.CornerRadius = new CornerRadius(12);
    }
}
