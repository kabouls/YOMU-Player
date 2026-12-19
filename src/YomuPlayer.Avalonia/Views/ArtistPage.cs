using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

// A basic artist page: the artist's own shelves (top songs, albums, singles, videos, similar artists) under a Play / Shuffle header.
public sealed class ArtistPage : UserControl
{
    private IReadOnlyList<Track> _songs = Array.Empty<Track>();

    private readonly TextBlock _nameText;
    private readonly Border _coverBorder;
    private readonly TextBlock _aboutText;
    private readonly StackPanel _shelvesHost = new();
    private readonly TextBlock _emptyText;
    private readonly Button _playButton;
    private readonly Button _shuffleButton;
    private readonly ProgressBar _busy;

    public ArtistPage()
    {
        var rootGrid = new Grid();
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        var pageStack = new StackPanel { Margin = new Thickness(28, 8, 28, 24), Spacing = 10 };
        scroll.Content = pageStack;
        SmoothScroll.Attach(scroll);

        var header = new Grid { Margin = new Thickness(0, 8, 0, 8) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _coverBorder = new Border
        {
            Width = 168,
            Height = 168,
            CornerRadius = new CornerRadius(84),
            ClipToBounds = true,
            Background = Ui.CardBrush
        };
        header.Children.Add(_coverBorder);

        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 8 };
        texts.Margin = new Thickness(24, 0, 0, 0);
        Grid.SetColumn(texts, 1);
        _nameText = Ui.Text("", size: 32, weight: FontWeight.SemiBold);
        _nameText.MaxLines = 2;
        texts.Children.Add(_nameText);
        _aboutText = Ui.Secondary("");
        _aboutText.MaxLines = 4;
        _aboutText.IsVisible = false;
        texts.Children.Add(_aboutText);
        var buttons = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        _playButton = Ui.IconTextButton("play_arrow", "Play", () => Ui.Fire(PlayAsync), accent: true, tooltip: "Play top songs");
        _playButton.IsEnabled = false;
        _playButton.Margin = new Thickness(0, 0, 10, 6);
        _shuffleButton = Ui.IconTextButton("shuffle", "Shuffle", () => Ui.Fire(ShuffleAsync), tooltip: "Shuffle top songs");
        _shuffleButton.IsEnabled = false;
        _shuffleButton.Margin = new Thickness(0, 0, 10, 6);
        buttons.Children.Add(_playButton);
        buttons.Children.Add(_shuffleButton);
        _busy = new ProgressBar
        {
            IsIndeterminate = true, Width = 28, Height = 28, IsVisible = false,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 6)
        };
        buttons.Children.Add(_busy);
        texts.Children.Add(buttons);
        header.Children.Add(texts);
        pageStack.Children.Add(header);

        bool? compactState = null;
        void ApplyHeaderWidth(double width)
        {
            if (width <= 0) return;
            var compact = width < 520;
            if (compactState == compact) return;
            compactState = compact;
            var size = compact ? 112 : 168;
            _coverBorder.Width = size;
            _coverBorder.Height = size;
            _coverBorder.CornerRadius = new CornerRadius(size / 2);
            texts.Margin = compact ? new Thickness(16, 0, 0, 0) : new Thickness(24, 0, 0, 0);
            _nameText.FontSize = compact ? 24 : 32;
            _aboutText.MaxLines = compact ? 3 : 4;
            _nameText.MaxLines = compact ? 3 : 2;
        }
        header.SizeChanged += (_, e) => ApplyHeaderWidth(e.NewSize.Width);

        _emptyText = Ui.Secondary("Nothing here yet.");
        _emptyText.IsVisible = false;
        pageStack.Children.Add(_emptyText);
        pageStack.Children.Add(_shelvesHost);

        rootGrid.Children.Add(scroll);
        Content = rootGrid;
    }

    public async Task LoadAsync(PageRequest request)
    {
        if (request.BrowseId is not { } channelId) return;
        _nameText.Text = request.Title;
        SetCover(request.Item?.ThumbnailUrl);

        _busy.IsVisible = true;
        try
        {
            var page = await AppServices.GetArtistAsync(channelId, request.Title);
            if (!string.IsNullOrWhiteSpace(page.Title)) _nameText.Text = page.Title;
            if (page.ThumbnailUrl is not null) SetCover(page.ThumbnailUrl);
            if (!string.IsNullOrWhiteSpace(page.Description))
            {
                _aboutText.Text = page.Description;
                _aboutText.IsVisible = true;
            }

            _shelvesHost.Children.Clear();
            foreach (var shelf in page.Shelves) _shelvesHost.Children.Add(Ui.ShelfView(shelf));
            _emptyText.IsVisible = _shelvesHost.Children.Count == 0;

            var songShelf = page.Shelves.FirstOrDefault(s => s.Items.Any(i => i.Kind == MediaKind.Song && i.Track is not null));
            _songs = (songShelf?.Items ?? page.Shelves.SelectMany(s => s.Items))
                .Where(i => i.IsTrack && i.Track is not null)
                .Select(i => i.Track!)
                .Take(25)
                .ToList();
            _playButton.IsEnabled = _shuffleButton.IsEnabled = _songs.Count > 0;
            AppServices.Prefetch(_songs.FirstOrDefault());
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

    private void SetCover(string? url)
    {
        _coverBorder.Child = new ArtImage(url, 400);
    }

    private async Task PlayAsync() =>
        await AppServices.PlayCollectionAsync(_songs, 0, shuffle: false);

    private async Task ShuffleAsync() =>
        await AppServices.PlayCollectionAsync(_songs, Random.Shared.Next(Math.Max(1, _songs.Count)), shuffle: true);
}
