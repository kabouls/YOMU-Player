# UI/UX and Lite mode positioning

**Status:** local marketing draft; not approved or published. Product facts below use
the `linux-port` product documentation read 2026-12-16. The source audit and recorded UI
changes are complete; runtime visual, accessibility, broader responsive-behavior, and
performance verification remain pending. Future claims about those areas remain gated.

## Current copy usable now

YOMU is an independent desktop YouTube Music client for Windows and Linux. Its Lite mode
switches to a compact playback view, releases the full page and associated caches, and keeps
playback running. Lite mode is listed as **Implemented & verified** for both platforms.

Suggested short copy:

> Keep YouTube Music playing in YOMU’s compact Lite mode. It releases the full page while
> playback continues.

Platform qualification for availability copy: Windows stable and nightly; Linux x64 nightly
only (Linux stable is planned). Do not imply the same UI or feature parity on both systems.
“Compact” describes the documented Lite mode; avoid size or memory claims in public copy
unless quoting a fresh, documented measurement with its method and scope.

## Search and listing phrasing

These are descriptive wording proposals, not claims about search volume or ranking.

- **Title:** YOMU Player — YouTube Music Desktop App for Windows and Linux
- **Description:** An independent YouTube Music desktop client. Use Lite mode to keep
  playback going in a compact view that releases the full page. Windows stable and nightly;
  Linux x64 nightly.
- **GitHub/listing description:** Unofficial YouTube Music desktop player for Windows and
  Linux, with compact Lite mode.
- **Natural search phrases:** YouTube Music desktop app; YouTube Music desktop client;
  YouTube Music player for Windows; YouTube Music app for Linux; YouTube Music mini player;
  YouTube Music compact player.

Use “unofficial” or “independent” where needed to avoid implying Google endorsement. Linux
phrasing should retain the nightly/x64 qualification near download or availability claims.
Do not target “official app,” downloader, offline player, or ad-free client intent.

## Gated proposals for after Technical verification

Do not use these as current product claims. Replace brackets only with Technical’s documented
results and approval of the tested build/platform scope. Context-menu icons and the track-card
hover/focus play affordance exist in source, but are not publishable visual selling claims
until the relevant runtime visual, accessibility, and platform checks are complete. The Linux
build passed with 0 errors and 6 warnings; Windows has not been built or runtime-verified in
this audit. Linux availability remains x64 nightly only.

| Proposed claim | Copy after gate | Evidence required to graduate |
|---|---|---|
| More polished/minimal UI | “A cleaner, more focused way to play YouTube Music on desktop.” | Technical confirms the shipped UI changes; dated screenshots or a screen recording of the released Windows and Linux builds; claim must describe what those visuals actually show. |
| Snappier interaction | “A more responsive desktop listening experience.” | Reproducible timing or interaction measurements on named builds and platforms, with workload, device/OS, method, sample count and results recorded; Technical confirms the result supports the wording. No subjective “snappy” assertion from design intent alone. |
| Lower memory while listening in Lite mode | “Lite mode used **[X MB]** in **[defined measurement]**.” | Current, repeatable benchmark against a named build and platform; specify metric (for example, working set/private bytes), playback state, track, wait period, device/OS, repetitions and measurement tool. Technical documents the method and result. No comparative or universal claim unless the comparison is controlled and documented too. |
| Lite-mode savings versus full view | “Lite mode reduced **[metric]** by **[X% / X MB]** in **[test setup]**.” | Paired full-view/Lite runs on the same build, platform, machine and playback state; identical wait/measurement procedure and repeated runs; disclose metric and setup. Technical publishes the measured values and calculation. |

The product brief’s under-200-MB full-load target and “substantially lower” Lite target are
aspirations, not results. The older one-machine Task Manager observation is explicitly not a
current comparable benchmark. Neither supports a present-tense performance promise or
percentage claim.

## Source rows and exact limitations

Primary source: `docs/product/FEATURES.md` on `linux-port`, UX & platform shells row **“Lite
mini-player (page/caches released, playback continues)”** — platform **B**, status
**Implemented & verified**. The same table marks context-menu icons and the track-card
hover/focus play affordance (120 ms opacity fade) **Implemented, not fully verified**.
Supporting source: `docs/product/USER_EXPERIENCE.md`, Lite mode entry: 420×360 logical-pixel
mini-player (both platforms), page/caches released, playback controls and queue context.
`docs/product/PLATFORM_SUPPORT.md` lists Lite mode for Windows and Linux; Linux release
availability is nightly only, x64.

Positioning limits from `docs/product/MASTER_PRODUCT_BRIEF.md`: YOMU is an
independent desktop client; historical RAM figures are not current/comparable or predictive;
the full-load and lower-Lite memory targets are goals, not benchmarks. `USER_EXPERIENCE.md`
describes “Snappy or nothing” as a design principle and records no other numeric performance
claims. It is not a measured responsiveness result.

This draft does not establish visual polish, minimalism, animations, perceived speed, reduced
RAM in a current build, low-memory superiority, or cross-platform UI parity. The source audit
and changes are recorded, but runtime visual and accessibility checks, broader responsive
behavior checks, and performance verification remain pending. Context-menu and track-card
hover/focus changes are present in source, but are not established visual selling points until
appropriate verification is complete. The prior memory sample table was withdrawn because its
raw snapshots and process attribution could not be recovered; there is no valid full-use or
playback measurement, nor a paired Lite-mode measurement. The under-200-MB full-mode and
lighter-Lite targets remain aspirations.
