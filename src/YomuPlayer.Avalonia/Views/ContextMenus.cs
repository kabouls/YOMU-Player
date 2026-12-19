using Avalonia.Controls;
using Avalonia.Input.Platform;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

// Right-click menu, modelled on YouTube Music's. Items that need an account are shown disabled until login exists.
public static class ContextMenus
{
    // Material Symbols names (see Icons.cs), kept in one place so matching actions share an icon.
    private const string IconStartRadio = "explore";
    private const string IconPlay = "play_arrow";
    private const string IconPlayNext = "skip_next";
    private const string IconAddToQueue = "queue_music";
    private const string IconNotInterested = "close";
    private const string IconArtist = "music_note";
    private const string IconAlbum = "library_music";
    private const string IconCopyLink = "content_copy";
    private const string IconOpenInBrowser = "open_in_new";
    private const string IconOpen = "open_in_new";
    private const string IconAddToPlaylist = "playlist_add";
    private const string IconLike = "thumb_up";
    private const string IconDelete = "delete";
    private const string IconShuffle = "shuffle";

    public static MediaItem FromTrack(Track t, bool canEdit = false) =>
        new(MediaKind.Song, t.Title, t.ArtistLine, t.ThumbnailUrl, VideoId: t.VideoId, Track: t, CanEdit: canEdit);

    public static ContextMenu Build(MediaItem item, Action<ContextMenu>? customize = null)
    {
        var menu = new ContextMenu();
        var url = LinkOf(item);

        void Add(string text, Func<Task> run, bool enabled = true, string? icon = null)
        {
            var mi = new MenuItem { Header = text, IsEnabled = enabled };
            if (icon is not null) mi.Icon = Icons.Create(icon, 16);
            mi.Click += (_, _) => Ui.Fire(run);
            menu.Items.Add(mi);
        }

        void Sep() => menu.Items.Add(new Separator());

        void Link()
        {
            if (url is null) return;
            Sep();
            Add("Copy link", async () =>
            {
                var top = TopLevel.GetTopLevel(menu);
                if (top?.Clipboard is { } clipboard)
                    await clipboard.SetTextAsync(url);
            }, icon: IconCopyLink);
            Add("Open in browser", () =>
            {
                SingleInstance.OpenExternal(url);
                return Task.CompletedTask;
            }, icon: IconOpenInBrowser);
        }

        void NeedsSignIn(params (string Text, string Icon)[] entries)
        {
            Sep();
            foreach (var (text, icon) in entries)
                Add(text + " (sign in)", () => Task.CompletedTask, enabled: false, icon: icon);
        }

        if (item.IsTrack && item.Track is { } t)
        {
            Add("Start radio", () => AppServices.StartRadioExplicitAsync(t), icon: IconStartRadio);
            Add("Play", () => AppServices.PlayExplicitAsync(t), icon: IconPlay);
            Add("Play next", () => AppServices.Player.AddNextAsync(new[] { t }), icon: IconPlayNext);
            Add("Add to queue", () => AppServices.Player.AddToQueueAsync(new[] { t }), icon: IconAddToQueue);
            Add("Not interested", () =>
            {
                AppServices.MarkNotInterested(t.VideoId);
                AppServices.ReportInfo("Not interested. This song will be hidden from Home recommendations for a week.");
                return Task.CompletedTask;
            }, icon: IconNotInterested);

            if (t.Artists.Count > 0 || t.AlbumId is not null) Sep();
            if (t.Artists.Count > 0)
            {
                var artist = t.Artists[0];
                Add("Go to artist", () =>
                {
                    AppServices.OpenArtist(artist);
                    return Task.CompletedTask;
                }, icon: IconArtist);
            }
            if (t.AlbumId is not null && !string.IsNullOrWhiteSpace(t.Album))
            {
                var album = new MediaItem(MediaKind.Album, t.Album!, t.ArtistLine, t.ThumbnailUrl, BrowseId: t.AlbumId);
                Add("Go to album", () =>
                {
                    AppServices.Navigate(new PageRequest(album.Title, PageKind.Collection, Item: album));
                    return Task.CompletedTask;
                }, icon: IconAlbum);
            }

            Link();
            if (AppServices.Auth.IsSignedIn)
            {
                Sep();
                Add("Add to playlist", () => AddToPlaylistAsync(t), icon: IconAddToPlaylist);
                Add("Like", () => AppServices.LikeTrackAsync(t), icon: IconLike);

                if (item.CanEdit && t.PlaylistItemId is not null && t.PlaylistId is not null)
                {
                    var liked = t.PlaylistId is "LM" or "LL";
                    Add(liked ? "Remove from Liked Music" : "Remove from this playlist",
                        () => AppServices.RemoveFromPlaylistAsync(t), icon: IconDelete);
                }
            }
            else
            {
                NeedsSignIn(("Add to playlist", IconAddToPlaylist), ("Like", IconLike));
            }
            customize?.Invoke(menu);
            return menu;
        }

        if (item.Kind is MediaKind.Album or MediaKind.Playlist)
        {
            Add("Play", async () =>
                await AppServices.PlayCollectionAsync(await LoadAsync(item), 0, shuffle: false,
                    sourceTitle: item.Title), icon: IconPlay);
            Add("Shuffle", async () =>
            {
                var tracks = await LoadAsync(item);
                await AppServices.PlayCollectionAsync(tracks, Random.Shared.Next(Math.Max(1, tracks.Count)),
                    shuffle: true, sourceTitle: item.Title);
            }, icon: IconShuffle);
            Add("Play next", async () => await AppServices.Player.AddNextAsync(await LoadAsync(item)),
                icon: IconPlayNext);
            Add("Add to queue", async () => await AppServices.Player.AddToQueueAsync(await LoadAsync(item)),
                icon: IconAddToQueue);
            Sep();
            Add("Open", () =>
            {
                AppServices.Navigate(new PageRequest(item.Title, PageKind.Collection, Item: item));
                return Task.CompletedTask;
            }, icon: IconOpen);
            Link();
            if (item.CanEdit && item.PlaylistId is { } playlistId && playlistId is not "LM" and not "LL")
            {
                Sep();
                Add("Delete playlist", () => DeletePlaylistAsync(item), icon: IconDelete);
            }
            customize?.Invoke(menu);
            return menu;
        }

        if (item.Kind == MediaKind.Artist)
        {
            Add("Open", () => AppServices.ActivateAsync(item), icon: IconOpen);
            Link();
        }
        customize?.Invoke(menu);
        return menu;
    }

