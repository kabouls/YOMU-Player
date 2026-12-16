# Master Product Brief — YOMU Player

*Owner: Technical Product Owner (Ember) — source of truth for product facts.
Last audited against the local tree: 2026-12-16. Companion docs:
[FEATURES.md](FEATURES.md) · [TECHNICAL_OVERVIEW.md](TECHNICAL_OVERVIEW.md) ·
[USER_EXPERIENCE.md](USER_EXPERIENCE.md) · [PLATFORM_SUPPORT.md](PLATFORM_SUPPORT.md) ·
[CHANGELOG_INTERNAL.md](CHANGELOG_INTERNAL.md) · agent rules in AGENTS.md (repository-level, outside the product-docs publish set)*

## What it is

YOMU Player is a **native, lightweight desktop client for YouTube Music** — no Electron, no
embedded browser. Playback is LibVLC; metadata/search/radio is YouTube's InnerTube API;
library/likes/playlists use the official YouTube Data API.

- **Windows** (`src/YomuPlayer.Desktop`, WinUI 3) — the original product; stable + nightly.
- **Linux** (`src/YomuPlayer.Avalonia`, Avalonia 11) — port sharing the same Core engine;
  nightly channel live since 2026-12-16, stable pending.
- Shared engine: `YomuPlayer.Core` + `YomuPlayer.Audio.Vlc` (see TECHNICAL_OVERVIEW.md).

## Problem

Desktop YouTube Music usually means a browser tab or an Electron wrapper: hundreds of MB of
RAM, many processes, weak OS integration, and on Linux essentially no native option.

Historical measurement on the maintainer's machine (Task Manager, same song): Chrome +
YouTube Music ≈ **960 MB / 11 processes** vs YOMU ≈ **126 MB / 1 process**, and ≈ **26 MB in
Lite mode**. It is not a current or comparable benchmark and should not be used to predict
memory use on other systems.

## Target users

1. **Windows power users** — memory-conscious, media-key/taskbar oriented.
2. **Linux/KDE users** (incl. Bazzite/Fedora Atomic) — underserved today; MPRIS/KDE
   integration and a runnable tarball matter most to them.
3. **YouTube Music Premium subscribers** — heavy playlist/radio users who want queue
   control and extras (EQ, crossfade, synced lyrics, sleep timer, scrobbling) the web
   player lacks.

## Differentiators (verified in FEATURES.md)

- Native on **both** OSes from one Core codebase; single-process, bounded caches.
- **Lite mode** mini-player on both platforms (page discarded, playback continues).
- Linux-only extras: synced lyrics, crossfade, 10-band EQ, normalization, sleep timer with
  fade, podcast speed + resume, Discord presence, Last.fm, backup/restore. Several remain
  implemented but not fully verified; see FEATURES.md for status.
- Respectful automation: disliked songs never auto-play; local history never leaves the device.
- Self-updating stable + nightly channels with checksum-verified downloads — no store required.

## Scope

**In scope:** audio playback of YTM-playable content (songs, music-video audio, podcasts),
search/browse/radio, liked music & playlists (signed-in), queue management, plain + synced
lyrics, audio enhancements, OS integrations, self-update.

**Out of scope / deferred:** video playback (audio-first), offline downloads (streaming only),
phone/TV apps (deferred; device contract is in `PlaybackSession.cs`), LAN PC↔PC remote control
(parked 2026-12-16), macOS (none), ARM builds (none today).

## Channels

- **Stable** (`main`, tags `v*`): Windows setup/portable. Linux stable planned.
- **Nightly** (`nightly` branch + `linux-port` checkout for Linux): rolling prerelease with
  Windows setup/portable **and** Linux tarball; Pages manifest `nightly.json`. Live since
  `1.0.0-nightly.42` (2026-12-16).

## Success criteria

- Nightly builds green in CI on every push; nightly usable daily.
- Zero credential leakage (OAuth client, tokens, cookies never in git).
- Every public/marketing claim traceable to FEATURES.md status *Implemented and verified*.
- Linux stable cut shipped after nightly soak.

## Constraints

- InnerTube is unofficial: OAuth Bearer tokens are rejected (400) — personalization uses
  user-supplied SAPISID cookie auth. Stream availability depends on yt-dlp + YouTube.
- Solo-maintainer bandwidth with AI agent assistance (see AGENTS.md roles).
