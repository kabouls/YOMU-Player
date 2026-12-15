using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using System.Collections.ObjectModel;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

// An album or playlist: header with Play / Shuffle, then every loaded track. Signed-in account playlists load a
// page at a time so a 900-track Liked Music collection does not cost dozens of requests up front.
public sealed class CollectionPage : UserControl
{
    private readonly List<Track> _tracks = new();
    private MediaItem? _item;
    private string? _nextPageToken;
    private string _sourceTitle = "";
    private bool _subscribed;

    private readonly TextBlock _titleText;
    private readonly TextBlock _subtitleText;
    private readonly Border _kindPill;
    private readonly TextBlock _kindText;
    private readonly TextBlock _statsText;
    private readonly Border _coverBorder;
    private readonly Grid _collageGrid;
    private readonly Image[] _collageImages = new Image[4];
    private readonly Border[] _stackBars = new Border[2];
    private readonly Button _playAllButton;
    private readonly Button _shuffleButton;
    private readonly Button _deleteButton;
    private readonly ProgressBar _busy;
    private readonly Button _loadMoreButton;
    private readonly StackPanel _artistLinksRow;
    private readonly TextBlock _artistLinksLabel;
    private readonly WrapPanel _artistLinks;
    private readonly ObservableCollection<TrackRowData> _rowItems = new();

    private sealed record TrackRowData(Track Track, int Index, Func<int, Task> Play, bool CanEdit);
    private readonly TextBlock _emptyText;

