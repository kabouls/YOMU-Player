# YOMU Player brand positioning

**Research date:** 2026-12-16. Product claims below were checked against the local source tree and current `docs/product/` briefs, including `FEATURES.md` and `PLATFORM_SUPPORT.md`. Windows stable and nightly are available; Linux x64 nightly is live and Linux stable is planned.

## Product understanding

YOMU Player is an unofficial desktop YouTube Music client for Windows and Linux. Windows uses WinUI 3/.NET 8; Linux uses Avalonia 11/.NET 8. Both target x64, use LibVLC for audio playback, and do not embed the YouTube Music web page. Stream resolution uses yt-dlp. Windows stable and nightly channels are available; Linux x64 is available on nightly only, with Linux stable planned. Browse/search and playback can work without Google sign-in; Google OAuth enables account library functions such as Liked Music, playlists, playlist edits, and ratings.

The app combines browse/search, artist/album/playlist pages, queue and radio playback, lyrics, a compact Lite mode, OS media integration, local playback history, account library access, and in-app updates. Windows has stable and nightly installer/portable packages; Linux x64 has a nightly tarball, while Linux stable is planned. Linux support has additional system dependencies and environment caveats, and individual Linux features have differing verification status. Check current release assets and signing before launch communications.

## Positioning statement

**For desktop listeners who use YouTube Music, YOMU Player is an independent Windows and Linux client that brings browse, search, playback, and account-library workflows into a desktop app, with a compact Lite mode for listening while doing other things.**

### Short description

An unofficial YouTube Music desktop player for Windows and Linux, with account-library access, OS media integration, and a compact Lite mode. Windows stable/nightly; Linux x64 nightly.

### Message pillars

1. **A desktop app with OS integration.** Windows uses WinUI 3, Windows System Media Transport Controls (SMTC), taskbar thumbnail controls, and global hotkey hooks. Linux uses Avalonia and MPRIS. Linux portal global shortcuts are experimental and blocked by the current KDE portal backend; GNOME support is best-effort and not maintainer-verified. State specific integrations and their limits.
2. **Listen in a smaller window.** Lite mode replaces the main view with a compact playback surface, keeps playback going, and releases the full page. Its logical size is 420×360 pixels (scaled for display). Lite mode is implemented and verified on both platforms.
3. **Keep your YouTube Music library in reach.** Sign-in enables Liked Music, playlists, playlist creation/editing/deletion and track rating. Playlist and library operations use YouTube Data API; users grant YouTube scope.
4. **Discovery around the current listening session.** YOMU has anonymous Home/Explore/search and signed-in “For You” shelves. Be precise: this is not a personalized YouTube account Home feed. Current code combines artist-seeded recommendations, session history, and an optional genre/mood row; manual genre selection does not change account recommendations.
5. **Clear control over playback.** Queue, radio, autoplay, shuffle, repeat, lyrics, seek/volume, and playback history are available. Feature availability differs by platform and verification status; consult `FEATURES.md` before making feature-level claims. Lyrics availability depends on the service response.

## Audiences

- **Primary:** Windows YouTube Music listeners who want a separate desktop application and Windows playback controls.
- **High-intent secondary:** Linux x64 nightly users willing to use a prerelease tarball and meet its system requirements; and listeners seeking a compact/miniplayer workflow, a richer browse/search experience, or direct desktop access to their YTM library.
- **Community audience:** Open-source users who want to inspect how sign-in, storage, releases, and third-party dependencies work.

Do not target downloader, ad-blocker, offline music, or Premium-replacement intent: those are not verified YOMU capabilities and can mislead users.

## Differentiation

The defensible story is **a desktop non-webview client with Lite mode and connected account-library workflows**, with Windows stable/nightly and Linux x64 nightly availability. Linux remains nightly-only and has support caveats; do not imply parity or stable-channel maturity. “Native” and “lightweight” alone are weak differentiators: several competitors market native clients and low resource use. The product brief's historical memory observations (Chrome + YTM ≈960 MB/11 processes, YOMU ≈126 MB, Lite ≈26 MB) came from one maintainer-machine Task Manager observation and are not current comparative performance proof. Do not use them as a benchmark or universal/percentage claim.

## Claim guide

