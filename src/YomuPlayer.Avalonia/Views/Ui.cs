using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

// Small control factories shared by every page. Building controls in code (instead of a second
// XAML dialect) keeps the port light: no template machinery beyond Fluent's own, and the exact
// same layout recipes as the WinUI templates (cards, list rows, chips, track rows).
public static class Ui
{
    public static readonly IBrush White = Brushes.White;
    public static readonly IBrush SecondaryTextBrush = Brush(0xFF, 0xA3, 0xA3, 0xA3);
    public static readonly IBrush AccentBrush = Brush(0xFF, 0xE0, 0x00, 0x2D);
    public static readonly IBrush Transparent = Brushes.Transparent;
    public static readonly IBrush SurfaceBrush = Brush(0xFF, 0x12, 0x12, 0x12);
    public static readonly IBrush CardBrush = Brush(0xFF, 0x18, 0x18, 0x18);

    public static IBrush Brush(byte a, byte r, byte g, byte b) => new SolidColorBrush(Color.FromArgb(a, r, g, b));

    // Fluent's default slider paints its filled track with the system blue accent. Align every
    // slider with the app instead: crimson progress (like the accent buttons), a faint neutral
    // track, and a white thumb. Local resources win over the theme's DynamicResource bindings.
    public static void StyleSlider(Slider slider)
    {
        var track = Brush(0x33, 0xFF, 0xFF, 0xFF);
        var trackOver = Brush(0x4D, 0xFF, 0xFF, 0xFF);
        slider.Resources["SliderTrackFill"] = track;
        slider.Resources["SliderTrackFillPointerOver"] = trackOver;
        slider.Resources["SliderTrackFillPressed"] = trackOver;
        slider.Resources["SliderTrackValueFill"] = AccentBrush;
        slider.Resources["SliderTrackValueFillPointerOver"] = AccentBrush;
        slider.Resources["SliderTrackValueFillPressed"] = AccentBrush;
        slider.Resources["SliderThumbBackground"] = White;
        slider.Resources["SliderThumbBackgroundPointerOver"] = White;
        slider.Resources["SliderThumbBackgroundPressed"] = White;

        // Fluent's horizontal Slider template reserves 15 px above and 15 px below the 20 px
        // thumb (50 px total). Our compact bars are 32 px tall, so that template either clipped
        // the thumb or pushed the track below the row centre. Use 6 px margins: 6 + 20 + 6 = 32,
        // which keeps the 20 px circular thumb fully visible and vertically centred.
        slider.Resources["SliderPreContentMargin"] = new GridLength(6);
        slider.Resources["SliderPostContentMargin"] = new GridLength(6);
        slider.Resources["SliderHorizontalHeight"] = 32.0;
        slider.Resources["SliderHorizontalThumbWidth"] = 20.0;
        slider.Resources["SliderHorizontalThumbHeight"] = 20.0;
        slider.Resources["SliderThumbCornerRadius"] = new CornerRadius(10);
    }

    public static TextBlock Text(string text, double size = 14, FontWeight weight = FontWeight.Normal,
        IBrush? color = null, bool trim = true, bool wrap = true)
    {
        return new TextBlock
        {
            Text = text,
            FontSize = size,
            FontWeight = weight,
            Foreground = color ?? White,
            TextTrimming = trim ? TextTrimming.CharacterEllipsis : TextTrimming.None,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MaxLines = wrap ? 0 : 1
        };
    }

    public static TextBlock Secondary(string text, double size = 12) =>
        Text(text, size: size, color: SecondaryTextBrush);

    public static TextBlock Heading(string text, double size = 20) =>
        Text(text, size: size, weight: FontWeight.SemiBold);

