# Marketing roadmap

**Horizon:** 90 days after product owner validates product and launch readiness. No public communication is part of this document.

## Phase 0 — establish current truth (week 1)

- Use `docs/product/FEATURES.md` and `PLATFORM_SUPPORT.md` as the current product source of truth. Confirm live release assets, installed builds, signing, and release notes before launch communication.
- Keep channel claims accurate: Windows stable and nightly; Linux x64 nightly only; Linux stable planned. Treat Linux as prerelease and preserve per-feature verification and desktop-environment caveats.
- Lite mode is 420×360 logical pixels. Do not repeat the stale 420×228 figure.
- Confirm OAuth app verification/testing status, shared Data API quota, signing, support owner, privacy/terms status, license, known limitations and legal review.
- Deliver approved claims matrix and current stable feature list.

**Gate:** no launch copy or performance advertising until product facts and distribution status are signed off.

## Phase 1 — remove install uncertainty (weeks 2–3)

- Prepare install, sign-in, privacy, account-library and troubleshooting pages.
- Clearly distinguish Windows stable/nightly from Linux x64 nightly (Linux stable is planned); confirm current installer, portable/tarball behavior, checksums and signing status for each channel/platform.
- Record screen captures for normal browse/playback and actual Lite mode.
- Add GitHub issue templates and a known-issues path.

**Signals:** release-page engagement, sign-in failures, playback dependency errors, repeated support questions.

## Phase 2 — capture qualified search intent (weeks 4–6)

- Publish an owned page targeting observed category and platform queries, clearly labeling YOMU unofficial and identifying channel availability. Treat SEO and market demand as hypotheses until first-party data exists.
- Create specific Lite mode, Windows controls, and Linux nightly requirements/support pages. Avoid suggesting Linux stable or feature parity.
- Set up Search Console/Bing Webmaster Tools; record a baseline and retain query exports.
- Do not set search-volume or traffic-growth targets until first-party data exists.

**Signals:** relevant query impressions, CTR, organic visits to install docs, stable-release clickthrough.

## Phase 3 — build credible community reach (weeks 7–10)

- Publish a dated comparison of the official PWA, YTMDesktop, Pear, ytm-rs, ByTune, and SimpMusic after checking current releases.
- Share an honest demo in relevant communities with developer disclosure and local moderation rules followed.
- Evaluate Winget submission and a small number of maintained directories after release provenance and cadence gates.
- Ask early adopters about the most valuable workflow and the biggest setup obstacle.

**Signals:** qualified referral visits, issue quality, repeat installation help needs, early contributions.

## Phase 4 — improve activation and retention (weeks 11–13)

- Review Search Console query/page performance and improve the pages with impressions but weak CTR or visits but few release clicks.
- Fix onboarding/docs friction before adding more promotional channels.
- Recheck competitor changes and current claims.
- Decide next channel investment based on successful installs and support burden, not raw exposure.

**Signals:** release CTA conversion, reported successful playback after install, support tickets per download cohort, update adoption, voluntary repeat-use feedback.

## Measurement principles

- Organic search queries from Search Console are observed first-party performance data, not total market demand.
- Keyword Planner values are estimates with explicit geography/network/date settings.
- Google Trends is relative interest, not absolute search volume.
- Release downloads do not equal installs or active users.
- Historical product memory figures are one-machine observations, not comparative performance proof. Any future memory comparison must control build, OS, device, playback state, wait time and metric; share the method and date.