| Supported with accurate wording | Avoid unless independently verified and approved |
|---|---|
| “Unofficial YouTube Music desktop client for Windows and Linux” with channel qualification | “Official YouTube Music app,” or Google/YouTube endorsement; implying Linux stable is available |
| “WinUI 3 desktop app; no embedded web view” | “Uses no browser technology” (OAuth opens a browser; dependencies may use browser components elsewhere) |
| “Sign in to access Liked Music and playlists” | “Personalized YouTube Music Home recommendations” |
| “Lite mode keeps playback in a compact window” | “Every app feature is available in Lite mode” |
| “Windows media controls and taskbar thumbnail buttons”; “Linux MPRIS integration” with caveats | “Global shortcuts” as a blanket claim; Linux portal shortcuts are experimental and blocked on current KDE |
| “Audio quality choices: High, Balanced, Data saver” | Lossless/high-resolution audio; available stream formats are service-dependent |
| “Recently played history is stored locally” | Synced playback history or account history |
| “No YOMU backend; account/library requests go to Google/YouTube” based on current docs | “No data leaves your PC” (service requests do leave the PC; third-party tools contact YouTube) |
| “Installer/portable packages are supported by the release workflow” | Claiming current package availability, signing, or a smooth SmartScreen flow without checking the actual release |
| Historical memory figures as context only, explicitly labeled one-machine observations and not comparative performance proof | “Uses X% less RAM,” “lightest,” “fastest,” or guaranteed battery savings |

## Product facts and limits to keep visible

- Windows 10 build 17763 (1809) or later / Windows 11, x64, based on project target and release docs.
- OAuth sign-in opens the default browser with loopback + PKCE; password is not entered in YOMU. Refresh token/client config are protected by Windows DPAPI for the current user.
- OAuth is used for account/library operations. Home, Explore, search, and playback use unauthenticated InnerTube requests. Current “For You” is not the signed-in account’s personalized Home.
- Likes/dislikes update local state and attempt a YouTube Data API write; the app reports when YouTube sync fails. Dislikes are also used to filter upcoming recommendations/queue items. Do not promise every rating sync succeeds.
- Application data/logs/settings/history are local; docs state there is no backend or telemetry. Phrase privacy claims only after checking the current release build and any future telemetry.
- Audio is streamed, not downloaded for offline listening. yt-dlp is a runtime dependency/bundled dependency when present in package build.
- Linux runtime requires system `libvlc.so.5`; durable sign-in needs a Secret Service provider or uses the documented 0600-file fallback. Portal global shortcuts are blocked on current KDE; GNOME and other desktops are best-effort as documented in `PLATFORM_SUPPORT.md`.
- Linux stable, macOS, ARM, Android, and TV support are not available; Linux stable is planned. LAN PC-to-PC remote control is parked, and phone/TV companion apps are deferred.
- Distribution docs state release packages are unsigned until signing is configured; verify present signing status before public copy.
- Current channel and release details are documented in `PLATFORM_SUPPORT.md`; verify live release assets and signing before announcing availability or recent changes.

## Missing product information

Confirm before launch communications: OAuth consent status/eligibility and shared quota strategy; live release assets and signing; support promise; legal review of stream-resolution approach; final privacy policy/terms and license. Treat market demand, SEO assumptions, benchmarks, and launch readiness as open until measured or validated.

## Product evidence reviewed

- [Desktop project configuration](../../src/YomuPlayer.Desktop/YomuPlayer.Desktop.csproj), [main window and Lite mode](../../src/YomuPlayer.Desktop/MainWindow.xaml), [Lite mode behavior](../../src/YomuPlayer.Desktop/MainWindow.xaml.cs).
- [Home/discovery behavior](../../src/YomuPlayer.Desktop/HomePage.xaml.cs), [account/library page](../../src/YomuPlayer.Desktop/LibraryPage.xaml), [OAuth flow notes](../google-signin.md).
- [Playback controls](../../src/YomuPlayer.Desktop/PlayerBar.xaml), [player page](../../src/YomuPlayer.Desktop/PlayerPage.xaml), [release distribution notes](../distribution.md), and [remote playback status](../remote-playback.md).
- Product status references: [FEATURES.md](../product/FEATURES.md), [PLATFORM_SUPPORT.md](../product/PLATFORM_SUPPORT.md), and [MASTER_PRODUCT_BRIEF.md](../product/MASTER_PRODUCT_BRIEF.md), audited 2026-12-16.
