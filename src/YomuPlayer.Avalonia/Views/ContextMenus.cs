using Avalonia.Controls;
using Avalonia.Input.Platform;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

// Right-click menu, modelled on YouTube Music's. Items that need an account are shown disabled until login exists.
public static class ContextMenus
{
    public static MediaItem FromTrack(Track t, bool canEdit = false) =>
        new(MediaKind.Song, t.Title, t.ArtistLine, t.ThumbnailUrl, VideoId: t.VideoId, Track: t, CanEdit: canEdit);

    public static ContextMenu Build(MediaItem item, Action<ContextMenu>? customize = null)
    {
        var menu = new ContextMenu();
        var url = LinkOf(item);

        void Add(string text, Func<Task> run, bool enabled = true)
        {
            var mi = new MenuItem { Header = text, IsEnabled = enabled };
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
            });
            Add("Open in browser", () =>
            {
                SingleInstance.OpenExternal(url);
                return Task.CompletedTask;
            });
        }

        void NeedsSignIn(params string[] entries)
        {
            Sep();
            foreach (var text in entries)
                Add(text + " (sign in)", () => Task.CompletedTask, enabled: false);
        }

        if (item.IsTrack && item.Track is { } t)
        {
            Add("Start radio", () => AppServices.StartRadioExplicitAsync(t));
            Add("Play", () => AppServices.PlayExplicitAsync(t));
            Add("Play next", () => AppServices.Player.AddNextAsync(new[] { t }));
            Add("Add to queue", () => AppServices.Player.AddToQueueAsync(new[] { t }));
            Add("Not interested", () =>
            {
                AppServices.MarkNotInterested(t.VideoId);
                AppServices.ReportInfo("Not interested. This song will be hidden from Home recommendations for a week.");
                return Task.CompletedTask;
            });

            if (t.Artists.Count > 0 || t.AlbumId is not null) Sep();
            if (t.Artists.Count > 0)
            {
                var artist = t.Artists[0];
                Add("Go to artist", () =>
                {
                    AppServices.OpenArtist(artist);
                    return Task.CompletedTask;
                });
            }
            if (t.AlbumId is not null && !string.IsNullOrWhiteSpace(t.Album))
            {
                var album = new MediaItem(MediaKind.Album, t.Album!, t.ArtistLine, t.ThumbnailUrl, BrowseId: t.AlbumId);
                Add("Go to album", () =>
                {
                    AppServices.Navigate(new PageRequest(album.Title, PageKind.Collection, Item: album));
                    return Task.CompletedTask;
                });
            }

            Link();
            if (AppServices.Auth.IsSignedIn)
            {
                Sep();
                Add("Add to playlist", () => AddToPlaylistAsync(t));
                Add("Like", () => AppServices.LikeTrackAsync(t));

                if (item.CanEdit && t.PlaylistItemId is not null && t.PlaylistId is not null)
                {
                    var liked = t.PlaylistId is "LM" or "LL";
                    Add(liked ? "Remove from Liked Music" : "Remove from this playlist",
                        () => AppServices.RemoveFromPlaylistAsync(t));
                }
            }
            else
            {
                NeedsSignIn("Add to playlist", "Like");
            }
            customize?.Invoke(menu);
            return menu;
        }

        if (item.Kind is MediaKind.Album or MediaKind.Playlist)
        {
            Add("Play", async () =>
                await AppServices.PlayCollectionAsync(await LoadAsync(item), 0, shuffle: false,
                    sourceTitle: item.Title));
            Add("Shuffle", async () =>
            {
                var tracks = await LoadAsync(item);
                await AppServices.PlayCollectionAsync(tracks, Random.Shared.Next(Math.Max(1, tracks.Count)),
                    shuffle: true, sourceTitle: item.Title);
            });
            Add("Play next", async () => await AppServices.Player.AddNextAsync(await LoadAsync(item)));
            Add("Add to queue", async () => await AppServices.Player.AddToQueueAsync(await LoadAsync(item)));
            Sep();
            Add("Open", () =>
            {
                AppServices.Navigate(new PageRequest(item.Title, PageKind.Collection, Item: item));
                return Task.CompletedTask;
            });
            Link();
            if (item.CanEdit && item.PlaylistId is { } playlistId && playlistId is not "LM" and not "LL")
            {
                Sep();
                Add("Delete playlist", () => DeletePlaylistAsync(item));
            }
            customize?.Invoke(menu);
            return menu;
        }

        if (item.Kind == MediaKind.Artist)
        {
            Add("Open", () => AppServices.ActivateAsync(item));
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
