# SEO research

**Research date:** 2026-12-16. No YOMU Search Console, Keyword Planner export, Google Trends export, or third-party keyword report was available. This document does not invent monthly volumes.

**Current guidance check:** 2026-12-16. Google Search Central currently recommends people-first useful content, clear page titles and page-specific descriptions, with wording that helps readers understand the page. Google does not guarantee rankings from these practices. GitHub describes repository topics as a way to classify projects for discovery. Sources: [Google SEO Starter Guide](https://developers.google.com/search/docs/fundamentals/seo-starter-guide), [Google people-first content guidance](https://developers.google.com/search/docs/fundamentals/creating-helpful-content), [GitHub topics documentation](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/customizing-your-repository/classifying-your-repository-with-topics).

## What search evidence says

**Verified user-language evidence:** Google's YouTube Music Help community includes a thread titled [“Downloading the app for PC”](https://support.google.com/youtubemusic/thread/42028420/downloading-the-app-for-pc?hl=en); a Reddit discussion is titled [“Looking for a sleek YT Music client for Windows”](https://www.reddit.com/r/YouTubeMusicClients/comments/1xf3lz9/looking_for_a_sleek_yt_music_client_for_windows/). These are verifiable examples of questions and user language, not a representative query dataset, search volume, or proof of demand magnitude. Search-result wording and community titles suggest phrases such as “YouTube Music desktop app” and “YouTube Music app for PC”; treat those as qualitative discovery signals, not observed query counts.

**Not verified:** Monthly searches, country split, CTR, keyword difficulty, purchase/download conversion, and relative search-volume rank among these terms. The current checkout has no Search Console evidence.

Google Search Console can report a verified site's impressions, clicks, CTR, and queries that surfaced its pages ([Google documentation](https://support.google.com/webmasters/answer/10268906)). Google Ads Keyword Planner provides average monthly searches based on selected location, date range, and Search Network settings; these are estimates for Google Ads planning, not YOMU traffic ([Google documentation](https://support.google.com/google-ads/answer/3022575)). Google Trends normalizes interest from 0–100 within the selected context; its values are relative, and low-volume terms may have insufficient data ([Google Trends data FAQ](https://support.google.com/trends/answer/4365533?hl=en)).

## Intent clusters — hypotheses to validate

| Priority | Query examples | Intent hypothesis | Content destination |
|---|---|---|---|
| High | YouTube Music desktop app; YouTube Music desktop client; YouTube Music player for PC | Find an installable desktop experience | Main landing/download page |
| High | YouTube Music app for Windows; YouTube Music app Windows 11; YouTube Music Windows 10 | Check Windows compatibility/download | Platform/install page |
| High | YTMDesktop alternative; Pear Desktop alternative; native YouTube Music player Windows | Compare current alternatives | Dated comparison page |
| Medium | YouTube Music mini player Windows; YouTube Music compact player; mini mode YouTube Music desktop | Find a compact playback workflow | Lite mode page and clip |
| Medium | YouTube Music media keys Windows; YouTube Music taskbar controls | Solve desktop control friction | Windows integration feature page |
| Medium | YouTube Music sign in desktop app; unofficial YouTube Music app safe | Understand trust/account setup | Sign-in, privacy and security FAQ |
| Low / avoid | YouTube Music downloader; ad-free YouTube Music client; offline YouTube Music PC | Likely expects unsupported download/ad-block/offline features | Do not target or imply capability |

## Page and snippet plan

1. Main page: “YOMU Player — unofficial YouTube Music desktop app for Windows and Linux.” Explain Windows stable vs Windows/Linux nightly, sign-in for account library, Lite mode, audio-only streaming, and official web/PWA as an option.
2. Windows install page: Windows 10 (1809+) / 11 x64, installer vs portable, unsigned status, SmartScreen and stable/nightly routes.
3. Linux nightly install page: Linux x64, nightly-only status, `.tar.gz`, required `libvlc.so.5`, package examples, cookie distinction, and nightly caveat.
4. Lite mode page: controls and behavior documented in product docs. Do not use a memory or speed promise.
5. Account/sign-in and limitations page: browser OAuth/PKCE and library scope; distinguish Linux-only cookie personalization from Google account sign-in. Describe uncertainty and no offline/video support.
6. Troubleshooting page: OAuth/testing-mode restrictions, shared Data API quota, cookie setup, yt-dlp/YouTube stream availability, Linux LibVLC, update channel and portable data.

## Research and measurement plan

- Set up Search Console and Bing Webmaster Tools for an approved owned domain; verify sitemap and indexing.
- After sufficient impressions accrue, export query/page/country/device data monthly. Mark GSC as first-party search performance (not total searches; some query data may be unavailable/anonymized).
- Use Google Trends to compare term variants with geography, search type, and date range written down. Treat it as relative interest and small samples as noisy.
- If the owner has Google Ads access, export Keyword Planner settings and estimates. Save location, language, network, date range, and extraction date; label these as estimates.
- Track landing page → release click separately from downloads. Raw GitHub asset downloads do not equal installs or active users.
- Prioritize queries with relevant impressions and weak CTR; improve snippets with exact OS/“unofficial” detail. Prioritize installation/FAQ pages when traffic does not convert.

## Search intent caveats

“Official YouTube Music app for PC” may be a user’s phrase, but YOMU must not present itself as official. Explain the official browser/PWA route and distinguish YOMU as an independent client. Avoid download/stream-ripping terminology and claims that may attract mismatched or policy-sensitive traffic.

## Measurable first-party plan

Once an owner-selected site is live and verified, save a baseline on the first day of each month: Search Console clicks, impressions, CTR, and average position by query/page; landing page organic sessions; outbound stable/nightly release clicks; GitHub Releases views and asset downloads by channel. Also record referral source and support themes. Compare each page with its prior 28-day period and a comparable prior period; annotate content/release changes. Initial targets are instrumentation and review completion, not arbitrary traffic growth: verify all key pages in Search Console, ensure every release CTA is tagged, and review the first 90 days before setting volume or conversion targets. Search Console query reports are partial and downloads do not equal installs.
