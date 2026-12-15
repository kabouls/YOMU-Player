using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

/// <summary>
/// Signed-in Home: pseudo "For You" shelves plus a vertical Liked Music preview. Signed out it is the normal
/// anonymous Home (Quick picks included).
/// </summary>
public sealed class HomePage : UserControl
{
    private readonly List<Track> _likedTracks = new();
    private bool _shuffle;
    private bool _subscribed;
    private DateTime _lastLoadedAt = DateTime.MinValue;
    private string _lastSessionKey = "";

    private readonly StackPanel _forYouPanel;
    private readonly StackPanel _forYouLoading;
    private readonly TextBlock _forYouEmpty;
    private readonly StackPanel _forYouShelvesHost = new() { Spacing = 4 };
    private readonly StackPanel _likedPanel;
    private readonly TextBlock _likedEmpty;
    private readonly StackPanel _likedRowsHost = new();
    private readonly StackPanel _moreShelvesHost = new();
    private readonly ProgressBar _busy;
    private readonly global::Avalonia.Controls.Primitives.ToggleButton _shuffleToggle;

    public HomePage()
    {
        var rootGrid = new Grid();
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        var pageStack = new StackPanel { Margin = new Thickness(28, 8, 28, 24), Spacing = 8 };
        pageStack.Children.Add(Ui.Text("Home", size: 28, weight: FontWeight.SemiBold));
        scroll.Content = pageStack;
        SmoothScroll.Attach(scroll);

        // For You panel
        _forYouPanel = new StackPanel { Spacing = 4, IsVisible = false };
        var header = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var headerTexts = new StackPanel { Spacing = 2 };
        headerTexts.Children.Add(Ui.Heading("For You"));
        headerTexts.Children.Add(Ui.Secondary("Built from your Liked Music"));
        header.Children.Add(headerTexts);

        var headerButtons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        headerButtons.Children.Add(Ui.Button("Genres", () => Ui.Fire(GenresAsync), tooltip: "Pick a YouTube Music genre for a Home row"));
        _shuffleToggle = Ui.IconToggle("shuffle", () => { }, tooltip: "Shuffle the For You shelves");
        // IconToggle reports its post-click state through Click; use IsChecked after the toggle flips.
        _shuffleToggle.Click += (_, _) => Ui.Fire(ShuffleToggleAsync);
        headerButtons.Children.Add(_shuffleToggle);
        headerButtons.Children.Add(Ui.Button("Refresh", () => Ui.Fire(RefreshAsync)));
        headerButtons.Margin = new Thickness(12, 0, 0, 0);
        Grid.SetColumn(headerButtons, 1);
        header.Children.Add(headerButtons);
        _forYouPanel.Children.Add(header);

        _forYouLoading = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, IsVisible = false };
        _forYouLoading.Children.Add(new ProgressBar
        {
            IsIndeterminate = true,
            Width = 20,
            Height = 20,
            VerticalAlignment = VerticalAlignment.Center
        });
        _forYouLoading.Children.Add(Ui.Secondary("Building For You…"));
        _forYouPanel.Children.Add(_forYouLoading);

        _forYouPanel.Children.Add(_forYouShelvesHost);
        _forYouEmpty = Ui.Secondary("Like songs to build this page.");
        _forYouEmpty.IsVisible = false;
        _forYouPanel.Children.Add(_forYouEmpty);
        pageStack.Children.Add(_forYouPanel);

        // Liked panel
        _likedPanel = new StackPanel { Spacing = 4, Margin = new Thickness(0, 8, 0, 0), IsVisible = false };
        var likedHeader = new Grid();
        likedHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        likedHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        likedHeader.Children.Add(Ui.Heading("Liked Music"));
        var seeAll = Ui.Button("See all", () =>
            AppServices.Navigate(new PageRequest("Liked Music", PageKind.Collection, Item: AppServices.LikedMusic)));
        seeAll.Margin = new Thickness(12, 0, 0, 0);
        Grid.SetColumn(seeAll, 1);
        likedHeader.Children.Add(seeAll);
        _likedPanel.Children.Add(likedHeader);
        _likedEmpty = Ui.Secondary("No liked songs yet.");
        _likedEmpty.IsVisible = false;
        _likedPanel.Children.Add(_likedEmpty);
        _likedPanel.Children.Add(_likedRowsHost);
        pageStack.Children.Add(_likedPanel);