    public static Button Button(string content, Action onClick, bool accent = false, string? tooltip = null)
    {
        var button = new Button
        {
            Content = content,
            Padding = new Thickness(14, 7),
            CornerRadius = new CornerRadius(8),
            Background = accent ? AccentBrush : Brush(0xFF, 0x2A, 0x2A, 0x2A),
            Foreground = White,
            BorderThickness = new Thickness(0),
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        if (tooltip is not null) ToolTip.SetTip(button, tooltip);
        button.Click += (_, _) => onClick();
        return button;
    }

    public static Button AccentButton(string content, Action onClick, string? tooltip = null) =>
        Button(content, onClick, accent: true, tooltip);

    // Button with a leading Material icon and a label (Play / Shuffle / Delete style actions).
    public static Button IconTextButton(string icon, string text, Action onClick, bool accent = false, string? tooltip = null)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        content.Children.Add(Icons.Create(icon, 18));
        content.Children.Add(Text(text, size: 14, weight: FontWeight.SemiBold));
        var button = new Button
        {
            Content = content,
            Padding = new Thickness(20, 10),
            CornerRadius = new CornerRadius(8),
            Background = accent ? AccentBrush : Brush(0xFF, 0x2A, 0x2A, 0x2A),
            Foreground = White,
            BorderThickness = new Thickness(0),
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        if (tooltip is not null) ToolTip.SetTip(button, tooltip);
        button.Click += (_, _) => onClick();
        return button;
    }

    // Icon buttons render Material Symbols paths (see Icons.cs): the same icon family YouTube
    // Music uses, parsed once and tinted per state - no icon font, no emoji rendering surprises.
    public static Button IconButton(string icon, Action onClick, string? tooltip = null,
        double size = 44, double iconSize = 24, bool accent = false)
    {
        var button = new Button
        {
            Content = Icons.Create(icon, iconSize),
            Width = size,
            Height = size,
            MinWidth = 0,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(size / 2),
            Background = accent ? AccentBrush : Transparent,
            BorderThickness = new Thickness(0),
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        if (tooltip is not null) ToolTip.SetTip(button, tooltip);
        button.Click += (_, _) => onClick();
        return button;
    }

    public static global::Avalonia.Controls.Primitives.ToggleButton IconToggle(string icon, Action onClick, string? tooltip = null, double size = 44)
    {
        var button = new global::Avalonia.Controls.Primitives.ToggleButton
        {
            Content = Icons.Create(icon, 22),
            Width = size,
            Height = size,
            MinWidth = 0,
            Padding = new Thickness(0),
            Background = Transparent,
            BorderThickness = new Thickness(0),
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        if (tooltip is not null) ToolTip.SetTip(button, tooltip);
        button.Click += (_, _) => onClick();
        return button;
    }

    public static Border Pill(string label, IBrush brush)
    {
        return new Border
        {
            Background = brush,
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = label,
                FontSize = 10,
                FontWeight = FontWeight.SemiBold,
                Foreground = White
            }
        };
    }

    public static Border ExplicitBadge()
    {
        return new Border
        {
            BorderThickness = new Thickness(1),
            BorderBrush = Brush(0xFF, 0x8A, 0x8A, 0x8A),
            CornerRadius = new CornerRadius(2),
            Padding = new Thickness(3, 0),
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Background = Brush(0x99, 0x00, 0x00, 0x00),
            Child = new TextBlock { Text = "E", FontSize = 9, Foreground = Brush(0xFF, 0xB8, 0xB8, 0xB8) }
        };
    }

    public static Border ArtBox(string? url, double size, double radius, int px = 256)
    {
        return new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(radius),
            ClipToBounds = true,
            Background = CardBrush,
            Child = new ArtImage(url, px)
        };
    }

    public static Control Avatar(string name, string? photoUrl, double size)
    {
        var initials = Initials(name);
        var grid = new Grid { Width = size, Height = size };
        grid.Children.Add(new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size / 2),
            Background = Brush(0xFF, 0x33, 0x33, 0x33),
            ClipToBounds = true,
            Child = new TextBlock
            {
                Text = initials,
                FontSize = size * 0.38,
                FontWeight = FontWeight.SemiBold,
                Foreground = White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        });
        if (!string.IsNullOrWhiteSpace(photoUrl))
        {
            grid.Children.Add(new Border
            {
                Width = size,
                Height = size,
                CornerRadius = new CornerRadius(size / 2),
                ClipToBounds = true,
                Child = new ArtImage(photoUrl, 128)
            });
        }
        return grid;
    }

