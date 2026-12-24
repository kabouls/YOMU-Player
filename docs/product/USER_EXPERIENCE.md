# User Experience

*Owner: Technical Product Owner (Ember). Audited 2026-12-16 against both frontends.
Companions: [FEATURES.md](FEATURES.md) (status per feature) ·
[PLATFORM_SUPPORT.md](PLATFORM_SUPPORT.md) (where it runs).*

## Principles

1. **Native-feel first** — OS controls/patterns (WinUI on Windows, Fluent-based Avalonia on
   Linux), real media integration (SMTC/MPRIS), no web metaphors.
2. **Snappy or nothing** — virtualized shelves/lists, bounded caches, debounced saves,
   lazy lyrics. Perceived speed is a feature.
3. **Quiet chrome** — near-black surfaces, single crimson accent (#E0002D family), artwork
   provides color. Indicators are small and local: 2 px loading dash, small rings on
   play/artwork while resolving, slim error bar, update chip.
4. **Explicit beats automatic** — user clicks always win over filters/fades; manual
   pause/seek/skip cancels automation and restores volume.

## Navigation & pages (Linux/Avalonia; Windows uses XAML counterparts with platform differences)

| Page | Purpose | Key interactions |
|---|---|---|
| **Home** | Linux: account shelves (cookie-connected), "Recommended for you" mix, "Because you liked X", "From your session", optional manual genre shelf, Liked Music preview (signed-in). Windows: YTM browse shelves, the same signed-in For You/session/genre shelves, with "Recommended for you" first. | Shelf edge chevrons (Linux); Genres picker, For You shuffle toggle + Refresh; empty-state hint when nothing connected/played |
| **Library** | Liked Music, playlists, subscriptions, recently played (local) | CRUD playlists via dialogs; clear history |
| **Search** | YTM search + live suggestions | Type filters; Enter opens results; pasted links route by `LinkParser` |
| **Collection** | Album/playlist detail | Fixed header + virtualized tracks, Load more, play/shuffle-from-row |
| **Artist** | Artist browse page | Shelves + top tracks |
| **Player page** | Artwork left; right tabs **Up next** / **Lyrics** | Queue: click = play on release; drag vertically to reorder (insertion highlight); row menus (remove, play next…); Clear queue; Save queue. Lyrics: synced highlight + auto-scroll + click-to-seek, plain fallback, Google-search fallback button |
| **Profile** | Account, updates, changelog, **Integrations** (Discord, Last.fm, YT cookie), **Your data** (backup/restore) | Sign-in/out; connect flows with inline status text |
| **Lite mode** | 420×360 logical-pixel mini-player (both platforms) | Page/caches released (`TrimForLite`), playback controls and queue context |

## Player bar & settings

- Seek slider (top edge, loading dash sweeps above it only while resolving), transport,
  shuffle/repeat, like/dislike (signed-in), time readout, volume (icon mute + slider,
  scroll-to-adjust), devices button (opens the **Audio device** picker: System default + LibVLC outputs; remote Phone/TV section is future-only).
- **Playback settings flyout**: audio quality radios, autoplay toggle, sleep timer
  (Off/5–60 min + live countdown), track-change notifications, crossfade length, playback
  speed, normalize toggle, EQ (enable + preset + 10 sliders −12…+12 dB), dynamic tint,
  keep-on-top. (Linux flyout is scrollable; Windows flyout predates most of these.)
- Sliders everywhere use the app accent (crimson progress, faint track, white thumb),
  not the Fluent system blue. The accent family was shifted to `#E0002D` so small white
  text meets WCAG AA contrast.
- Layouts wrap/adapt from the 640×480 minimum window (including the open sidebar) through
  maximised/4K and DPI scaling, and the 420×360 Lite window: action rows, headers, cards,
  dialogs, title/player bars and Lite transport use responsive breakpoints rather than fixed
  widths. Runtime visual verification of these responsive states remains outstanding.
- Context menus on both platforms use 16 px icons; track cards reveal their hover/focus play
  affordance on keyboard focus (Windows honours system reduced-motion).

## Key flows

- **First run**: anonymous browsing works instantly; sign-in (Profile/Library) unlocks
  likes/playlists. Personalized Home additionally needs the SAPISID cookie
  (Profile → Integrations) with in-app instructions and a verify check.
- **Play a song**: click → player page opens, previous audio stops immediately, resolving
  state (dimmed title, rings, dash) → audio. Radio extension keeps queue endless when
  autoplay is on. Disliked track clicked explicitly plays (by design).
- **Queue**: drag rows to reorder upcoming/played entries (current row can't be dragged);
  Clear queue keeps the playing track only; Save queue → playlist dialog.
- **Lyrics**: tab loads LRCLIB synced first (highlight follows position, click seeks),
  else YTM plain text, else offer Google search.
- **Sleep timer**: pick duration in flyout → countdown shown in flyout + settings tooltip →
  10 s fade → pause → volume restored.
- **Backup/restore**: Profile → Your data → file pickers; restore asks for confirmation
  (settings/history/resume points replaced; sign-in untouched).
- **Updates**: silent check; chip → dialog with notes + progress → apply after exit → relaunch.
- **Close**: clicking the window close button asks before exit (Lite mode is offered as an
  alternative). Linux logout, reboot, and shutdown close the app immediately so the session
  can finish.

## Keyboard & media keys

- In-window (Avalonia `MainWindow`): Space play/pause, ←/→ prev/next or seek ±5 s (with
  modifiers), ↑/↓ volume, M mute, media keys (play/pause/next/prev/stop), Alt+arrows
  nav history, Ctrl+V paste-link open. Typing in text fields suppresses transport keys.
- Windows additionally: low-level keyboard/mouse hooks (`Desktop/GlobalShortcuts.cs`)
  handle media keys and fallback combos while a YOMU window is active. Linux: system media keys via MPRIS; portal-bindable
  custom keys implemented but blocked by the KDE portal backend (see FEATURES.md).

## Performance experience (measured claims — keep method attached)

- Historical Task Manager observation (same maintainer machine/song): Chrome+YTM ≈960 MB/11
  processes vs YOMU ≈126 MB/1 process; Lite ≈26 MB. This is not a current/comparable benchmark
  or a prediction for other systems. Screenshot: `docs/images/ram-comparison.png`.
- No other numeric performance claims are made anywhere; caches/TTLs and virtualization
  exist to protect the budgets in TECHNICAL_OVERVIEW.md.

## Known UX gaps

- Linux Lite mode exists but lacks Windows' full trim parity checks in this audit.
- Remote phone/TV/LAN playback is planned — the Available devices section is informational only.
- Windows runtime visual/accessibility checks and Linux full-playback/Lite memory profiling remain outstanding.
- Home is intentionally sparse without cookie + likes + session (hint text explains why).
- Settings depth (EQ sliders, integration credentials) lives in flyout/Profile — no
  dedicated Settings page on either platform.
