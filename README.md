# YOMU Player

**YOMU Player is an independent YouTube Music desktop app for Windows and Linux.** Search and browse music, stream audio, manage a playback queue, and use account library features from a desktop client without embedding the YouTube Music website.

<p align="center">
  <a href="https://github.com/kabouls/YOMU-Player/releases/latest"><img src="https://img.shields.io/badge/Windows-Stable-E0002D?style=for-the-badge&logo=windows&logoColor=white" alt="Windows stable download"></a>
  &nbsp;
  <a href="https://github.com/kabouls/YOMU-Player/releases/tag/nightly"><img src="https://img.shields.io/badge/Windows%20%2B%20Linux-Nightly-111111?style=for-the-badge&logo=github&logoColor=white" alt="Windows and Linux nightly downloads"></a>
</p>

<p align="center">
  <a href="https://github.com/kabouls/YOMU-Player/actions/workflows/nightly.yml"><img src="https://github.com/kabouls/YOMU-Player/actions/workflows/nightly.yml/badge.svg" alt="Nightly build"></a>
  <a href="https://github.com/kabouls/YOMU-Player/actions/workflows/stable.yml"><img src="https://github.com/kabouls/YOMU-Player/actions/workflows/stable.yml/badge.svg" alt="Stable build"></a>
</p>

![YOMU Player Home](docs/images/home.png)

YOMU is an **unofficial** client, not affiliated with YouTube or Google. Audio is streamed; video playback and offline downloads are not provided. Playback depends on YouTube and yt-dlp availability.

## Platforms and downloads

| Platform | Available channel | Packages |
| --- | --- | --- |
| Windows 10 (1809+) / Windows 11, x64 | Stable and nightly | Installer and portable ZIP |
| Linux, x64 | Nightly | Portable `.tar.gz` |

