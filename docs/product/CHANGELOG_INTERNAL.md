# Internal Changelog

*Owner: Technical Product Owner (Ember). Internal/dev-facing history, including changes not
yet in public stable releases. User-facing in-app changelog: `changelog.json` (bundled by
`tools/build-channel.ps1`). Last audited: 2026-12-16.*

## 2026-12-24 — Signed-in Home mixed recommendation shelf

- Signed-in Home now starts with a "Recommended for you" shelf. It scores artists from
  Liked Music, local play history, and the current session, seeds YouTube Music radio from
  the top artists, and interleaves those radios (≤2 tracks per artist). A manually picked
  Home genre can fill remaining slots. Tracks have no genre metadata, so listening history
  is the style signal. `GetMixedForYouShelfAsync` on both frontends.

## 2026-12-24 — Linux logout/shutdown no longer blocked by the exit prompt

- Avalonia cancelled every main-window close so the "Exit YOMU Player?" dialog could run.
  On Linux that cancel is treated as a refused session-manager close, so logout, reboot,
  and shutdown stopped while the app was open. Session/app shutdown now closes immediately
  (including busy dialogs); clicking the window close button still asks first.
  `SessionClose.cs`, `MainWindow.cs`, `Dialogs.cs`, `App.axaml.cs`.

## 2026-12-19 — Hide empty primary button in info dialogs

- `DialogWindow` no longer adds an empty accent primary button when `primaryText` is empty
  (e.g. the post-update "What's new" info dialog), which previously showed a blank red
  button beside Close.

## 2026-12-19 — One-command Linux installer

- Added `linux/install.sh` for a single copy-paste install/update:
  `curl -fsSL https://raw.githubusercontent.com/kabouls/YOMU-Player/linux-port/linux/install.sh | bash`.
  Fetches the latest nightly from the Pages manifest, verifies the tarball SHA-256,
  preserves existing `data/` (settings/history/yt-dlp), installs to `~/YOMU-Player`
  atomically, writes the launcher entry with absolute Exec/Icon paths, updates the
  hicolor icon theme and desktop/KDE service caches, restarts `plasma-plasmashell`
  when active, and checks for `libvlc.so.5` with distro-specific guidance.
- Updated Linux README and site install page to lead with the one-liner; manual
  extraction remains documented as a fallback. Verified in an isolated `$HOME`
  against nightly.45 (download, checksum, extraction, launcher/icon/symlink creation).
- Fixed X11 WM_CLASS (`io.github.kabouls.YOMUPlayer`) to match the desktop entry's
  `StartupWMClass`, so KDE task-manager pins associate with the application entry
  instead of a generic `file://.../YomuPlayer` document and keep their icon/launch action.
  Installer also migrates that old file-URL pin to the `.desktop` entry on upgrade.

## 2026-12-19 — Responsive UI pass, accessible accent, context-menu icons, audio output picker

- Both frontends: long-title rows constrain titles with explicit badges, action/header rows
  wrap, dialogs fit narrow/short windows, title/player bars adapt, and PlayerPage handles
  short heights. Lite mode now uses a centered transport strip and star-sized queue so
  420×360 does not clip.
- Windows Desktop: custom `WrapPanel`/`DialogSizing` helpers; AdaptiveTrigger breakpoints on
  Home, Search, Collection, Artist and PlayerBar; reduced-motion handling via
  `UISettings.AnimationsEnabled`; Profile padding 28,8,28,24 and 72 px avatar.
- Linux Avalonia: title rows constrained, hand cursors/focus-visible play overlay, filter
  chips wrap, recent-history cards responsive, track rows hide the Album column when narrow,
  dialogs scroll/fit owner window, Profile inputs stretch up to 340 px, duplicate
  Check-for-updates removed, manual Genres picker restored on Home with genre recommendation
  shelf (Linux lane re-enabled; runtime verification pending).
- Accent fill changed from `#FF0033` to `#E0002D` across both platforms (including embedded
  OAuth pages) for WCAG AA small-text contrast; references updated.
- Linux parity restored: context-menu icons using Material Symbols, and the audio output
  device picker (`AudioDevicePicker.cs`, LibVLC enumeration/selection, persisted choice in
  `AppSettings.AudioOutputDeviceId`, system default + future devices section) wired from
  PlayerBar and Lite mode. Linux solution builds with 0 errors (5 warnings).
- Not runtime verified: Windows build/runtime (no Windows host); Linux visual/accessibility
  and playback/Lite memory checks remain outstanding.

## 2026-12-16 — Lite mode dimension correction

- Corrected the documented Lite window size from 420×228 to 420×360 logical pixels on both
  Windows and Linux, matching `MainWindow.xaml.cs` and `MainWindow.Lite.cs`.

