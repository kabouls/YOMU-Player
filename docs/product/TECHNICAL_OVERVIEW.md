# Technical Overview

*Owner: Technical Product Owner (Ember). Audited against the local tree 2026-12-16.
Companions: [FEATURES.md](FEATURES.md) (what exists) · [PLATFORM_SUPPORT.md](PLATFORM_SUPPORT.md)
(where it runs) · repository agent rules in AGENTS.md (outside the product-docs publish set).*

## Projects

| Project | Target | Role |
|---|---|---|
| `src/YomuPlayer.Core` | net8.0 | Engine: playback, queue, InnerTube, Data API, parsers, queue/session models, LRC parser |
| `src/YomuPlayer.Audio.Vlc` | net8.0 | LibVLC backend (`IAudioPlayer`); LibVLCSharp 3.10.2 |
| `src/YomuPlayer.Avalonia` | net8.0 | Linux app, Avalonia 11.3.6 (Fluent), self-contained publish |
| `src/YomuPlayer.Desktop` | net8.0-windows10.0.19041.0 | Windows app, WinUI 3 / WindowsAppSDK 1.*, VideoLAN.LibVLC.Windows 3.0.24 |
| `src/YomuPlayer.Cli` | net8.0 | Diagnostics CLI (`search/resolve/next/related/session dump`) |
| `src/YomuPlayer.PlayCli` | net8.0 | Headless playback helper |

Solutions: `YomuPlayer.Linux.sln` (Core + Audio.Vlc + Avalonia) for this machine;
`YomuPlayer.sln` (Core/Cli/PlayCli-oriented) for Windows-side tooling. The Windows app is
built via `tools/build-channel.ps1` (Desktop csproj), not the .sln.

## Core engine

- **`PlayerService.cs`** — playback state machine over `IAudioPlayer`. Automatic advances
  pass `TrackFilter` (dislike/block); explicit plays bypass. End-of-queue → radio extension
  (`ExtendFromRadioAsync`, dedupe vs queue) when `Autoplay` on; next-track stream prefetch;
  one-shot retry with fresh URL on stream error. Crossfade/EQ/rate/compressor are passthroughs
  plus fade automation that writes backend volume directly while `_targetVolume` tracks intent.
- **`PlaybackQueue.cs`** — `_tracks` + play-order `_order` + position. Shuffle is Fisher-Yates
  with current pinned first (`Rebuild`). `MoveOrderTo`/`ClearUpcoming` added 2026-12-16.
- **`InnerTubeClient.cs`** — `music.youtube.com/youtubei/v1/*`, WEB_REMIX context. Auth
  precedence in `PostAsync`: **SAPISIDHASH cookie** (if configured) → OAuth Bearer (unused;
  Google 400s desktop OAuth on InnerTube — verified on WEB_REMIX/ANDROID_MUSIC/WEB).
- **`YtmParser.cs` / `MediaModels.cs`** — tolerant renderer-tree walking into
  `Shelf/MediaItem/Track` records. Layout drift breaks parsing softly, not the queue.
- **`YouTubeDataApi.cs`** — official Data API v3: channel, LM liked-music read/write
  (`GetLikedMusicPageAsync`, `RemoveFromLikedMusicAsync`), playlists CRUD, ratings.
  LM is the liked-music source of truth; `videos.rate` is written alongside.
- **`StreamResolver.cs`** — yt-dlp discovery ($YOMU_YTDLP → data-dir copy → exe-adjacent →
  PATH), category guard (`IsNonMusicCategory`: blocks Gaming/Sports/News/etc., allows
  Music + podcast/talk), stream cache + prefetch warmup.
- **`Lyrics.cs`** — `LrcParser`: `[mm:ss.xx]` tags (multi-tag lines), `[offset:]`, word-tag
  stripping. `LyricsText.SyncedLines` carries synced lines when present.
- **`PlaybackSession.cs`** — device model for future remote playback: `PlaybackSnapshot`,
  polymorphic `PlaybackCommand`, `IPlaybackEndpoint`, `LocalPlaybackEndpoint` (only endpoint
  registered today; remote playback transport is not implemented).

## Linux app (Avalonia)

- **Services** (`Services/AppServices.cs`, ~1600 lines): DI-free static composition root —
  `Yt` (InnerTube), `Data` (Data API), `Player`, `Auth`. Owns caches (pages 5 min, liked
  sample 15 min, LM membership 5 min, ForYou disk+memory keyed by seed cursor), dislike sync,
  radio mixing (`MixRadio`: shuffle + push session-recents back), For You picking
  (`PickForYou`: dedupe, ≤2/artist), mixed Home recommendations
  (`GetMixedForYouShelfAsync`: liked + history + session seeds), LRCLIB synced-lyrics fetch with YTM fallback.
