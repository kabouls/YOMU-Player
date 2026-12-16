---
title: "YOMU Player Sign-In, Account Features, and Limitations"
description: "Learn what Google sign-in enables in YOMU Player, how Linux cookie personalization differs, and which YouTube Music features are not provided."
permalink: /account-and-limitations.html
layout: default
---

# Account, sign-in, and limitations

YOMU Player can be used for browsing and playback without Google account sign-in. Sign-in is for account library actions: Liked Music, playlists, and ratings.

## Google account sign-in

Sign-in opens your default browser and uses OAuth with PKCE. YOMU does not ask you to enter your Google password in the app. Account requests use Google and YouTube services; availability can be affected by OAuth configuration or YouTube Data API quota. If the OAuth app is in testing mode, only configured test users may sign in and refresh tokens expire after seven days.

Rating changes may fail to sync to YouTube while a local rating remains saved. See [troubleshooting]({{ '/troubleshooting.html' | relative_url }}) for common sign-in and quota issues.

## Linux Home personalization cookie

Linux can use a user-provided YouTube Music cookie for personalized InnerTube Home shelves. This is an optional cookie-based path and is separate from Google OAuth sign-in. It is implemented but not fully verified end to end. Windows shows its YouTube Music Home shelves without a cookie gate. “Because you liked X” and “From your session” shelves are separate recommendation sources.

Treat browser cookies as credentials. Do not share them in support requests or screenshots. For Linux setup and playback dependencies, see [Linux installation]({{ '/linux-nightly-install.html' | relative_url }}).

## Product limits

- YOMU is an unofficial independent client and is not affiliated with YouTube or Google.
- It streams audio and does not provide video playback or offline downloads.
- Playback availability depends on YouTube and yt-dlp behavior.
- Linux currently has nightly packages only; stable Linux packages are planned.
- Linux global shortcuts through the XDG desktop portal are experimental and currently blocked by a KDE portal backend limitation.
- There are no macOS, ARM, phone, or TV builds. LAN remote control is not available.

For downloads, choose [Windows installation]({{ '/windows-install.html' | relative_url }}) or [Linux nightly installation]({{ '/linux-nightly-install.html' | relative_url }}). For issues, read [troubleshooting]({{ '/troubleshooting.html' | relative_url }}).
