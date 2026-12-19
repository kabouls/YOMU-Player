using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using YomuPlayer.Core;
// Kept explicit for the Hand cursor on filter chips.

namespace YomuPlayer.Avalonia;

public sealed class SearchPage : UserControl
{
    private static readonly (string Label, MediaKind? Kind)[] Filters =
    {
        ("All", null),
        ("Songs", MediaKind.Song),
        ("Artists", MediaKind.Artist),
        ("Albums", MediaKind.Album),
        ("Videos", MediaKind.Video),
        ("Playlists", MediaKind.Playlist)
    };

    private readonly HashSet<MediaKind> _filter = new();
    private readonly List<Button> _chips = new();
    private IReadOnlyList<MediaItem> _results = Array.Empty<MediaItem>();
    private MediaItem? _hero;
    private IReadOnlyList<Track> _heroSongs = Array.Empty<Track>();

    private readonly TextBlock _pageTitle;
    private readonly StackPanel _heroPanel;
    private readonly Border _heroArtBorder;
    private readonly TextBlock _heroTitle;
    private readonly TextBlock _heroSubtitle;
    private readonly Border _heroPill;
    private readonly TextBlock _heroKind;
    private readonly TextBlock _heroPrimaryText;
    private readonly global::Avalonia.Controls.Shapes.Path _heroPrimaryIcon;
    private Button _heroPrimaryButton = null!;
    private Button? _heroShuffleButton;
    private Button? _heroOpenButton;
    private readonly TextBlock _emptyText;
    private readonly StackPanel _itemsHost = new();
    private readonly ProgressBar _busy;