## 2026-12-16 — Documentation audit (this entry)

- Product docs rewritten from a full source audit of the **local tree** (not GitHub):
  status taxonomy (verified / not-fully-verified / experimental / planned / removed),
  per-feature source references, Windows↔Linux separation. Corrections vs earlier drafts:
  Lite mode exists on **both** platforms; Windows has shipped hook-based global shortcuts;
  Desktop has **none** of the 2026-12-16 Avalonia features (Core APIs shared).
- Established Ember as Technical Product Owner / source of truth (see AGENTS.md); duty:
  update these docs in the same session as significant features, without touching unrelated work.
- Follow-up consistency audit: clarified that the Home cookie gate and removal of the genre shelf
  apply to Linux/Avalonia; Windows still loads YTM Home and the genre recommendation shelf.
  Corrected Windows hook scope to active YOMU windows, marked the RAM figures as historical,
  and removed product-doc links to repository files excluded from product-doc publishing.

## 2026-12-16 — Linux nightly published; must-haves & nice-to-haves (14 commits, `39289e1`…`faebfbc`)

- **MPRIS** (`39289e1`): hand-rolled D-Bus client (`DbusWire.cs`) after proving
  Tmds.DBus.Protocol truncates dict writes in-process. Three wire rules fixed: 8-aligned
  header structs, `g`-typed SIGNATURE fields, array length excludes post-length padding.
- **Must-haves** (`3a1df76`, `f38f351`, `e8506af`): queue `MoveOrderTo`/`ClearUpcoming` +
  drag UI + Clear button; sleep timer with fade; `notify-send` track notifications;
  GlobalShortcuts portal client (blocked by portal-kde `NotAllowed` backend bug);
  channel-aware `build.sh` with manifest generation.
- **Nice-to-haves** (`128907c`, `70275b8`, `90f8152`): LibVLC rate/EQ/compressor + Core
  crossfade; LRC parser + LRCLIB synced lyrics (click-to-seek); dynamic tint; podcast speed +
  resume; Discord IPC presence; Last.fm scrobbling; backup/restore (secret-redacting);
  keep-on-top. LAN control explicitly parked; phone app remains deferred.
- **UI polish** (`f0bd13f`, `785c489`): 2 px sweeping loading dash replaces full-width bar;
  sliders restyled from Fluent blue to app crimson (`Ui.StyleSlider`).
- **Cookie personalization** (`0ed2fa9`, `d202c9d`): SAPISIDHASH auth in InnerTubeClient
  (OAuth Bearer empirically 400s on WEB_REMIX/ANDROID_MUSIC/WEB); generalized named secrets
  in `AuthStore`; Profile Integrations cookie UI with live verify; Home un-hides Quick picks.
- **Home simplification** (`de5dd36`): regional/generic + genre shelves removed; account
  (cookie) + liked-based + session shelves only; permanent edge chevrons on shelves.
- **Nightly publishing** (`b1b39d4`, `faebfbc` + nightly branch `70932ce`, `70f401e`):
  nightly.yml split into Windows/Linux/publish jobs with merged Pages manifest;
  `VERSION_OVERRIDE` plumbing. Run 41 published first Linux nightly (found+fixed:
  Windows asset URLs carried raw `D:\` paths); run 42 (`1.0.0-nightly.42`) verified live —
  manifest URLs clean, tarball SHA matches manifest.

## Pre-session baseline (≤ `c962572`, condensed)

- **Linux/Avalonia port**: full feature parity (pages, player, Lite, dialogs), XDG paths,
  Secret Service tokens, Unix-socket single instance, system libvlc loading, yt-dlp discovery.
- **Playback correctness**: disliked songs never auto-play (explicit bypass); LM liked-music
  sync (dual-write with `videos.rate`); YTM-playability category guard in StreamResolver.
- **Performance**: virtualized shelves/collections, cache locks, debounced history saves;
  scroll-crash fix for null virtualization template data.
- **Identity/UX**: Material Symbols icon set (emoji glyphs removed); shelf hover arrows then
  smooth-scroll easing; Google sign-in resilience (multi-opener + clipboard fallback).
- **Packaging**: Linux CI workflow, portable tarball builder, README build-from-source
  (Windows + Linux); Windows stable/nightly channels with Pages manifests and Inno/portable
  artifacts (`tools/build-channel.ps1`, `stable.yml`, `nightly.yml`).
- **Device model**: `PlaybackSession`/`IPlaybackEndpoint` contract for future phone/TV/LAN
  endpoints (`docs/remote-playback.md`); local endpoint only shipped.