    public static string Initials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "?";
        return parts.Length == 1
            ? parts[0][..1].ToUpperInvariant()
            : (parts[0][..1] + parts[^1][..1]).ToUpperInvariant();
    }

    // Fire-and-forget async actions report failures the same way the WinUI RelayCommand did.
    public static void Fire(Func<Task> run)
    {
        _ = RunAsync();
        async Task RunAsync()
        {
            try { await run(); }
            catch (Exception e) { AppServices.ReportError(e.Message); }
        }
    }

    public static void Fire(Action run)
    {
        try { run(); }
        catch (Exception e) { AppServices.ReportError(e.Message); }
    }

    // ---- media cards / rows (mirror Templates.xaml) ----

    public static Control Card(MediaItem item)
    {
        // Virtualizing panels re-invoke data templates with null data while clearing containers.
        if (item is null) return new Border();
        var radius = item.Kind == MediaKind.Artist ? 80 : 8;
        var playOverlay = new Grid { IsVisible = item.IsTrack, Opacity = 0 };
        playOverlay.Children.Add(new Border
        {
            Background = Brush(0x66, 0x00, 0x00, 0x00),
            CornerRadius = new CornerRadius(radius)
        });
        playOverlay.Children.Add(new Border
        {
            Width = 44,
            Height = 44,
            CornerRadius = new CornerRadius(22),
            Background = Brush(0xCC, 0x00, 0x00, 0x00),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = Icons.Create("play_arrow", 20)
        });

        var artGrid = new Grid { Width = 160, Height = 170 };
        if (item.Kind == MediaKind.Playlist)
        {
            artGrid.Children.Add(new Border
            {
                Height = 4, Margin = new Thickness(24, 0, 24, 0), VerticalAlignment = VerticalAlignment.Top,
                CornerRadius = new CornerRadius(3), Background = Brush(0xFF, 0x2B, 0x2B, 0x2B)
            });
            artGrid.Children.Add(new Border
            {
                Height = 4, Margin = new Thickness(12, 6, 12, 0), VerticalAlignment = VerticalAlignment.Top,
                CornerRadius = new CornerRadius(3), Background = Brush(0xFF, 0x45, 0x45, 0x45)
            });
        }
        var art = ArtBox(item.ThumbnailUrl, 160, radius, 256);
        art.VerticalAlignment = VerticalAlignment.Bottom;
        artGrid.Children.Add(art);
        playOverlay.Width = 160;
        playOverlay.Height = 160;
        playOverlay.VerticalAlignment = VerticalAlignment.Bottom;
        artGrid.Children.Add(playOverlay);

        var label = Kinds.Label(item.Kind);
        if (label.Length > 0)
        {
            var pill = Pill(label, Kinds.Brush(item.Kind));
            pill.Margin = new Thickness(8);
            pill.VerticalAlignment = VerticalAlignment.Bottom;
            artGrid.Children.Add(pill);
        }
        if (item.Track?.Explicit == true)
        {
            var badge = ExplicitBadge();
            badge.Margin = new Thickness(8);
            badge.HorizontalAlignment = HorizontalAlignment.Right;
            badge.VerticalAlignment = VerticalAlignment.Top;
            artGrid.Children.Add(badge);
        }

        var stack = new StackPanel { Width = 160, Spacing = 6 };
        stack.Children.Add(artGrid);
        var title = Text(item.Title, weight: FontWeight.SemiBold);
        title.MaxLines = 2;
        stack.Children.Add(title);
        var subtitle = Secondary(item.Subtitle);
        subtitle.MaxLines = 3;
        stack.Children.Add(subtitle);

        var button = new Button
        {
            Content = stack,
            Padding = new Thickness(8),
            Background = Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(10),
            HorizontalContentAlignment = HorizontalAlignment.Left,
            VerticalContentAlignment = VerticalAlignment.Top,
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        button.ContextMenu = ContextMenus.Build(item);
        button.Click += (_, _) => Fire(() => AppServices.ActivateAsync(item));
        var pointerOver = false;
        var keyboardFocused = false;
        void SyncOverlay() => playOverlay.Opacity = pointerOver || keyboardFocused ? 1 : 0;
        button.PointerEntered += (_, _) =>
        {
            pointerOver = true;
            SyncOverlay();
            AppServices.Prefetch(item.Track);
        };
        button.PointerExited += (_, _) =>
        {
            pointerOver = false;
            SyncOverlay();
        };
        button.GotFocus += (_, _) =>
        {
            keyboardFocused = true;
            SyncOverlay();
        };
        button.LostFocus += (_, _) =>
        {
            keyboardFocused = false;
            SyncOverlay();
        };
        return button;
    }

    public static Control ListRow(MediaItem item, bool showPill = true)
    {
        var radius = item.Kind == MediaKind.Artist ? 24 : 6;
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        if (showPill)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        }
        else
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        }

        var artHost = new Grid { Width = 48, Height = 48 };
        artHost.Children.Add(ArtBox(item.ThumbnailUrl, 48, radius, 96));
        grid.Children.Add(artHost);

        var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1, Margin = new Thickness(12, 0, 0, 0) };
        var titleRow = new Grid();
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = Text(item.Title);
        title.MaxLines = 2;
        title.VerticalAlignment = VerticalAlignment.Center;
        titleRow.Children.Add(title);
        if (item.Track?.Explicit == true)
        {
            var badge = ExplicitBadge();
            badge.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(badge, 1);
            titleRow.Children.Add(badge);
        }
        titles.Children.Add(titleRow);
        var subtitle = Secondary(item.Subtitle);
        subtitle.MaxLines = showPill ? 2 : 1;
        titles.Children.Add(subtitle);
        Grid.SetColumn(titles, 1);
        grid.Children.Add(titles);

        var col = 2;
        if (showPill)
        {
            var label = Kinds.Label(item.Kind);
            if (label.Length > 0)
            {
                var pill = Pill(label, Kinds.Brush(item.Kind));
                Grid.SetColumn(pill, col);
                grid.Children.Add(pill);
            }
            col++;
        }
        var trailing = Secondary(Fmt.Time(item.Track?.Duration));
        trailing.MinWidth = 40;
        trailing.TextAlignment = TextAlignment.Right;
        trailing.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(trailing, col);
        grid.Children.Add(trailing);

        var button = new Button
        {
            Content = grid,
            Padding = new Thickness(8, 6),
            Background = Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(8),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        button.ContextMenu = ContextMenus.Build(item);
        button.Click += (_, _) => Fire(() => AppServices.ActivateAsync(item));
        button.PointerEntered += (_, _) => AppServices.Prefetch(item.Track);
        return button;
    }

    public static Control ChipRow(MediaItem item)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(new Border
        {
            Background = Kinds.StripeBrush(item.Color),
            CornerRadius = new CornerRadius(8, 0, 0, 8)
        });
        var title = Text(item.Title);
        title.Margin = new Thickness(0, 0, 12, 0);
        title.VerticalAlignment = VerticalAlignment.Center;
        title.MaxLines = 2;
        Grid.SetColumn(title, 1);
        grid.Children.Add(title);

        var button = new Button
        {
            Content = grid,
            Padding = new Thickness(0),
            MinHeight = 48,
            CornerRadius = new CornerRadius(8),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Brush(0xFF, 0x1A, 0x1A, 0x1A),
            BorderThickness = new Thickness(0),
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        button.ContextMenu = ContextMenus.Build(item);
        button.Click += (_, _) => Fire(() => AppServices.ActivateAsync(item));
        return button;
    }

    public static Control TrackRow(Track track, int index, Func<int, Task> play, bool canEditPlaylist = false)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
        var albumColumn = new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) };
        grid.ColumnDefinitions.Add(albumColumn);
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var number = Secondary((index + 1).ToString());
        number.TextAlignment = TextAlignment.Right;
        number.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(number);

        var art = ArtBox(track.ThumbnailUrl, 48, 6, 96);
        Grid.SetColumn(art, 1);
        grid.Children.Add(art);

        var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        var titleRow = new Grid();
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = Text(track.Title);
        title.MaxLines = 2;
        title.VerticalAlignment = VerticalAlignment.Center;
        titleRow.Children.Add(title);
        if (track.Explicit)
        {
            var badge = ExplicitBadge();
            badge.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(badge, 1);
            titleRow.Children.Add(badge);
        }
        titles.Children.Add(titleRow);

        if (track.Artists.Count > 0)
        {
            var links = new WrapPanel { Orientation = Orientation.Horizontal };
            for (var i = 0; i < track.Artists.Count; i++)
            {
                var artist = track.Artists[i];
                var label = i == track.Artists.Count - 1 ? artist.Name : artist.Name + ",";
                var link = new Button
                {
                    Content = new TextBlock
                    {
                        Text = label,
                        FontSize = 12,
                        Foreground = SecondaryTextBrush,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    },
                    Padding = new Thickness(0, 0, 4, 0),
                    MinHeight = 0,
                    Background = Transparent,
                    BorderThickness = new Thickness(0),
                    Cursor = new Cursor(StandardCursorType.Hand)
                };
                link.Click += (_, e) =>
                {
                    e.Handled = true;
                    AppServices.OpenArtist(artist);
                };
                links.Children.Add(link);
            }
            titles.Children.Add(links);
        }
        else
        {
            var sub = Secondary(track.ArtistLine);
            sub.MaxLines = 2;
            titles.Children.Add(sub);
        }
        Grid.SetColumn(titles, 2);
        grid.Children.Add(titles);

        var album = Secondary(track.Album ?? "");
        album.VerticalAlignment = VerticalAlignment.Center;
        album.MaxLines = 2;
        Grid.SetColumn(album, 3);
        grid.Children.Add(album);
        var defaultAlbumWidth = new GridLength(2, GridUnitType.Star);
        void ApplyTrackColumns(double width)
        {
            var compact = width > 0 && width < 520;
            album.IsVisible = !compact;
            albumColumn.Width = compact ? new GridLength(0) : defaultAlbumWidth;
        }
        grid.SizeChanged += (_, e) => ApplyTrackColumns(e.NewSize.Width);

        var duration = Secondary(Fmt.Time(track.Duration));
        duration.VerticalAlignment = VerticalAlignment.Center;
        duration.MinWidth = 44;
        duration.TextAlignment = TextAlignment.Right;
        Grid.SetColumn(duration, 4);
        grid.Children.Add(duration);

        var row = new Border
        {
            Child = grid,
            Padding = new Thickness(8, 6),
            CornerRadius = new CornerRadius(8),
            Background = Transparent,
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        row.ContextMenu = ContextMenus.Build(ContextMenus.FromTrack(track, canEditPlaylist));
        row.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(row).Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonReleased
                || e.GetCurrentPoint(row).Properties.IsLeftButtonPressed)
            {
                // Artist links handle their own clicks; a press anywhere else starts playback.
                if (e.Source is Button) return;
                Fire(() => play(index));
            }
        };
        row.PointerEntered += (_, _) =>
        {
            row.Background = Brush(0xFF, 0x1F, 0x1F, 0x1F);
            AppServices.Prefetch(track);
        };
        row.PointerExited += (_, _) => row.Background = Transparent;
        return row;
    }

    public static Control QueueRow(Track track, int orderIndex, bool isCurrent, Func<int, Task> play,
        bool isPlayed = false, Action<ContextMenu>? customizeMenu = null, Action<int, int>? onReorder = null)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var status = Icons.Create(isPlayed && !isCurrent ? "check" : "play_arrow", 14);
        status.Opacity = isCurrent ? 1.0 : isPlayed ? 0.55 : 0.85;
        grid.Children.Add(status);

        var art = ArtBox(track.ThumbnailUrl, 40, 5, 96);
        Grid.SetColumn(art, 1);
        grid.Children.Add(art);

        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1, Margin = new Thickness(10, 0, 0, 0) };
        var titleRow = new Grid();
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = Text(track.Title, size: 13, weight: isCurrent ? FontWeight.SemiBold : FontWeight.Normal);
        title.MaxLines = 1;
        title.VerticalAlignment = VerticalAlignment.Center;
        titleRow.Children.Add(title);
        if (track.Explicit)
        {
            var badge = ExplicitBadge();
            badge.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(badge, 1);
            titleRow.Children.Add(badge);
        }
        texts.Children.Add(titleRow);
        var sub = Secondary(track.ArtistLine, size: 11);
        sub.MaxLines = 1;
        texts.Children.Add(sub);
        Grid.SetColumn(texts, 2);
        grid.Children.Add(texts);

        var row = new Border
        {
            Child = grid,
            Padding = new Thickness(6, 4),
            CornerRadius = new CornerRadius(6),
            Background = isCurrent ? Brush(0xFF, 0x2A, 0x2A, 0x2A) : Transparent,
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        var menu = ContextMenus.Build(ContextMenus.FromTrack(track));
        if (customizeMenu is not null) customizeMenu(menu);
        row.ContextMenu = menu;
        // The order index rides along for drag-reorder target computation (see PlayerPage).
        row.Tag = orderIndex;

        // A plain click plays on release; dragging the row vertically past a small threshold
        // turns into a reorder drag instead (the playing row cannot be dragged).
        var canDrag = onReorder is not null && !isCurrent;
        var pressed = false;
        var dragging = false;
        var startY = 0.0;
        Control? highlighted = null;

        void ClearDragVisuals()
        {
            row.RenderTransform = null;
            row.Opacity = 1.0;
            row.ZIndex = 0;
            if (highlighted is not null)
            {
                highlighted.Opacity = 1.0;
                highlighted = null;
            }
        }

        int OrderIndexOf(Control control) => control.Tag is int i ? i : orderIndex;

        // Visible insertion index (among siblings, dragged row excluded) for a pointer Y in
        // parent coordinates, or -1 when the parent/layout is unavailable.
        bool TryInsertionIndex(double parentY, out int visibleIndex, out int toOrderIndex)
        {
            visibleIndex = -1;
            toOrderIndex = -1;
            if (row.Parent is not Panel panel) return false;
            var siblings = panel.Children.Where(c => c != row).ToList();
            if (siblings.Count == 0) return false;
            visibleIndex = 0;
            foreach (var sib in siblings)
            {
                if (sib.Bounds.Y + sib.Bounds.Height / 2 < parentY) visibleIndex++;
                else break;
            }
            toOrderIndex = visibleIndex < siblings.Count
                ? OrderIndexOf(siblings[visibleIndex])
                : OrderIndexOf(siblings[^1]);
            return true;
        }

        // Positions are tracked in parent coordinates: measuring inside the row itself would
        // be corrupted by the row's own drag transform.
        double ParentY(PointerEventArgs e) =>
            row.Parent is Visual parent ? e.GetPosition(parent).Y : e.GetPosition(row).Y;

        row.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(row).Properties.IsLeftButtonPressed) return;
            pressed = true;
            dragging = false;
            startY = ParentY(e);
            e.Pointer.Capture(row);
        };
        row.PointerMoved += (_, e) =>
        {
            if (!pressed || !canDrag) return;
            var dy = ParentY(e) - startY;
            if (!dragging && Math.Abs(dy) < 6) return;
            dragging = true;
            row.RenderTransform = new TranslateTransform(0, dy);
            row.Opacity = 0.85;
            row.ZIndex = 1;

            var centerY = row.Bounds.Y + dy + row.Bounds.Height / 2;
            if (TryInsertionIndex(centerY, out var visibleIndex, out int _ignoredOrder))
            {
                Control? target = null;
                if (row.Parent is Panel panel)
                {
                    var siblings = panel.Children.Where(c => c != row).ToList();
                    if (visibleIndex < siblings.Count) target = siblings[visibleIndex];
                }
                if (highlighted is not null && highlighted != target) highlighted.Opacity = 1.0;
                highlighted = target;
                if (highlighted is not null) highlighted.Opacity = 0.45;
            }
        };
        row.PointerReleased += (_, e) =>
        {
            if (!pressed) return;
            pressed = false;
            if (dragging)
            {
                dragging = false;
                var dy = ParentY(e) - startY;
                var centerY = row.Bounds.Y + dy + row.Bounds.Height / 2;
                var hasTarget = TryInsertionIndex(centerY, out int _ignoredIndex, out var toOrderIndex);
                ClearDragVisuals();
                if (hasTarget) onReorder!(orderIndex, toOrderIndex);
            }
            else
            {
                Fire(() => play(orderIndex));
            }
            e.Pointer.Capture(null);
        };
        row.PointerCaptureLost += (_, _) =>
        {
            pressed = false;
            dragging = false;
            ClearDragVisuals();
        };
        return row;
    }

    private static Button ShelfArrow(string icon, Action onClick)
    {
        var button = new Button
        {
            Content = Icons.Create(icon, 22),
            Width = 40,
            Height = 40,
            MinWidth = 0,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(20),
            Background = Brush(0xB3, 0x00, 0x00, 0x00),
            BorderBrush = Brush(0x33, 0xFF, 0xFF, 0xFF),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Cursor = new Cursor(StandardCursorType.Hand),
            Transitions = new global::Avalonia.Animation.Transitions
            {
                new global::Avalonia.Animation.DoubleTransition
                {
                    Property = global::Avalonia.Visual.OpacityProperty,
                    Duration = TimeSpan.FromMilliseconds(150)
                }
            }
        };
        button.Click += (_, _) => onClick();
        return button;
    }

    private static void ScrollShelfBy(ScrollViewer scroller, int direction)
    {
        var page = scroller.Viewport.Width > 0 ? scroller.Viewport.Width * 0.85 : 600;
        var targetX = Math.Clamp(scroller.Offset.X + direction * page, 0, Math.Max(0, scroller.ScrollBarMaximum.X));
        SmoothScroll.AnimateTo(scroller, new Vector(targetX, scroller.Offset.Y));
    }

    public static Control ShelfView(Shelf shelf)
    {
        var panel = new StackPanel { Spacing = 6, Margin = new Thickness(0, 12, 0, 8) };
        if (!string.IsNullOrWhiteSpace(shelf.Title))
            panel.Children.Add(Heading(shelf.Title));

        switch (shelf.Style)
        {
            case ShelfStyle.Chips:
            {
                var wrap = new WrapPanel();
                var hosts = new List<Border>();
                foreach (var item in shelf.Items)
                {
                    var host = new Border
                    {
                        Width = 240,
                        Margin = new Thickness(0, 0, 8, 8),
                        Child = ChipRow(item)
                    };
                    hosts.Add(host);
                    wrap.Children.Add(host);
                }
                wrap.SizeChanged += (_, e) =>
                {
                    if (e.NewSize.Width <= 0) return;
                    var width = Math.Min(240, Math.Max(160, e.NewSize.Width - 8));
                    foreach (var host in hosts) host.Width = width;
                };
                panel.Children.Add(wrap);
                break;
            }
            case ShelfStyle.List:
            {
                var wrap = new WrapPanel();
                var hosts = new List<Border>();
                foreach (var item in shelf.Items)
                {
                    var host = new Border
                    {
                        Width = 360,
                        Margin = new Thickness(0, 0, 12, 4),
                        Child = ListRow(item, showPill: false)
                    };
                    hosts.Add(host);
                    wrap.Children.Add(host);
                }
                wrap.SizeChanged += (_, e) =>
                {
                    if (e.NewSize.Width <= 0) return;
                    var width = Math.Min(360, Math.Max(180, e.NewSize.Width - 12));
                    foreach (var host in hosts) host.Width = width;
                };
                panel.Children.Add(wrap);
                break;
            }
            default: // Cards
            {
                // Virtualized: only the cards near the viewport are realized (and only their artwork
                // requested), instead of building every card in the shelf up front.
                var inner = new ItemsControl
                {
                    ItemsSource = shelf.Items,
                    ItemsPanel = new global::Avalonia.Controls.Templates.FuncTemplate<Panel>(() => new VirtualizingStackPanel { Orientation = Orientation.Horizontal }),
                    // Null data arrives while containers are being recycled after a scroll.
                    ItemTemplate = new global::Avalonia.Controls.Templates.FuncDataTemplate<MediaItem>(
                        (item, _) => item is null
                            ? new Border()
                            : new Border { Margin = new Thickness(0, 0, 4, 0), Child = Card(item) })
                };
                var scroller = new ScrollViewer
                {
                    Content = inner,
                    HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                    VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
                };
                // The wheel over a shelf scrolls the page (this scroller is horizontal-only and
                // does not consume it); sideways movement is via the edge arrows, like YTM:
                // each arrow sits permanently at its edge while scrolling that way is possible.
                var shelfGrid = new Grid();
                shelfGrid.Children.Add(scroller);

                var leftArrow = ShelfArrow("chevron_left", () => ScrollShelfBy(scroller, -1));
                leftArrow.HorizontalAlignment = HorizontalAlignment.Left;
                leftArrow.Margin = new Thickness(8, 0, 0, 0);
                var rightArrow = ShelfArrow("chevron_right", () => ScrollShelfBy(scroller, 1));
                rightArrow.HorizontalAlignment = HorizontalAlignment.Right;
                rightArrow.Margin = new Thickness(0, 0, 8, 0);
                shelfGrid.Children.Add(leftArrow);
                shelfGrid.Children.Add(rightArrow);

                void UpdateArrows()
                {
                    var max = scroller.ScrollBarMaximum.X;
                    leftArrow.IsVisible = max > 1 && scroller.Offset.X > 1;
                    rightArrow.IsVisible = max > 1 && scroller.Offset.X < max - 1;
                }

                scroller.PropertyChanged += (_, e) =>
                {
                    if (e.Property == ScrollViewer.OffsetProperty) UpdateArrows();
                };
                scroller.SizeChanged += (_, _) => UpdateArrows();
                UpdateArrows();
                panel.Children.Add(shelfGrid);
                break;
            }
        }
        return panel;
    }
}
