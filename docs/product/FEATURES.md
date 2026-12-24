# Features — verified inventory (single source of truth)

*Owner: Technical Product Owner (Ember). Audited against the local tree 2026-12-16.
Status taxonomy: **Implemented & verified** (built + exercised) · **Implemented, not fully
verified** · **Experimental** · **Planned** · **Removed**. Platform: W = Windows, L = Linux,
B = both. Marketing claims may only use "Implemented & verified" rows.*

## Playback & queue (Core: PlayerService.cs, PlaybackQueue.cs)

| Feature | Platform | Status | Source |
|---|---|---|---|
| Play songs / music-video audio / podcasts (yt-dlp → LibVLC) | B | Implemented & verified | `StreamResolver.cs`, `VlcAudioPlayer.cs` |
| YTM-playability guard (non-music categories blocked; podcasts allowed) | B | Implemented & verified | `StreamResolver.cs:IsNonMusicCategory` |
| Queue ops: set/add/play-next/remove/repeat/shuffle | B | Implemented & verified | `PlaybackQueue.cs` |
| Dislike filter: auto-advance & generated queues skip disliked/blocked; explicit plays bypass | B | Implemented & verified | `PlayerService.cs:PlayCurrentAsync`, harness-tested |
| Stream-error retry (re-resolve once, resume) | B | Implemented & verified | `PlayerService.cs:OnPlayerError` |
| Queue drag-to-reorder + clear-upcoming | L UI, Core B | Implemented & verified (Core logic); UI smoke-tested | `PlaybackQueue.MoveOrderTo/ClearUpcoming`, `Ui.QueueRow` |
| Playback speed 0.5×–2× | B (Core+backend); L UI | Implemented & verified (L) | `IAudioPlayer.Rate`, `VlcAudioPlayer` |
| Crossfade 0/3/5/8/12 s (single-output fade out/in) | B (Core); L UI | Implemented & verified (L playback test) | `PlayerService.StartFadeOut/In` |
| 10-band EQ + presets | B (backend); L UI | Implemented & verified (playback test) | `IAudioPlayer.SetEqualizerBands`, `VlcAudioPlayer` |
| Volume normalization (LibVLC compressor filter) | B (backend); L UI | Implemented & verified (playback test) | `IAudioPlayer.CompressorEnabled` |
| Audio output device selector (LibVLC enumeration, system default, persisted choice) | B UI | Implemented, not fully verified (Linux build passing; runtime selection not re-tested) | `IAudioPlayer.GetAudioOutputDevices/TrySetAudioOutputDevice`, `VlcAudioPlayer.cs`, `Views/AudioDevicePicker.cs` |
| Podcast resume positions (≥15 min tracks) | L | Implemented, not fully verified | `PodcastResumeService.cs` |
| Sleep timer 5–60 min, 10 s fade → pause → restore | L UI | Implemented, not fully verified (no timed end-to-end run) | `PlayerBar.cs:UpdateSleepTimer` |
| Keyboard/media shortcuts in window | B | Implemented & verified | Avalonia `MainWindow.cs:1075ff`; Windows hooks (below) |
| Global hotkeys (low-level hook, media/mouse/macro keys) | W | Implemented (pre-existing; not compiled here) | `Desktop/GlobalShortcuts.cs` |
| Global shortcuts via XDG portal (user-bindable keys) | L | **Experimental** — implemented, currently blocked by KDE portal backend `NotAllowed` | `GlobalShortcutsService.cs` |
| OS media integration | B | Implemented & verified | W: `Desktop/SmtcService.cs`; L: `MprisService.cs` + `DbusWire.cs` |

## Discovery, Home, Radio

