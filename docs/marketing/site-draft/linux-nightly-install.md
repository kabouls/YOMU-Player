---
title: "YOMU Player for Linux — Install the Nightly Build"
description: "Download the Linux x64 nightly archive for YOMU Player, an unofficial YouTube Music desktop client. Linux stable packages are not available yet."
permalink: /linux-nightly-install.html
layout: default
---

# Install YOMU Player on Linux

YOMU Player is an unofficial YouTube Music desktop client with a portable Linux x64 nightly package. Linux stable releases are planned but not currently available. Nightly builds are rolling prereleases and may have rough edges.

## Quick install

Paste this into a terminal:

```bash
curl -fsSL https://raw.githubusercontent.com/kabouls/YOMU-Player/linux-port/linux/install.sh | bash
```

This downloads the latest Linux x64 nightly, verifies its SHA-256, installs or updates `~/YOMU-Player` while preserving app data, adds **YOMU Player** to your application launcher with its icon, creates the `YomuPlayer` command, and refreshes KDE/GNOME caches. Re-run the same command any time to update to the newest nightly.

## Requirement

The system must provide `libvlc.so.5` at runtime. Examples include `vlc-libs` on Fedora/Bazzite and `libvlc5` on Debian/Ubuntu. Package names can differ by distribution and release. The installer checks for it and prints the exact command if it is missing.

## Manual install

1. Open the [YOMU nightly release](https://github.com/kabouls/YOMU-Player/releases/tag/nightly).
2. Download the Linux x64 `.tar.gz` asset and extract it.
3. Run the included launcher from the extracted directory. Keep the folder intact so its bundled yt-dlp and desktop integration files remain available.

The nightly release also contains Windows packages. Select the Linux x64 archive, not the Windows setup or ZIP.

## Personalization and accounts

Linux YouTube Music Home shelves require a connected YouTube Music cookie. This cookie-based InnerTube personalization is separate from Google OAuth sign-in. Google sign-in enables account library actions such as Liked Music, playlists, and ratings. Search and other browse surfaces remain available without connecting a cookie. See [account and limitations]({{ '/account-and-limitations.html' | relative_url }}).

If launch or playback fails, check [Linux troubleshooting]({{ '/troubleshooting.html' | relative_url }}). Linux stable packages are not available yet.