        pageStack.Children.Add(_moreShelvesHost);

        _busy = new ProgressBar
        {
            IsIndeterminate = true,
            Width = 40,
            Height = 40,
            IsVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        rootGrid.Children.Add(scroll);
        rootGrid.Children.Add(_busy);
        Content = rootGrid;

        DetachedFromVisualTree += (_, _) => Unsubscribe();
    }

    public async Task LoadAsync()
    {
        Subscribe();
        var sessionKey = CurrentSessionKey();
        if (sessionKey == _lastSessionKey &&
            DateTime.UtcNow - _lastLoadedAt < TimeSpan.FromSeconds(20) &&
            (_forYouShelvesHost.Children.Count > 0 || _moreShelvesHost.Children.Count > 0))
            return;

        await LoadInternalAsync();
        _lastLoadedAt = DateTime.UtcNow;
        _lastSessionKey = sessionKey;
    }

    private void Subscribe()
    {
        if (_subscribed) return;
        _subscribed = true;
        AppServices.TrackRemoved += OnTrackRemoved;
        AppServices.LikedMusicChanged += OnLikedMusicChanged;
        NotInterested.Changed += OnNotInterestedChanged;
    }

    private void Unsubscribe()
    {
        if (!_subscribed) return;
        _subscribed = false;
        AppServices.TrackRemoved -= OnTrackRemoved;
        AppServices.LikedMusicChanged -= OnLikedMusicChanged;
        NotInterested.Changed -= OnNotInterestedChanged;
    }

    private static string CurrentSessionKey()
    {
        var player = AppServices.Player;
        return string.Join("|", player.SessionHistory.Select(t => t.VideoId)
            .Append(player.Queue.Current?.VideoId ?? ""));
    }

    private void OnNotInterestedChanged() => Dispatcher.UIThread.Post(() => Ui.Fire(LoadForYouAsync));