    private static async Task DeletePlaylistAsync(MediaItem playlist)
    {
        if (!await Dialogs.ConfirmDeletePlaylistAsync(playlist.Title)) return;

        await AppServices.DeletePlaylistAsync(playlist);
        AppServices.Navigate(new PageRequest("Home", PageKind.Home, "FEmusic_home"));
    }

    private static async Task AddToPlaylistAsync(Track track)
    {
        if (!AppServices.Auth.IsSignedIn)
        {
            AppServices.ReportError("Sign in with Google to add to a playlist.");
            return;
        }

        var saved = await Dialogs.SaveToPlaylistAsync(new[] { track }, "Add to playlist");
        if (!string.IsNullOrWhiteSpace(saved)) AppServices.ReportInfo(saved);
    }

    private static async Task<IReadOnlyList<Track>> LoadAsync(MediaItem item)
    {
        var tracks = await AppServices.LoadCollectionTracksAsync(item);
        if (tracks.Count == 0) AppServices.ReportError("Couldn't load the tracks of \u201C" + item.Title + "\u201D.");
        return tracks;
    }

    private static string? LinkOf(MediaItem item) => item.Kind switch
    {
        MediaKind.Song or MediaKind.Video when item.VideoId is not null => "https://music.youtube.com/watch?v=" + item.VideoId,
        MediaKind.Album when item.BrowseId is not null => "https://music.youtube.com/browse/" + item.BrowseId,
        MediaKind.Playlist when item.PlaylistId is not null => "https://music.youtube.com/playlist?list=" + item.PlaylistId,
        MediaKind.Artist when item.BrowseId is not null => "https://music.youtube.com/channel/" + item.BrowseId,
        _ => null
    };
}
