# Organic discovery package

**Status:** local proposal only. Nothing has been submitted, published, or changed in GitHub repository settings. Product facts checked against the local product docs on 2026-12-16. Review before using any copy externally.

## GitHub About

**Proposed description:** Unofficial YouTube Music desktop player for Windows and Linux, with Lite mode and native media controls.

**Proposed topics:** `youtube-music`, `desktop-app`, `music-player`, `windows`, `linux`, `winui`, `avalonia`, `dotnet`.

Do not add `open-source` until an owner-selected license is present. Do not use `official`, `downloader`, `macos`, `android`, `arm`, or `offline` topics. Keep the social preview focused on YOMU's own UI and identity; avoid YouTube/Google artwork that could imply endorsement.

## Release copy improvements

Use the relevant channel label in each release title and first sentence. Keep Windows stable packages distinct from Windows/Linux nightly packages. Suggested reusable copy:

**Windows stable opening:**

> YOMU Player [version] for Windows 10 (1809+) and Windows 11, x64. This stable release includes an installer and portable ZIP. YOMU is an unofficial YouTube Music desktop client; Windows packages are currently unsigned and SmartScreen may warn on first run.

**Nightly opening:**

> YOMU Player nightly builds for Windows x64 and Linux x64. Nightly is a rolling prerelease and may have rough edges. Linux is available as a portable `.tar.gz` and requires system `libvlc.so.5`; Linux stable packages are not available yet.

For each release, add a short user-facing change list, supported OS and architecture, exact asset choices, SHA-256 values where provided, signing status, and known issues. Link to [Windows install](site-draft/windows-install.md), [Linux nightly install](site-draft/linux-nightly-install.md), and [troubleshooting](site-draft/troubleshooting.md). Avoid claims such as “fastest,” “lowest memory,” “secure,” or “private” without a current comparable measurement or audited basis.

## Directory listing readiness

### Reusable listing materials

- **Project name:** YOMU Player
- **Short description:** Unofficial YouTube Music desktop player for Windows and Linux.
- **Category:** Desktop music player / YouTube Music client
- **Platforms:** Windows 10 (1809+) and Windows 11, x64 (stable and nightly); Linux x64 (nightly only)
- **Primary source/download:** [GitHub repository](https://github.com/kabouls/YOMU-Player) and [GitHub Releases](https://github.com/kabouls/YOMU-Player/releases)
- **Support:** [GitHub Issues](https://github.com/kabouls/YOMU-Player/issues)
- **Limitations:** Unofficial; audio streaming only; no video or offline downloads; playback depends on YouTube and yt-dlp; Linux stable not yet available.
- **Screenshots:** Existing repository images can be reviewed for current UI before reuse: `docs/images/home.png` and `docs/images/lite.png`. Capture fresh screenshots before submission if UI has changed; do not include copyrighted music or personal account data.

### Submission gates

- **Blocked pending owner license choice:** directory submissions that require a license or label the project open source. There is no license decision in this package; do not choose or add one here.
- Confirm OAuth production/testing status and quota expectations, privacy/terms content, maintainer support contact, release provenance/checksum availability, and Windows signing disclosure before directory submission.
- Verify each directory still accepts this software category and permits an unofficial client that depends on YouTube/yt-dlp. Record the listing URL, submission date, owner, and update reminder if a submission is later approved.

## Measurement recommendations

After a site is selected and published, verify it with Search Console and record a monthly baseline of clicks, impressions, CTR, and average position by query/page. Also record organic landing sessions, outbound stable/nightly release clicks, GitHub Releases traffic, and release asset downloads by platform/channel. Review page performance against the previous 28 days and annotate release and content changes. Set numeric traffic/conversion goals only after a 90-day baseline. GitHub downloads are not installs or active users.

For current site copy, see [the static site draft](site-draft/README.md). Research assumptions and source guidance are in [SEO research](SEO_RESEARCH.md) and [GitHub strategy](GITHUB_STRATEGY.md).
