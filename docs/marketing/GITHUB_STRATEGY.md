# GitHub discoverability strategy

**Scope:** local recommendations and copy package only. No repository settings were changed. Product review based on the local source tree and product docs, 2026-12-16.

## Objective

Help a high-intent visitor quickly understand that YOMU is an unofficial YouTube Music desktop app, whether their Windows or Linux system is supported, what sign-in does, which channel to install, and where to get help. Search intent labels below are hypotheses until first-party query data exists.

## Repository presentation

- Proposed About description: “Unofficial YouTube Music desktop player for Windows and Linux, with Lite mode and native media controls.” Both OSes have shipped packages, though Linux is nightly-only. Keep “unofficial” explicit.
- Proposed topics: `youtube-music`, `desktop-app`, `music-player`, `windows`, `linux`, `winui`, `avalonia`, `dotnet`. Use `open-source` only after a license is selected and present. Avoid `official` and `downloader`.
- Social preview: recognizable YOMU identity, app screenshot, Windows and Lite mode labels. Avoid Google/YouTube branding that implies endorsement.
- Keep stable release as the Windows stable path and identify Linux nightly as a rolling prerelease. Do not label nightly as stable or show a Linux stable download.
- Release assets should include version, supported OS/architecture, installer/portable choice, notes, SHA-256, and signing status. Keep update source and source tag easy to verify.

## Trust and install journey

- State that browsing/search/playback are independent of account library sign-in where supported; explain sign-in grants YouTube account scope for library/rating actions.
- Explain account token storage and no-backend architecture in privacy language that matches current docs.
- Explain audio stream resolution requires yt-dlp and depends on YouTube behavior; avoid implying offline downloads.
- Make Windows build requirements and SmartScreen/signing state visible before download.
- Provide “known issues” and troubleshooting steps for OAuth, YouTube Data API quota, stream resolution, and updates.
- Keep one source of truth for stable/nightly manifests and package checksums.

## Community practices

- Add issue templates that request app version, Windows build, installed/portable channel, sanitized logs and reproduction steps. Warn against posting tokens, email addresses, or private URLs.
- Add a support/contributing guide and select a source license before promoting contributions. `docs/distribution.md` explicitly says the repository currently has no LICENSE file.
- Publish user-centered release notes with known issues. Do not treat the current bundled changelog as a complete internal product history: it has older entries than tag `v1.3.1`.
- Review issue response time, duplicate reports, contributor onboarding, and repeated installation failures monthly.

## Metrics

Track repository unique visitors, release page visits, asset downloads, referral source, issue response time, repeat issue themes, and first-time contributions. GitHub download totals are not installs or active users. A voluntary post-install survey is an option only after privacy review.

## Work order

1. Confirm license, security reporting channel, support contact, release signing, OAuth availability and quota limits.
2. Improve release notes and asset labels; keep Windows stable and Windows/Linux nightly clearly separated.
3. Add issue templates and support docs, including a warning to remove credentials and personal data from reports.
4. Publish the prepared landing content only after choosing a domain/hosting route and completing content/legal review.
5. Check repository Insights visitors, Releases traffic, and release asset downloads monthly; record date/channel, and do not treat downloads as installs.

## Current guidance references

- Google recommends useful, people-first content, clear descriptive titles, and succinct page-specific descriptions; search terms belong where they help users understand pages, not as repeated lists. See [SEO Starter Guide](https://developers.google.com/search/docs/fundamentals/seo-starter-guide) and [people-first content guidance](https://developers.google.com/search/docs/fundamentals/creating-helpful-content).
- GitHub says README files should explain why a project is useful and how to use it, and repository topics help people discover projects by subject. See [About README files](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/customizing-your-repository/about-readmes) and [classifying with topics](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/customizing-your-repository/classifying-your-repository-with-topics).
- These are presentation recommendations, not ranking guarantees. A domain, analytics setup, and Search Console data have not been selected or configured.
