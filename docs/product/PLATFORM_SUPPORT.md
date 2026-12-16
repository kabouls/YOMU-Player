# Platform Support

*Owner: Technical Product Owner (Ember). Audited against the local tree 2026-12-16.
Feature-by-feature status lives in [FEATURES.md](FEATURES.md).*

## Matrix

| | Windows | Linux |
|---|---|---|
| Frontend | WinUI 3 (`YomuPlayer.Desktop`, net8.0-windows) | Avalonia 11.3.6 (`YomuPlayer.Avalonia`, net8.0) |
| Audio backend | LibVLCSharp + bundled `VideoLAN.LibVLC.Windows` natives | LibVLCSharp over **system** `libvlc.so.5` (custom DllImportResolver) |
| Stream extraction | yt-dlp bundled in release | yt-dlp bundled in tarball; else data-dir copy → PATH |
| Shell integration | SMTC (`SmtcService.cs`), taskbar, **global hotkey hooks** (`GlobalShortcuts.cs`) | **MPRIS** (`MprisService.cs` on hand-rolled `DbusWire`), XDG portal shortcuts (**experimental**, portal-blocked), `notify-send` |
| Credentials | DPAPI-backed store | Secret Service via `secret-tool` (KWallet/gnome-keyring), fallback 0600 files |
| Data dir | `%LOCALAPPDATA%\YomuPlayer` (+ Nightly variant) | `$XDG_DATA_HOME/YomuPlayer` (+ ` Nightly`), or portable `data/` beside exe |
| Single instance | Named mutex/pipe (`SingleInstance.cs`) | Unix socket + stale recovery (`Platform/SingleInstance.cs`) |
| Lite mode | Yes | Yes (`MainWindow.Lite.cs`) |
| Arch | x64 only | x64 only (publish is `-r linux-x64`; ARM64 not currently built) |

## Linux desktop environments

- **KDE Plasma (primary, maintainer-tested)**: MPRIS widget + lock screen + media keys work;
  Secret Service via KWallet. Portal global shortcuts blocked by portal-kde backend bug.
- **GNOME**: MPRIS via shell media controls expected; gnome-keyring for secrets. Best-effort,
  not maintainer-verified.
- **Other Wayland/X11**: portable tarball works with any portal/tooling setup; needs system
  libvlc + a Secret Service provider (else 0600-file fallback) + xdg-open for browser flows.
- **Bazzite/Fedora Atomic**: supported via tarball (self-contained .NET). No `dnf install`
  path (atomic images block it); future Flatpak/AUR in DISTRIBUTION_STRATEGY.md.

## Packaging & artifacts

| Artifact | Produced by | Channel |
|---|---|---|
| `YOMU-Player-Setup-<ver>.exe` (Inno) | `tools/build-channel.ps1` (Windows CI) | stable + nightly |
| `YOMU-Player-Portable-<ver>.zip` | same | stable + nightly |
| `YOMU-Player-<ver>-linux-x64.tar.gz` | `linux/build.sh` (self-contained publish + yt-dlp + `.desktop` + icon + `portable.marker` + channel files) | nightly live; stable **planned** |

Release mechanics: `stable.yml` (tags `v*`) and `nightly.yml` (push to `nightly` branch or
manual) publish to GitHub Releases — `latest` for stable, rolling `nightly` prerelease
(which accumulates per-run assets; manifest always points at the newest). `linux.yml` is CI
only (artifact, not a release). Update manifests live on GitHub Pages:
`stable.json` / `nightly.json` with per-platform `{setup, portable, linux}` URL+SHA256.
Apps select channel by `channel.txt` beside the exe (nightly) or its absence (stable);
nightly uses a separate data folder.

## System dependencies (Linux runtime)

- `libvlc.so.5` (Bazzite/Fedora: `vlc-libs`; Debian/Ubuntu: `libvlc5`) — the only hard native dep.
- A Secret Service implementation for durable sign-in (or accept 0600-file fallback).
- `notify-send` (libnotify) for track-change notifications.
- `secret-tool` (libsecret) for keyring storage when present.
- Optional: `yt-dlp` on PATH if not using the bundled/per-user copy; Discord desktop for
  presence; KDE/GNOME media stack for MPRIS.

## Known platform limitations

- Portal global shortcuts don't bind on current KDE portal-kde (backend app-id bug).
- Keep-on-top relies on compositor honoring always-on-top (KWin: yes).
- No ARM, macOS, iOS, or Android builds.
- Windows Desktop lags Linux-Avalonia features listed in FEATURES.md (not compiled/tested
  in the Linux environment; treat Windows status from its last green CI build).