| Feature | Platform | Status | Source |
|---|---|---|---|
| Search (all types) + suggestions | B | Implemented & verified | `InnerTubeClient.cs`, `YtmParser.cs` |
| YTM Home shelves (`FEmusic_home`) | W: shown without cookie gate; L: shown only with cookie | Implemented, not fully verified live (personalization needs user's cookie) | W/L `HomePage.LoadMoreShelvesAsync`, `InnerTubeClient.PostAsync` |
| "Recommended for you" mixed shelf at the top of signed-in Home (likes + recent listening + session seeds, radio mix, ≤2/artist) | B | Implemented & verified (Linux Home screenshot showed the mixed shelf above "Because you liked X"; Windows not runtime-tested here) | `AppServices.GetMixedForYouShelfAsync`, Home `LoadForYouAsync` |
| "Because you liked X" shelf (liked-artist frequency, seed rotation, ≤2/artist cap) | B | Implemented & verified (logic read + payloads observed) | `AppServices.GetForYouShelvesAsync/PickForYou` |
| "From your session" shelf | B | Implemented & verified | `HomePage.SessionHistoryShelf` |
| Genre/mood shelf on Home + manual Genres picker | B | Implemented, not fully verified | `Desktop/HomePage.xaml.cs`, `Avalonia/HomePage.cs:GenresAsync`, `AppServices.GetGenreRecommendationShelfAsync` |
| Song radio + endless autoplay extension + next-stream prefetch | B | Implemented & verified | `PlayerService.ExtendFromRadioAsync/PrefetchNextAsync`, `AppServices.MixRadio` |
| Related page, artist pages, collections, explore/moods browse | B | Implemented & verified | `BrowseAsync`, `PlayerExtras` |

## Library & account

| Feature | Platform | Status | Source |
|---|---|---|---|
| Google sign-in (OAuth loopback+PKCE; Data API) | B | Implemented & verified | `GoogleAuth.cs`, `GoogleClientConfig.cs` |
| Liked Music via **LM** playlist (not LL), dual-write like/unlike with `videos.rate`, membership cache | B | Implemented & verified (live counts observed) | `YouTubeDataApi.cs` |
| Playlists: list/create/add/remove/delete/rename, save-queue-to-playlist | B | Implemented & verified | `YouTubeDataApi.cs`, `AppServices*` |
| Ratings (like/dislike/none) with server sync + local cache | B | Implemented & verified | `AppServices.SetTrackRatingAsync` |
| "Not interested" local blocking + clear history | B | Implemented & verified | `NotInterested.cs` (both) |
| Recently played (local, ≤300, newest first) | B | Implemented & verified | `PlaybackHistory.cs` (both) |
| YT Music cookie sign-in (SAPISIDHASH) for InnerTube personalization | L (Core mechanism B) | Implemented, not fully verified live; hash/extraction unit-tested | `InnerTubeClient.ComputeSapisidHash/ExtractSapisid`, ProfilePage UI |

## Lyrics

| Feature | Platform | Status | Source |
|---|---|---|---|
| Plain lyrics (YTM browse) | B | Implemented & verified | `YtmParser.ParseLyrics` |
| Synced lyrics via LRCLIB: highlight, auto-scroll, click-to-seek | L | Implemented, not fully verified (parser unit-tested; LRCLIB payload shape verified; UI not screenshot-verified) | `Core/Lyrics.cs:LrcParser`, `AppServices.TryGetSyncedLyricsAsync`, `PlayerPage.ShowSyncedLyrics` |
| Lyrics provider footer display | B | Implemented & verified | `LyricsText.Footer` |

## UX & platform shells

| Feature | Platform | Status | Source |
|---|---|---|---|
| Lite mini-player (page/caches released, playback continues) | B | Implemented & verified | W: `Desktop` Lite; L: `MainWindow.Lite.cs`, `AppServices.TrimForLite` |
| Shelf edge chevrons (permanent when scrollable that direction) | L (W: `ShelfScroller.xaml`) | Implemented & verified (L UI harness) | `Ui.ShelfView/ShelfArrow` |
| Virtualized shelves/collections/tracks | B | Implemented & verified | `Ui.ShelfView`, `CollectionPage.cs` |
| Dynamic tint from artwork | L | Implemented, not fully verified (runs in smoke; not visually screenshot-verified) | `PlayerPage.ApplyTint` |
| Keep-on-top toggle (persisted) | L | Implemented, not fully verified | `PlayerBar` settings, `MainWindow.Topmost` |
| Track-change notifications (`notify-send`) | L | Implemented, not fully verified (no live notification observed this session) | `TrackNotifier.cs` |
| Minimal loading dash (2 px sweep) | L | Implemented & verified (smoke) | `PlayerBar._loadingSegment` |
| Full-width Fluent loading bar | L | **Removed** 2026-12-16 | formerly `_resolvingBar` ProgressBar |
| Fluent-blue sliders | L | **Removed** 2026-12-16 (now app-accent via `Ui.StyleSlider`) | `Ui.cs:StyleSlider` |
| Single-instance per channel + deep links (`yomu://`, watch URLs, clipboard paste) | B | Implemented & verified | `SingleInstance.cs` (both), `LinkParser.cs` |
| Dialogs: confirm/info/prompt, Google setup, link confirm, genre picker, save-to-playlist, update | B | Implemented & verified | Avalonia `Dialogs.cs`; Desktop `*Dialog.xaml` |
| Linux close confirmation on window close; logout/reboot/shutdown closes immediately without prompting | L | Implemented & verified (XSMP mock shutdown closed the window with no exit prompt; real KDE logout/reboot not re-run) | `MainWindow.cs:MainWindow_Closing`, `SessionClose.cs`, `App.axaml.cs` |
| Memory trimmer (malloc_trim / EmptyWorkingSet-style) | B | Implemented & verified | `MemoryTrimmer.cs` (both) |

## Integrations

| Feature | Platform | Status | Source |
|---|---|---|---|
| Discord Rich Presence (IPC socket) | L | Implemented, not fully verified (no live Discord test; dormant until Application ID set) | `DiscordPresenceService.cs` |
| Last.fm scrobbling (now-playing + 50%/4-min rule, browser auth) | L | Implemented, not fully verified (no credentials supplied for live test) | `LastFmService.cs` |
| Backup/restore zip (settings/history/progress; secrets redacted; auth excluded) | L | Implemented & verified (round-trip harness incl. redaction) | `BackupService.cs` |
| LAN PC↔PC remote control | — | **Planned (parked by user, 2026-12-16)** — design contract exists, no transport built | `PlaybackSession.cs` |
| Phone/TV companion apps | — | **Planned (deferred)** — device model in Core, no apps | `PlaybackSession.cs:IPlaybackEndpoint` |

## Updates & packaging

| Feature | Platform | Status | Source |
|---|---|---|---|
| Self-update: manifest check, SHA-256 verify, apply-after-exit, relaunch | B | Implemented & verified | `UpdateService.cs` (both), `linux/build.sh` |
| Stable channel (Windows setup/portable) | W | Implemented & verified (CI releases exist) | `stable.yml`, `tools/build-channel.ps1` |
| Linux stable channel | L | **Planned** — needs `linux-port`→`main` merge + stable workflow Linux job | — |
| Nightly channel (Windows + Linux, rolling prerelease, Pages manifest) | B | Implemented & verified (runs 41–42 published; manifest + tarball SHA verified) | `nightly.yml`, `linux/build.sh --channel nightly` |
| Linux CI (build artifact on push) | L | Implemented & verified | `linux.yml` |
| One-command Linux installer/updater (`install.sh`): manifest download, SHA-256 verify, preserve data, launcher entry + icon, cache refresh | L | Implemented & verified in isolated HOME against nightly.45 | `linux/install.sh`, `README.md`, site install page |

## Removed / deprecated (do not reintroduce)

- **Tmds.DBus.Protocol MPRIS writes** — replaced by hand-rolled `DbusWire` (writer truncates dicts in-process; daemon disconnects client).
- **LL ("Liked videos") as liked-music source** — replaced by **LM** playlist (LL kept only as rate-write side effect).
- **OAuth Bearer for InnerTube personalization** — Google 400s it on all clients; cookie auth is the supported path.
