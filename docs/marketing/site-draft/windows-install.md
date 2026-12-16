---
title: "YOMU Player for Windows — Download and Install"
description: "Install the unofficial YOMU Player YouTube Music desktop app on Windows 10 (1809+) or Windows 11 x64. Choose the stable installer or portable ZIP."
permalink: /windows-install.html
layout: default
---

# Install YOMU Player on Windows

YOMU Player is an unofficial YouTube Music desktop app for Windows. Windows x64 packages are available in stable and nightly channels.

## Requirements and channel choice

- Windows 10 version 1809 or later, or Windows 11; x64.
- **Stable:** start with [latest stable releases](https://github.com/kabouls/YOMU-Player/releases/latest).
- **Nightly:** use the [rolling nightly release](https://github.com/kabouls/YOMU-Player/releases/tag/nightly) to try prerelease builds. Nightly may have rough edges and uses a separate app-data folder.

Release assets include an installer and a portable ZIP. Check the release page for the current version and asset names.

## Installer

1. Download the `YOMU-Player-Setup` asset from the chosen release.
2. Run it and select an install folder and optional shortcuts.
3. Launch YOMU Player from the installed shortcut or Start menu.

The installer is per-user and does not require administrator access. Windows releases are currently unsigned, so SmartScreen may show a warning on first run. Confirm that you downloaded the file from the YOMU Player GitHub release page.

## Portable ZIP

1. Download the `YOMU-Player-Portable` ZIP from the chosen release.
2. Extract it to a writable folder.
3. Run `YomuPlayer.exe`.

When writable, a portable build stores app data in a `data` folder beside the executable. Keep that folder with the app if you want to preserve its local data.

## After installation

You can browse and play without Google account sign-in. Sign in through the app to access account library actions such as Liked Music, playlists, and ratings. See [account and sign-in details]({{ '/account-and-limitations.html' | relative_url }}).

For setup problems, see [troubleshooting]({{ '/troubleshooting.html' | relative_url }}). YOMU streams audio and does not offer video playback or offline downloads.
