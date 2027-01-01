# Internal Changelog

*Owner: Technical Product Owner (Ember). Internal/dev-facing history, including changes not
yet in public stable releases. User-facing in-app changelog: `changelog.json` (bundled by
`tools/build-channel.ps1`). Last audited: 2027-01-02.*

## 2027-01-02 - Stable 1.3.2 Windows fixes

- Sanitized the Windows `PATH` handed to `yt-dlp` so directory junctions (for example
  Codex/Node junctions under `%LOCALAPPDATA%`) cannot make Python fail with `WinError 448`
  and cause tracks to skip. Wired `Player.ErrorOccurred` to `log.txt` and the error banner.
- Moved the global low-level keyboard/mouse hooks to a dedicated message-pump thread and
  ignored non-button mouse messages, eliminating cursor lag while the UI thread is busy.
- `GetTrackRatingAsync` now learns server-side thumbs-down ratings into the local per-account
  dislike filter, removes them from upcoming queues, and skips them if they are current.

## 2026-12-16 - Lite mode dimension correction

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