Linux stable is planned and is not currently available. The Linux app uses system LibVLC at runtime. Its nightly package and build instructions are in the [nightly release](https://github.com/kabouls/YOMU-Player/releases/tag/nightly). Nightly builds are rolling prereleases and may have rough edges. Windows stable builds are listed on [Releases](https://github.com/kabouls/YOMU-Player/releases).

Windows releases are currently unsigned, so Windows SmartScreen may warn on first run. YOMU does not provide video playback or offline downloads.

## Features

Feature availability and verification differ by platform. The lists below separate verified features from features that are present but not fully verified, experimental, or planned.

### Implemented and verified

- **Search and discovery:** search with suggestions; Home, Explore, artist and related pages, collections, and moods browsing. Windows shows YouTube Music Home shelves without a cookie gate; Linux shows those shelves when a YouTube Music cookie is connected. The separate “Because you liked X” and “From your session” shelves are available independently.
- **Streaming playback:** songs, music-video audio, and podcasts; song radio with autoplay extension and next-stream prefetch; queue controls including repeat, shuffle, and play-next. Linux also supports queue drag-to-reorder and clear-upcoming. Disliked tracks are skipped in generated playback, while explicit plays bypass the filter; stream errors are retried once.
- **Your library:** Google sign-in for Liked Music, playlists, and ratings. Create and manage playlists, including saving a queue. Recently played history is stored locally; “Not interested” hides a Home recommendation locally, and history can be cleared.
- **Lyrics:** plain lyrics from YouTube Music.
- **Linux playback tools:** playback speed, crossfade, 10-band equalizer with presets, and volume normalization.
- **Compact listening:** Lite mode releases the full page while playback continues. Shelves, collections, and tracks are virtualized.
- **Desktop integration:** keyboard and media shortcuts inside the app; OS media integration through Windows SMTC or Linux MPRIS. Single-instance handling supports `yomu://` and recognized watch links.
- **Updates:** in-app update checks and SHA-256 verification on Windows and Linux; stable and nightly channels are available as listed above.
- **Linux:** backup and restore for settings, history, and progress; secrets are redacted and authentication is excluded.

### Implemented, not fully verified

These are present in the app, but the product audit has not fully verified their behavior end to end:

- **Linux:** cookie sign-in for InnerTube personalization; podcast resume positions; sleep timer; synced LRCLIB lyrics; dynamic artwork tint; keep-on-top; track-change notifications; Discord Rich Presence; and Last.fm scrobbling.
- **Windows:** global low-level hotkeys are implemented but were not compiled in the Linux product audit.
- **Both platforms:** account rating sync can fall back to a local rating if YouTube rejects or cannot complete the API update.

### Experimental

- Linux global shortcuts through the XDG desktop portal are experimental and currently blocked by the KDE portal backend returning `NotAllowed`.

## Keyboard and media controls

In-window shortcuts include `Space`/`K` for play or pause, `N` for next, `P` for previous, `J`/`L` to seek, `M` to mute, `/` to search, and `Ctrl+V` to open a copied link. Windows also integrates system media keys through SMTC; Linux exposes playback through MPRIS. Windows fallback macro and mouse shortcuts work only while the YOMU window is focused.

### Planned

- Linux stable releases are planned. LAN remote control and phone/TV companion apps are deferred or parked; they are not available features.

## Screenshots

<p align="center">
  <img src="docs/images/lite.png" width="440" alt="YOMU Player Lite mode">
</p>

The repository also contains an older, single-machine Task Manager comparison at [`docs/images/ram-comparison.png`](docs/images/ram-comparison.png). Its figures were recorded on one machine while the same music was playing, and are not a current or comparable benchmark; they should not be used to predict memory use on other systems.

## Install

### Windows

1. Download the installer or portable ZIP from [Releases](https://github.com/kabouls/YOMU-Player/releases).
2. For the installer, choose an install folder and optional shortcuts, then install. It is per-user and does not require administrator access.
3. For portable use, extract the ZIP and run `YomuPlayer.exe`. When writable, portable builds keep app data in a `data` folder beside the executable.

### Linux nightly

One-command install or update (adds the application launcher entry with icon, the `YomuPlayer` command, and preserves existing settings/history):

```bash
curl -fsSL https://raw.githubusercontent.com/kabouls/YOMU-Player/linux-port/linux/install.sh | bash
```

The installer downloads the latest Linux x64 nightly from the [nightly release](https://github.com/kabouls/YOMU-Player/releases/tag/nightly), verifies its SHA-256, installs to `~/YOMU-Player`, and refreshes the application launcher. The system needs `libvlc.so.5` at runtime (for example, `vlc-libs` on Fedora/Bazzite or `libvlc5` on Debian/Ubuntu); the installer checks and warns if it is missing. The package includes yt-dlp. Linux stable packages are not yet available. YOMU is an unofficial YouTube Music desktop client; Linux Home shelves require a connected YouTube Music cookie, while search and other browse surfaces remain available.

## Sign-in and account features

Google sign-in opens your default browser and uses OAuth with PKCE; YOMU does not ask for your Google password in the app. Sign-in enables account library actions such as Liked Music, playlists, and ratings. Rating sync can fail while the local rating remains saved. Linux can also use a YouTube Music cookie for personalized InnerTube Home shelves; that path is not fully verified. See [Google sign-in setup](docs/google-signin.md). If the OAuth app is in testing mode, only test users can sign in and refresh tokens expire after seven days.

## Build from source

### Windows

Requires Windows 10/11 and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). Inno Setup 6.7+ is needed only to build the installer.

```powershell
git clone https://github.com/kabouls/YOMU-Player.git
cd YOMU-Player
dotnet build src\YomuPlayer.Desktop\YomuPlayer.Desktop.csproj -c Debug
```

Run the app with:

```powershell
.\src\YomuPlayer.Desktop\bin\Debug\net8.0-windows10.0.19041.0\win-x64\YomuPlayer.exe
```

### Linux

Requires Linux, the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), and system LibVLC for runtime playback.

```bash
git clone https://github.com/kabouls/YOMU-Player.git
cd YOMU-Player
git checkout linux-port
dotnet build YomuPlayer.Linux.sln -c Release
```

To create a portable Linux tarball, run `sh linux/build.sh`.

## Help and contributing

For a setup problem or feature request, open an [issue](https://github.com/kabouls/YOMU-Player/issues). Contributions and fixes are welcome through [pull requests](https://github.com/kabouls/YOMU-Player/pulls); target `nightly` for new work.

YOMU uses [LibVLCSharp](https://github.com/videolan/libvlcsharp), [yt-dlp](https://github.com/yt-dlp/yt-dlp), the YouTube Data API, and YouTube InnerTube endpoints. Review YouTube's terms before distributing builds that resolve streams.
