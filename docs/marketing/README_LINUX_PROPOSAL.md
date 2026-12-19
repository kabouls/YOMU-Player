# README Linux Section Update Proposal

**Author:** Marketing Agent  
**Date:** 2026-12-17  
**Target:** Technical Product Owner (for README.md update)

## Proposed Change

Update the Linux section in README.md to reference the new detailed installation guide.

### Current README.md Linux section (linux-port branch)

```markdown
### Linux nightly

Download and extract the Linux x64 `.tar.gz` from the [nightly release](https://github.com/kabouls/YOMU-Player/releases/tag/nightly). The system needs `libvlc.so.5` at runtime (for example, `vlc-libs` on Fedora/Bazzite or `libvlc5` on Debian/Ubuntu). The tarball includes yt-dlp and desktop integration files. Linux stable packages are not yet available. YOMU is an unofficial YouTube Music desktop client; Linux Home shelves require a connected YouTube Music cookie, while search and other browse surfaces remain available.
```

### Proposed replacement

```markdown
### Linux nightly

Download and extract the Linux x64 `.tar.gz` from the [nightly release](https://github.com/kabouls/YOMU-Player/releases/tag/nightly). The tarball includes yt-dlp and desktop integration files.

**Requirements:**

- Linux x86_64
- LibVLC at runtime (`vlc-libs` on Fedora/Bazzite, `libvlc5` on Debian/Ubuntu, `vlc` on Arch/openSUSE)

For detailed distribution-specific instructions, desktop entry setup, build-from-source steps, and troubleshooting, see the [Linux installation guide](docs/marketing/linux-install.md).

Linux stable packages are planned but not yet available.
```

### Proposed Linux build-from-source section replacement

Current:

```markdown
### Linux

Requires Linux, the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), and system LibVLC for runtime playback.

```bash
git clone https://github.com/kabouls/YOMU-Player.git
cd YOMU-Player
git checkout linux-port
dotnet build YomuPlayer.Linux.sln -c Release
```

To create a portable Linux tarball, run `sh linux/build.sh`.
```

Proposed:

```markdown
### Linux

Requires Linux x86_64, the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), and system LibVLC for runtime playback.

```bash
git clone https://github.com/kabouls/YOMU-Player.git
cd YOMU-Player
git checkout linux-port
dotnet build YomuPlayer.Linux.sln -c Release
```

To create a portable Linux tarball, run `sh linux/build.sh`.

For distribution-specific .NET SDK installation, LibVLC dependencies, and yt-dlp setup, see the [Linux installation guide](docs/marketing/linux-install.md).
```

## Rationale

The README should remain concise while pointing users to detailed documentation. The new `docs/marketing/linux-install.md` covers:

- Distribution-specific prerequisites (Fedora/Bazzite, Debian/Ubuntu, Arch, openSUSE)
- Detailed pre-built installation with desktop entry setup
- Comprehensive build-from-source instructions
- Post-installation notes (MPRIS, Wayland, OAuth, cookie sign-in)
- Troubleshooting for common issues

This keeps the README scannable while providing detailed help where needed.
