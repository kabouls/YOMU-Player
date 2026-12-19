# Distribution strategy

**Status:** planning only; no listings, posts, or submissions made. Current channels are Windows stable and nightly, plus Linux x64 nightly; Linux stable is planned. Launch recommendations depend on confirmation of OAuth status, release integrity, legal review, license, and signing. Linux remains prerelease and has runtime/desktop support caveats.

## Channel order

| Priority | Channel | Purpose | Gate |
|---|---|---|---|
| 1 | GitHub Releases | Canonical source and changelog | Versioned stable packages, checksum, clear signing status, tested install/update path |
| 2 | Owned landing/download page | Search discovery and clear onboarding | Accurate requirements, account/privacy FAQ, support link, stable download CTA |
| 3 | Windows package manager (Winget first; assess Scoop) | Searchable and repeatable Windows install/update | Stable cadence, maintainable manifest, installer/update interaction validated, source identity clear |
| 4 | Relevant open-source software directories | Alternative discovery | License set, active listing owner, metadata and links maintained |
| 5 | Communities and creator demos | Feedback and qualified reach | Community rules checked, developer affiliation disclosed, stable build and support capacity |
| 6 | Linux-specific documentation and discovery | Help Linux x64 nightly users understand requirements and prerelease status | Linux stable not available; document system `libvlc.so.5`, Secret Service/fallback, and desktop-environment limitations accurately |

Avoid mass-download portals until provenance, signing/checksum, and impersonation monitoring are in place. Do not frame community posting as unsolicited repeated promotion.

## Readiness checklist

- Verify release contains expected OAuth client and yt-dlp dependencies; clean-profile sign-in and playback tested.
- Confirm arbitrary-account OAuth availability, YouTube Data API quota plan and support implications. `docs/distribution.md` warns all users share the configured project's quota.
- Verify install, portable data behavior, update and uninstall on supported Windows builds; verify Linux nightly tarball requirements and update flow on supported x64 environments without implying broad desktop validation.
- Resolve signing plan or clearly explain SmartScreen warnings if packages remain unsigned.
- Publish final privacy/terms; current files are templates, not completed public policies.
- Confirm license and redistribution permissions, including yt-dlp packaging.
- Create current screenshots and short screen capture; do not use copyrighted music without permission.
- Publish known limitations: unofficial client, service dependencies, no offline downloads, no Android/TV companion apps or LAN remote control, account Home personalization limit, Linux nightly-only status, and Linux system/desktop caveats.

## Launch sequence

**Prepare:** finish readiness checks, a clear landing page, platform/channel-specific docs, versioned release assets/checksums, and a 60–90 second demo (search → play → OS media controls → Lite mode → sign-in/library). Label Windows stable/nightly and Linux x64 nightly clearly; Linux stable remains planned.

**Soft launch:** invite a small group to test setup, sign-in, playback and update flow. Gather feedback voluntarily; do not add telemetry without review. Fix critical failures and make common support answers visible.

**Public launch:** coordinate release, website and one-time community announcement. Answer platform-specific questions honestly: mention the official browser/PWA as an option, explain YOMU’s distinct app workflow, and distinguish Windows stable/nightly from Linux x64 nightly. State affiliation clearly and link to canonical releases.

**Maintain:** verify all listing links monthly; refresh screenshots after meaningful UI changes; keep current stable/nightly links and known issues. Review conversion and support cost before expanding directories or creator outreach.

## Launch metrics

Use landing-page search impressions/clicks, release CTA clicks, platform-specific release asset downloads, install issue rate from support contacts, successful sign-in/playback feedback, 7/30-day voluntary return signal, community support load and update adoption. Keep visits, downloads, installs, and active users as separate measures. Existing memory figures are historical observations, not comparative performance proof; collect controlled measurements before using performance claims.