    private async Task LoadInternalAsync()
    {
        _busy.IsVisible = true;
        try
        {
            var signedIn = AppServices.Auth.IsSignedIn;
            _forYouPanel.IsVisible = signedIn;
            _likedPanel.IsVisible = signedIn;

            if (signedIn)
            {
                var forYouTask = LoadForYouAsync();
                var likedTask = LoadLikedAsync();
                await LoadMoreShelvesAsync(signedIn);
                await Task.WhenAll(forYouTask, likedTask);
            }
            else
            {
                await LoadMoreShelvesAsync(false);
            }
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

    private async Task LoadMoreShelvesAsync(bool signedIn)
    {
        var home = await AppServices.GetBrowseAsync("FEmusic_home", null);
        _moreShelvesHost.Children.Clear();
        foreach (var shelf in home.Shelves)
        {
            if (signedIn && shelf.Title?.Contains("quick picks", StringComparison.OrdinalIgnoreCase) == true)
                continue;
            _moreShelvesHost.Children.Add(Ui.ShelfView(shelf));
        }
    }

    private async Task LoadForYouAsync()
    {
        _forYouLoading.IsVisible = true;
        try
        {
            for (var attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    var genreTask = AppServices.GetGenreRecommendationShelfAsync();
                    var shelves = await AppServices.GetForYouShelvesAsync(_shuffle);
                    var session = SessionTracks();
                    var played = session.Select(t => t.VideoId).ToHashSet(StringComparer.Ordinal);
                    _forYouShelvesHost.Children.Clear();

                    foreach (var shelf in shelves.Take(1))
                    {
                        var items = shelf.Items
                            .Where(i => !played.Contains(i.Track?.VideoId ?? i.VideoId ?? ""))
                            .ToList();
                        if (items.Count > 0)
                            _forYouShelvesHost.Children.Add(Ui.ShelfView(shelf with { Items = items }));
                    }

                    var history = SessionHistoryShelf(session);
                    if (history is not null) _forYouShelvesHost.Children.Add(Ui.ShelfView(history));

                    if (await genreTask is { } genre)
                    {
                        var items = genre.Items
                            .Where(i => !played.Contains(i.Track?.VideoId ?? i.VideoId ?? ""))
                            .ToList();
                        if (items.Count > 0)
                            _forYouShelvesHost.Children.Add(Ui.ShelfView(genre with { Items = items }));
                    }

                    _forYouEmpty.IsVisible = _forYouShelvesHost.Children.Count == 0;
                    return;
                }
                catch (Exception) when (attempt == 0)
                {
                    await Task.Delay(900);
                }
            }
        }
        catch (Exception ex)
        {
            _forYouShelvesHost.Children.Clear();
            _forYouEmpty.Text = "Couldn't build For You. Press Refresh to try again.";
            _forYouEmpty.IsVisible = true;
            AppServices.ReportError(ex.Message);
        }
        finally
        {
            _forYouLoading.IsVisible = false;
        }
    }

    private static List<Track> SessionTracks()
    {
        var player = AppServices.Player;
        var tracks = player.SessionHistory.ToList();
        if (player.Queue.Current is { } current) tracks.Add(current);
        return tracks
            .Where(t => !AppServices.IsDisliked(t.VideoId) && !NotInterested.IsBlocked(t.VideoId))
            .GroupBy(t => t.VideoId, StringComparer.Ordinal)
            .Select(g => g.First())
            .ToList();
    }

    private static Shelf? SessionHistoryShelf(IReadOnlyList<Track> session)
    {
        if (session.Count == 0) return null;
        var picked = session
            .OrderBy(_ => Random.Shared.Next())
            .Take(12)
            .Select(AppServices.ToMedia)
            .ToList();
        return new Shelf("From your session", ShelfStyle.Cards, picked);
    }

    private async Task LoadLikedAsync()
    {
        try
        {
            var liked = await AppServices.GetLikedPreviewAsync(20);
            _likedTracks.Clear();
            _likedTracks.AddRange(liked);
            FillLikedRows();
        }
        catch (Exception ex)
        {
            _likedEmpty.Text = "Couldn't load Liked Music.";
            _likedEmpty.IsVisible = true;
            AppServices.ReportError(ex.Message);
        }
    }

    private async Task GenresAsync()
    {
        var genres = await AppServices.GetGenresAsync();
        if (genres.Count == 0)
        {
            AppServices.ReportError("YouTube Music did not return any genres.");
            return;
        }

        var (result, genre) = await Dialogs.GenrePickerAsync(genres, AppSettings.Current.GenreBrowseId);
        if (result == DialogResult.Primary)
        {
            AppServices.SetGenre(genre);
            await LoadForYouAsync();
        }
        else if (result == DialogResult.Secondary)
        {
            AppServices.SetGenre(null);
            await LoadForYouAsync();
        }
    }

    private void FillLikedRows()
    {
        _likedRowsHost.Children.Clear();
        for (var i = 0; i < _likedTracks.Count; i++)
            _likedRowsHost.Children.Add(Ui.TrackRow(_likedTracks[i], i, PlayLikedAsync, canEditPlaylist: true));
        _likedEmpty.IsVisible = _likedRowsHost.Children.Count == 0;
    }

    private Task PlayLikedAsync(int index)
    {
        if (index < 0 || index >= _likedTracks.Count) return Task.CompletedTask;
        return AppServices.PlayCollectionAsync(_likedTracks, index, shuffle: null, sourceTitle: "Liked Music");
    }

    private async Task ShuffleToggleAsync()
    {
        if (!AppServices.Auth.IsSignedIn) return;
        _shuffle = _shuffleToggle.IsChecked == true;
        _busy.IsVisible = true;
        try { await LoadForYouAsync(); }
        catch (Exception ex) { AppServices.ReportError(ex.Message); }
        finally { _busy.IsVisible = false; }
    }

    private async Task RefreshAsync()
    {
        if (!AppServices.Auth.IsSignedIn) return;
        AppServices.ClearForYouCache();
        _busy.IsVisible = true;
        try { await LoadForYouAsync(); }
        catch (Exception ex) { AppServices.ReportError(ex.Message); }
        finally { _busy.IsVisible = false; }
    }

    private void OnTrackRemoved(string videoId)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var index = _likedTracks.FindIndex(t => t.VideoId == videoId);
            if (index < 0) return;
            _likedTracks.RemoveAt(index);
            FillLikedRows();
        });
    }

    private async void OnLikedMusicChanged()
    {
        try
        {
            var liked = await AppServices.GetLikedPreviewAsync(20);
            Dispatcher.UIThread.Post(() =>
            {
                _likedTracks.Clear();
                _likedTracks.AddRange(liked);
                FillLikedRows();
            });
        }
        catch
        {
            // The next Home visit retries.
        }
    }
}
