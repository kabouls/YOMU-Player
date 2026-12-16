---
title: "YOMU Player Troubleshooting — Sign-In, Playback, and Updates"
description: "Troubleshoot YOMU Player Google sign-in, YouTube Music cookies, stream playback, Linux LibVLC requirements, and release channels."
permalink: /troubleshooting.html
layout: default
---

# YOMU Player troubleshooting

## Google sign-in does not complete

- Confirm the browser flow completed and returned to YOMU.
- If the OAuth application is in testing mode, only configured test users can sign in; refresh tokens expire after seven days.
- If YouTube access was not granted, revoke YOMU's access in your Google account permissions and sign in again, accepting the requested YouTube permission.
- The configured YouTube Data API project has quota limits. If quota is exhausted, wait for quota availability or try later.

See [account and limitations]({{ '/account-and-limitations.html' | relative_url }}). Do not post tokens, cookies, email addresses, or private URLs in an issue.

## Linux Home shelves are missing

Linux YouTube Music Home shelves require a connected YouTube Music cookie for personalization. Google OAuth sign-in for playlists and Liked Music is a separate feature and does not replace this cookie. Search, Explore, and separate “Because you liked X” or “From your session” shelves have their own availability. Cookie personalization is implemented but not fully verified end to end.

## Playback fails or a track will not start

YOMU resolves audio streams through yt-dlp and plays them through LibVLC. Stream availability depends on YouTube and yt-dlp and can change. Try another track and check for a newer release if a service change has interrupted playback.

On Linux, confirm the system provides `libvlc.so.5`. Distribution examples: `vlc-libs` on Fedora/Bazzite and `libvlc5` on Debian/Ubuntu. Use the [Linux nightly installation guide]({{ '/linux-nightly-install.html' | relative_url }}).

## Which release should I install?

Windows stable is available from [latest releases](https://github.com/kabouls/YOMU-Player/releases/latest). Windows and Linux nightly builds are on the [nightly release page](https://github.com/kabouls/YOMU-Player/releases/tag/nightly); nightly is a rolling prerelease. Linux stable packages are not available yet. Follow the platform guide: [Windows]({{ '/windows-install.html' | relative_url }}) or [Linux]({{ '/linux-nightly-install.html' | relative_url }}).

## Report a problem

Open an [issue](https://github.com/kabouls/YOMU-Player/issues) with the app version, operating system, release channel, and steps to reproduce. Remove credentials, cookies, personal information, and private URLs from logs or screenshots.