    public CollectionPage()
    {
        // Fixed header + virtualized track list: a 900-track Liked Music collection realizes only
        // the visible rows (and their artwork requests) instead of building every row up front.
        var rootGrid = new Grid();
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new Grid { Margin = new Thickness(28, 8, 28, 12) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var coverHost = new Grid { Width = 224, Height = 234, VerticalAlignment = VerticalAlignment.Top };
        for (var i = 0; i < 2; i++)
        {
            var bar = new Border
            {
                Height = 5,
                Margin = new Thickness(i == 0 ? 28 : 14, i == 0 ? 0 : 7, i == 0 ? 28 : 14, 0),
                VerticalAlignment = VerticalAlignment.Top,
                CornerRadius = new CornerRadius(3),
                Background = i == 0 ? Ui.Brush(0xFF, 0x2B, 0x2B, 0x2B) : Ui.Brush(0xFF, 0x45, 0x45, 0x45),
                IsVisible = false
            };
            _stackBars[i] = bar;
            coverHost.Children.Add(bar);
        }
        _coverBorder = new Border
        {
            Width = 224,
            Height = 224,
            VerticalAlignment = VerticalAlignment.Bottom,
            CornerRadius = new CornerRadius(12),
            ClipToBounds = true,
            Background = Ui.CardBrush
        };
        _collageGrid = new Grid { IsVisible = false };
        _collageGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _collageGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _collageGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _collageGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var i = 0; i < 4; i++)
        {
            var img = new Image { Stretch = Stretch.UniformToFill };
            _collageImages[i] = img;
            var cell = new Border { Background = Ui.Brush(0xFF, 0x18, 0x18, 0x18), Child = img };
            Grid.SetRow(cell, i / 2);
            Grid.SetColumn(cell, i % 2);
            _collageGrid.Children.Add(cell);
        }
        _coverBorder.Child = _collageGrid;
        coverHost.Children.Add(_coverBorder);
        header.Children.Add(coverHost);

        var headerTexts = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Spacing = 8 };
        headerTexts.Margin = new Thickness(28, 0, 0, 0);
        Grid.SetColumn(headerTexts, 1);
        _kindPill = new Border
        {
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8, 3),
            HorizontalAlignment = HorizontalAlignment.Left
        };
        _kindText = new TextBlock { FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = Ui.White };
        _kindPill.Child = _kindText;
        headerTexts.Children.Add(_kindPill);
        _titleText = Ui.Text("", size: 32, weight: FontWeight.SemiBold);
        _titleText.MaxLines = 2;
        headerTexts.Children.Add(_titleText);
        _subtitleText = Ui.Secondary("");
        headerTexts.Children.Add(_subtitleText);

        _artistLinksRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, IsVisible = false };
        _artistLinksLabel = Ui.Secondary("");
        _artistLinksRow.Children.Add(_artistLinksLabel);
        _artistLinks = new WrapPanel { Orientation = Orientation.Horizontal };
        _artistLinksRow.Children.Add(_artistLinks);
        headerTexts.Children.Add(_artistLinksRow);

        _statsText = Ui.Secondary("");
        headerTexts.Children.Add(_statsText);

        var headerButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 8, 0, 0) };
        _playAllButton = Ui.IconTextButton("play_arrow", "Play", () => Ui.Fire(PlayAllAsync), accent: true);
        _playAllButton.IsEnabled = false;
        _shuffleButton = Ui.IconTextButton("shuffle", "Shuffle", () => Ui.Fire(ShuffleAsync));
        _shuffleButton.IsEnabled = false;
        _deleteButton = Ui.IconTextButton("delete", "Delete", () => Ui.Fire(DeleteAsync), tooltip: "Delete this playlist");
        _deleteButton.IsVisible = false;
        _busy = new ProgressBar { IsIndeterminate = true, Width = 28, Height = 28, IsVisible = false, VerticalAlignment = VerticalAlignment.Center };
        headerButtons.Children.Add(_playAllButton);
        headerButtons.Children.Add(_shuffleButton);
        headerButtons.Children.Add(_deleteButton);
        headerButtons.Children.Add(_busy);
        headerTexts.Children.Add(headerButtons);
        header.Children.Add(headerTexts);
        Grid.SetRow(header, 0);
        rootGrid.Children.Add(header);

        var tracksView = new ItemsControl
        {
            ItemsSource = _rowItems,
            ItemsPanel = new global::Avalonia.Controls.Templates.FuncTemplate<Panel>(() => new VirtualizingStackPanel()),
            // Null data arrives while containers are being recycled after a scroll.
            ItemTemplate = new global::Avalonia.Controls.Templates.FuncDataTemplate<TrackRowData>(
                (data, _) => data is null ? new Border() : Ui.TrackRow(data.Track, data.Index, data.Play, data.CanEdit)),
            Margin = new Thickness(20, 0, 20, 0)
        };
        var scroll = new ScrollViewer
        {
            Content = tracksView,
            VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
        };

        var listHost = new Grid();
        Grid.SetRow(listHost, 1);
        _emptyText = Ui.Secondary("No songs yet.");
        _emptyText.IsVisible = false;
        _emptyText.Margin = new Thickness(28, 8, 0, 0);
        SmoothScroll.Attach(scroll);
        listHost.Children.Add(scroll);
        listHost.Children.Add(_emptyText);
        rootGrid.Children.Add(listHost);

        _loadMoreButton = Ui.Button("Load more", () => Ui.Fire(LoadMoreAsync));
        _loadMoreButton.HorizontalAlignment = HorizontalAlignment.Center;
        _loadMoreButton.Margin = new Thickness(0, 8, 0, 16);
        _loadMoreButton.IsVisible = false;
        Grid.SetRow(_loadMoreButton, 2);
        rootGrid.Children.Add(_loadMoreButton);

        Content = rootGrid;
        DetachedFromVisualTree += (_, _) => Unsubscribe();
    }

    public async Task LoadAsync(PageRequest request)
    {
        if (request.Item is not { } item) return;
        Subscribe();
        _item = item;
        _titleText.Text = item.Title;
        _sourceTitle = item.Title;
        _subtitleText.Text = item.Subtitle;
        _kindText.Text = Kinds.Label(item.Kind);
        _kindPill.Background = Kinds.Brush(item.Kind);
        _kindPill.IsVisible = _kindText.Text.Length > 0;
        _deleteButton.IsVisible = item.Kind == MediaKind.Playlist && item.CanEdit
                                  && item.PlaylistId is not "LM" and not "LL";
        SetCover(item.ThumbnailUrl);
        var stacked = item.Kind == MediaKind.Playlist;
        foreach (var bar in _stackBars) bar.IsVisible = stacked;

        _busy.IsVisible = true;
        try
        {
            var data = await AppServices.LoadCollectionPageAsync(item, null);
            _nextPageToken = data.NextPageToken;

            if (!string.IsNullOrWhiteSpace(data.Title) && item.Title is "Playlist" or "Album")
            {
                _titleText.Text = data.Title;
                _sourceTitle = data.Title;
            }
            var cover = item.ThumbnailUrl ?? data.ThumbnailUrl ?? data.Tracks.FirstOrDefault()?.ThumbnailUrl;
            SetCover(cover);
            UpdateCover(item, data.Tracks);

            if (data.Tracks.Count == 0)
            {
                _statsText.Text = "No songs yet";
                _emptyText.IsVisible = true;
                _loadMoreButton.IsVisible = false;
                return;
            }

            AddTracks(data.Tracks);
            UpdateStats();

            var topArtists = _tracks.SelectMany(t => t.Artists)
                .GroupBy(a => a.Name)
                .OrderByDescending(g => g.Count())
                .Take(item.Kind == MediaKind.Album ? 2 : 4)
                .Select(g => g.First())
                .ToList();
            if (topArtists.Count > 0)
            {
                _artistLinksLabel.Text = item.Kind == MediaKind.Album ? "By " : "Top artists:";
                _artistLinks.Children.Clear();
                for (var i = 0; i < topArtists.Count; i++)
                {
                    var artist = topArtists[i];
                    var label = i == topArtists.Count - 1 ? artist.Name : artist.Name + ",";
                    var link = new Button
                    {
                        Content = Ui.Secondary(label),
                        Padding = new Thickness(0),
                        MinHeight = 0,
                        Background = Ui.Transparent,
                        BorderThickness = new Thickness(0)
                    };
                    link.Click += (_, _) => AppServices.OpenArtist(artist);
                    _artistLinks.Children.Add(link);
                }
                _artistLinksRow.IsVisible = true;
            }

            _playAllButton.IsEnabled = true;
            _shuffleButton.IsEnabled = true;
            _loadMoreButton.IsVisible = _nextPageToken is not null;
        }
        catch (Exception ex)
        {
            AppServices.ReportError(ex.Message);
        }
        finally
        {
            _busy.IsVisible = false;
        }
    }

    private void Subscribe()
    {
        if (_subscribed) return;
        _subscribed = true;
        AppServices.TrackRemoved += OnTrackRemoved;
    }

    private void Unsubscribe()
    {
        if (!_subscribed) return;
        _subscribed = false;
        AppServices.TrackRemoved -= OnTrackRemoved;
    }

    private void SetCover(string? url)
    {
        _collageGrid.IsVisible = false;
        // Keep the collage grid as the border child; a plain ArtImage replaces it when there is no collage,
        // and UpdateCover swaps back when a playlist collage is available.
        if (_coverBorder.Child is not ArtImage)
            _coverBorder.Child = new ArtImage(url, 480);
        else
            ((ArtImage)_coverBorder.Child).SetUrl(url, 480);
    }

    private void AddTracks(IReadOnlyList<Track> tracks)
    {
        foreach (var track in tracks)
        {
            var index = _tracks.Count;
            _tracks.Add(track);
            _rowItems.Add(new TrackRowData(track, index, PlayFromAsync, _item?.CanEdit == true));
        }
    }

    private void OnTrackRemoved(string videoId)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!_tracks.Any(t => t.VideoId == videoId)) return;

            _tracks.RemoveAll(t => t.VideoId == videoId);
            _rowItems.Clear();
            for (var i = 0; i < _tracks.Count; i++)
                _rowItems.Add(new TrackRowData(_tracks[i], i, PlayFromAsync, _item?.CanEdit == true));

            if (_tracks.Count == 0)
            {
                _statsText.Text = "No songs yet";
                _emptyText.IsVisible = true;
                _playAllButton.IsEnabled = false;
                _shuffleButton.IsEnabled = false;
                _loadMoreButton.IsVisible = false;
            }
            else
            {
                _emptyText.IsVisible = false;
                UpdateStats();
            }

            if (_item is { } item) UpdateCover(item, _tracks);
        });
    }

    private void UpdateCover(MediaItem item, IReadOnlyList<Track> tracks)
    {
        if (item.Kind != MediaKind.Playlist)
        {
            SetCover(item.ThumbnailUrl);
            return;
        }

        var urls = tracks
            .Where(t => !string.IsNullOrWhiteSpace(t.ThumbnailUrl))
            .Select(t => t.ThumbnailUrl!)
            .Take(4)
            .ToList();
        if (urls.Count == 0)
        {
            SetCover(item.ThumbnailUrl);
            return;
        }

        for (var i = 0; i < _collageImages.Length; i++)
        {
            var source = Thumbnails.GetCached(urls[i % urls.Count], 224);
            _collageImages[i].Source = source;
            if (source is null)
            {
                var url = urls[i % urls.Count];
                var img = _collageImages[i];
                _ = Thumbnails.GetAsync(url, 224).ContinueWith(t =>
                {
                    if (t.Result is not null)
                        Dispatcher.UIThread.Post(() => img.Source = t.Result);
                }, TaskScheduler.Default);
            }
        }
        _coverBorder.Child = _collageGrid;
        _collageGrid.IsVisible = true;
    }

    private void UpdateStats()
    {
        var total = TimeSpan.FromSeconds(_tracks.Sum(t => t.Duration?.TotalSeconds ?? 0));
        _statsText.Text = total > TimeSpan.Zero
            ? $"{_tracks.Count} songs • {Describe(total)}"
            : $"{_tracks.Count} songs";
    }

    private async Task LoadMoreAsync()
    {
        if (_item is null || _nextPageToken is null) return;

        _loadMoreButton.IsEnabled = false;
        try
        {
            var data = await AppServices.LoadCollectionPageAsync(_item, _nextPageToken);
            AddTracks(data.Tracks);
            _nextPageToken = data.NextPageToken;
            UpdateStats();
            _playAllButton.IsEnabled = _tracks.Count > 0;
            _shuffleButton.IsEnabled = _tracks.Count > 0;
            _loadMoreButton.IsVisible = _nextPageToken is not null;
        }
        catch (Exception ex)
        {
            AppServices.ReportError(ex.Message);
        }
        finally
        {
            _loadMoreButton.IsEnabled = true;
        }
    }

    private async Task DeleteAsync()
    {
        if (_item is not { } item) return;
        if (!await Dialogs.ConfirmDeletePlaylistAsync(item.Title)) return;

        try
        {
            await AppServices.DeletePlaylistAsync(item);
            AppServices.Navigate(new PageRequest("Home", PageKind.Home, "FEmusic_home"));
        }
        catch (Exception ex)
        {
            AppServices.ReportError(ex.Message);
        }
    }

    private static string Describe(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours} hr {t.Minutes} min" : $"{Math.Max(1, t.Minutes)} min";

    private async Task PlayAllAsync() =>
        await AppServices.PlayCollectionAsync(_tracks, 0, shuffle: false, sourceTitle: _sourceTitle);

    private async Task ShuffleAsync() =>
        await AppServices.PlayCollectionAsync(_tracks, Random.Shared.Next(_tracks.Count), shuffle: true,
            sourceTitle: _sourceTitle);

    private Task PlayFromAsync(int index) =>
        AppServices.PlayCollectionAsync(_tracks, index, shuffle: null, sourceTitle: _sourceTitle);
}