    public SearchPage()
    {
        var rootGrid = new Grid();
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        var pageStack = new StackPanel { Margin = new Thickness(28, 8, 28, 24), Spacing = 10 };
        scroll.Content = pageStack;
        SmoothScroll.Attach(scroll);

        _pageTitle = Ui.Text("", size: 26, weight: FontWeight.SemiBold);
        pageStack.Children.Add(_pageTitle);

        var filterPanel = new WrapPanel { Orientation = Orientation.Horizontal };
        BuildChips(filterPanel);
        pageStack.Children.Add(filterPanel);

        // Hero (first result, large)
        _heroPanel = new StackPanel { Spacing = 12, IsVisible = false };
        var heroRow = new Grid();
        heroRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heroRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _heroArtBorder = new Border
        {
            Width = 168,
            Height = 168,
            CornerRadius = new CornerRadius(12),
            ClipToBounds = true,
            Background = Ui.CardBrush
        };
        heroRow.Children.Add(_heroArtBorder);

        var heroTexts = new StackPanel { Spacing = 6, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 0, 0) };
        _heroPill = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 2), HorizontalAlignment = HorizontalAlignment.Left };
        _heroKind = new TextBlock { FontSize = 10, FontWeight = FontWeight.SemiBold, Foreground = Ui.White };
        _heroPill.Child = _heroKind;
        heroTexts.Children.Add(_heroPill);
        _heroTitle = Ui.Text("", size: 24, weight: FontWeight.SemiBold);
        _heroTitle.TextWrapping = TextWrapping.Wrap;
        _heroTitle.MaxLines = 2;
        heroTexts.Children.Add(_heroTitle);
        _heroSubtitle = Ui.Secondary("");
        heroTexts.Children.Add(_heroSubtitle);

        var heroButtons = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        _heroPrimaryIcon = Icons.Create("play_arrow", 18);
        _heroPrimaryText = new TextBlock { Text = "Play", FontSize = 14, Foreground = Ui.White, VerticalAlignment = VerticalAlignment.Center };
        var primaryContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        primaryContent.Children.Add(_heroPrimaryIcon);
        primaryContent.Children.Add(_heroPrimaryText);
        _heroPrimaryButton = new Button
        {
            Content = primaryContent,
            Padding = new Thickness(20, 10),
            CornerRadius = new CornerRadius(8),
            Background = Ui.AccentBrush,
            Foreground = Ui.White,
            BorderThickness = new Thickness(0)
        };
        _heroPrimaryButton.Click += (_, _) => Ui.Fire(HeroPrimaryAsync);
        _heroPrimaryButton.Margin = new Thickness(0, 0, 8, 6);
        heroButtons.Children.Add(_heroPrimaryButton);
        _heroShuffleButton = Ui.IconTextButton("shuffle", "Shuffle", () => Ui.Fire(HeroShuffleAsync));
        _heroShuffleButton.Margin = new Thickness(0, 0, 8, 6);
        _heroOpenButton = Ui.IconTextButton("open_in_new", "Open", () => Ui.Fire(HeroOpenAsync));
        _heroOpenButton.Margin = new Thickness(0, 0, 8, 6);
        heroButtons.Children.Add(_heroShuffleButton);
        heroButtons.Children.Add(_heroOpenButton);
        heroTexts.Children.Add(heroButtons);
        heroRow.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        heroRow.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetColumn(heroTexts, 1);
        heroRow.Children.Add(heroTexts);
        heroRow.SizeChanged += (_, e) =>
        {
            var width = e.NewSize.Width;
            var compact = width > 0 && width < 520;
            _heroArtBorder.Width = compact ? 120 : 168;
            _heroArtBorder.Height = compact ? 120 : 168;
            if (compact)
            {
                Grid.SetRow(heroTexts, 1);
                Grid.SetColumn(heroTexts, 0);
                Grid.SetColumnSpan(heroTexts, 2);
                heroTexts.Margin = new Thickness(0, 12, 0, 0);
            }
            else
            {
                Grid.SetRow(heroTexts, 0);
                Grid.SetColumn(heroTexts, 1);
                Grid.SetColumnSpan(heroTexts, 1);
                heroTexts.Margin = new Thickness(20, 0, 0, 0);
            }
        };
        _heroPanel.Children.Add(heroRow);
        // subtle divider
        _heroPanel.Children.Add(new Border { Height = 1, Background = Ui.Brush(0xFF, 0x2A, 0x2A, 0x2A), Margin = new Thickness(0, 8, 0, 0) });
        pageStack.Children.Add(_heroPanel);

        _emptyText = Ui.Secondary("No results.");
        _emptyText.IsVisible = false;
        pageStack.Children.Add(_emptyText);
        pageStack.Children.Add(_itemsHost);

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
    }

    private void BuildChips(WrapPanel panel)
    {
        foreach (var (label, kind) in Filters)
        {
            var chip = new Button
            {
                Content = new TextBlock { Text = label, FontSize = 13, FontWeight = FontWeight.SemiBold },
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(14, 6),
                Margin = new Thickness(0, 0, 8, 8),
                BorderThickness = new Thickness(1),
                Tag = kind,
                Cursor = new Cursor(StandardCursorType.Hand)
            };
            chip.Click += (_, _) =>
            {
                var k = (MediaKind?)chip.Tag;
                if (k is null) _filter.Clear();
                else if (!_filter.Add(k.Value)) _filter.Remove(k.Value);
                UpdateChips();
                ApplyFilter();
            };
            _chips.Add(chip);
            panel.Children.Add(chip);
        }
        UpdateChips();
    }

    private void UpdateChips()
    {
        foreach (var chip in _chips)
        {
            var kind = (MediaKind?)chip.Tag;
            var selected = kind is null ? _filter.Count == 0 : _filter.Contains(kind.Value);
            var color = kind is null ? Color.FromArgb(0xFF, 0xF2, 0xF2, 0xF2) : Kinds.ColorOf(kind.Value);
            var text = (TextBlock)chip.Content!;

            if (selected)
            {
                chip.Background = new SolidColorBrush(color);
                chip.BorderBrush = new SolidColorBrush(color);
                text.Foreground = new SolidColorBrush(kind is null ? Colors.Black : Colors.White);
            }
            else
            {
                chip.Background = Ui.Transparent;
                chip.BorderBrush = new SolidColorBrush(Color.FromArgb(0xAA, color.R, color.G, color.B));
                text.Foreground = Ui.Brush(0xFF, 0xDD, 0xDD, 0xDD);
            }
        }
    }

    public async Task LoadAsync(PageRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Query)) return;
        _pageTitle.Text = request.Title;
        _busy.IsVisible = true;
        try
        {
            _results = await AppServices.GetSearchAsync(request.Query);
            ApplyFilter();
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

    private void ApplyFilter()
    {
        var shown = _filter.Count == 0 ? _results : _results.Where(r => _filter.Contains(r.Kind)).ToList();

        _itemsHost.Children.Clear();
        _heroPanel.IsVisible = false;
        _emptyText.IsVisible = shown.Count == 0;
        if (shown.Count == 0) return;

        ShowHero(shown);
        foreach (var r in shown.Skip(1)) _itemsHost.Children.Add(Ui.ListRow(r));
    }

    private void ShowHero(IReadOnlyList<MediaItem> shown)
    {
        var hero = shown[0];
        _hero = hero;

        _heroTitle.Text = hero.Title;
        _heroSubtitle.Text = hero.Subtitle;
        _heroKind.Text = Kinds.Label(hero.Kind);
        _heroPill.Background = Kinds.Brush(hero.Kind);
        _heroPill.IsVisible = _heroKind.Text.Length > 0;
        _heroArtBorder.Child = new ArtImage(hero.ThumbnailUrl, 400);
        _heroArtBorder.CornerRadius = new CornerRadius(hero.Kind == MediaKind.Artist ? 84 : 12);
        if (_heroShuffleButton is not null) _heroShuffleButton.IsVisible = false;
        if (_heroOpenButton is not null) _heroOpenButton.IsVisible = false;
        Icons.Set(_heroPrimaryIcon, "play_arrow");
        _heroSongs = Array.Empty<Track>();

        switch (hero.Kind)
        {
            case MediaKind.Artist:
                _heroSongs = _results
                    .Where(i => i.Kind == MediaKind.Song && i.Track is not null
                                && i.Track.Artists.Any(a => string.Equals(a.Name, hero.Title, StringComparison.OrdinalIgnoreCase)))
                    .Select(i => i.Track!).Take(10).ToList();
                if (_heroSongs.Count == 0)
                    _heroSongs = _results.Where(i => i.Kind == MediaKind.Song && i.Track is not null)
                        .Select(i => i.Track!).Take(5).ToList();
                _heroPrimaryText.Text = "Play top songs";
                if (_heroShuffleButton is not null) _heroShuffleButton.IsVisible = _heroSongs.Count > 1;
                if (_heroOpenButton is not null) _heroOpenButton.IsVisible = hero.BrowseId is not null;
                AppServices.Prefetch(_heroSongs.FirstOrDefault());
                break;

            case MediaKind.Album or MediaKind.Playlist:
                _heroPrimaryText.Text = "Open";
                Icons.Set(_heroPrimaryIcon, "open_in_new");
                break;

            default:
                _heroPrimaryText.Text = "Play";
                AppServices.Prefetch(hero.Track);
                break;
        }

        _heroPanel.IsVisible = true;
    }

    private async Task HeroPrimaryAsync()
    {
        if (_hero is null) return;
        if (_hero.Kind == MediaKind.Artist)
            await AppServices.PlayCollectionAsync(_heroSongs, 0, shuffle: false);
        else
            await AppServices.ActivateAsync(_hero);
    }

    private async Task HeroOpenAsync()
    {
        if (_hero is not null) await AppServices.ActivateAsync(_hero);
    }

    private async Task HeroShuffleAsync() =>
        await AppServices.PlayCollectionAsync(_heroSongs, Random.Shared.Next(Math.Max(1, _heroSongs.Count)), shuffle: true);
}