- **Platform** (`Platform/`): `DbusWire` (hand-rolled D-Bus: AUTH EXTERNAL, framing,
  libdbus-exact marshaling — header structs 8-aligned; array length excludes post-length
  alignment padding; header SIGNATURE is type `g`), `MprisService`, `GlobalShortcutsService`
  (portal v2: CreateSession/Response/BindShortcuts with hand-encoded `a{sava{ss}}`),
  `DiscordPresenceService` (IPC socket frames), `TrackNotifier` (`notify-send`),
  `SingleInstance` (Unix socket, stale recovery), `MemoryTrimmer` (`malloc_trim`).
- **Auth** (`Auth/`): `GoogleAuth` (loopback+PKCE, refresh-on-demand), `AuthStore`
  (Secret Service via `secret-tool`, fallback 0600 file; generalized named secrets used for
  the YT cookie `yt-cookie-v1`), `GoogleClientConfig` (shipped `google-client.json` next to
  exe or in data dir; Contents-copied at build when present).
- **Views**: Home, Library, Search, Collection, Artist, Shelves, Player (page + queue/lyrics
  tabs), Profile (account + Integrations + Your data), Lite (`MainWindow.Lite.cs`), dialogs
  (`Dialogs.cs`: confirm/info/prompt, Google setup, link confirm, genre picker, save-to-
  playlist, update), shared factories in `Ui.cs` (shelf virtualization + edge chevrons,
  `StyleSlider`, queue rows with drag), `SmoothScroll` easing. Main-window close asks for
  confirmation; `SessionClose` lets Linux logout/reboot/shutdown close without that prompt.
- **UpdateService**: manifest from `update-source.json` beside exe (or `YOMU_UPDATE_MANIFEST`),
  channel must match `channel.txt` (absent = stable), SHA-256 verify, shell applier waits
  for exit → unpacks → relaunches (handles subfolder tarballs).

## Windows app (Desktop)

WinUI 3/XAML twin: own `AppServices`, `SmtcService` (SMTC), `GlobalShortcuts` (low-level
keyboard/mouse hooks incl. media keys + macro combos), `ShelfScroller.xaml`, Lite mode,
`NativeWindowHooks`, Inno setup + portable zip via `tools/build-channel.ps1`.
**Desktop has not received the 2026-12-16 Avalonia features** (sleep-timer UI, notifications,
portal, Discord, Last.fm, backup, tint, cookie UI, queue drag UI, new settings). Core APIs
for all of them exist; mirroring is future work. Desktop was not compiled in the Linux
environment — treat its state as "as of its last Windows build".

## Invariants

- Disliked/blocked tracks never auto-play; explicit plays always bypass.
- Credentials (OAuth state, SAPISID cookie, API keys) only in Secret Service / 0600 files;
  never in git, `settings.json`, or backups (BackupService redacts by construction).
- Bounded caches, virtualized lists, debounced writes — memory footprint is a product claim.
- `google-client.json` is gitignored; release artifacts carry it as installed-app content.

## Build / test / release

```bash
# .NET SDK 8 lives at ~/.dotnet (not on PATH)
export PATH="/var/home/bul/.dotnet:$PATH" DOTNET_ROOT=/var/home/bul/.dotnet
dotnet build YomuPlayer.Linux.sln            # or -c Release
dotnet src/YomuPlayer.Avalonia/bin/Debug/net8.0/YomuPlayer.dll   # needs DISPLAY/WAYLAND_DISPLAY
sh linux/build.sh [--no-ytdlp] [--channel stable|nightly]        # + VERSION_OVERRIDE env
```
CI: `linux.yml` (push/PR on `main`+`linux-port`: build + tarball artifact),
`nightly.yml` (push to `nightly` branch or manual: Windows build, Linux build from
`linux-port` ref, merged publish to rolling `nightly` prerelease + Pages `nightly.json`),
`stable.yml` (tags `v*`: Windows stable; Linux stable **not yet** wired).
Update manifests: `https://kabouls.github.io/YOMU-Player/{stable,nightly}.json`.

## Known platform quirks (do not rediscover these the hard way)

- **dbus-daemon/broker validation is strict**: the three DbusWire rules in FEATURES.md
  history (struct alignment, `g` signatures, array-length padding) each caused silent
  disconnects. Tmds.DBus.Protocol 0.21.2 (still an Avalonia dependency) must not be used
  for owned-name D-Bus services — its pooled writers truncate dicts in this process.
- **KDE portal GlobalShortcuts backend** returns `NotAllowed` (app-id registration failure)
  for all apps on the dev machine; client logs and stands down.
- **Bazzite is atomic**: `dnf install` is blocked; user-local binaries (`~/.local/bin/gh`)
  or Flatpaks are the way. `sudo` needs the user's password.
- **Agent GUI launches** need `DISPLAY=:0 XAUTHORITY=/run/user/1000/xauth_TyfwRK` (or Wayland
  env) in non-login shells on this machine.
- **Firefox (Flatpak) remote timeouts** under load cause "already running but not
  responding" when other apps open links — system issue, not YOMU; portal restart mitigates.
