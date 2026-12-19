# UI/UX follow-up review — 2026-12-16

## Verdict

The follow-up resolves the earlier Linux icon-mapping concern: Copy link and Open in browser
now use distinct glyphs, Go to artist has an action-specific glyph, and disabled sign-in actions
use playlist/like/dislike symbols. `Icons.Get` reuses parsed geometries through its locked cache,
so these mappings use existing cached paths without adding a font or asset. The menu work is
source-reviewed, but runtime visual and accessibility checks remain open. This is still a
partial UI/UX delivery, not evidence that the broader responsive/minimalist audit or memory
goals are complete.

## Findings

- **Verification wording:** `FEATURES.md`, `USER_EXPERIENCE.md`, and `CHANGELOG_INTERNAL.md`
  correctly leave context-menu visual verification pending. The UX audit says the 120 ms
  hover/focus affordance was source/build checked, not visually or screen-reader verified;
  reduced-motion behavior is also unverified. This is appropriately qualified. Keep keyboard,
  screen-reader, contrast/theme, scaling, and rendering checks as release follow-ups.
- **Windows docs:** The Linux UX audit explicitly says the Windows nightly checkout has no
  `docs/product/` tree and calls for a Windows feature row and changelog/audit record when
  integrating the Windows changes. That gap is clear and is not claimed fixed. The Linux
  changelog's cross-platform summary does not itself satisfy the Windows branch documentation
  requirement.
- **Memory record:** The UX note withdraws the unrecoverable `/proc` sample as a result, explains
  the arithmetic conflict with the former prose averages, and does not treat recalculated values
  as a valid benchmark. Marketing likewise calls historical observations non-comparable and
  does not claim the 200 MB goal was met. No valid full-use measurement or paired Lite savings
  evidence is present; the original under-200 MB full-use target and measured Lite savings remain
  unresolved.
- **Build warnings:** The changelog records the Linux command, SDK/configuration, success, and
  six warnings, so the result is not presented as a clean build or visual verification. However,
  it directs readers to warning codes in `USER_EXPERIENCE.md`, where no warning codes appear.
  Add the codes (or remove that pointer) and avoid calling them “existing” unless that disposition
  is substantiated.
- **Marketing draft:** Claims remain gated on shipped evidence and there is no claim that 200 MB
  was achieved. Two status sentences are stale: the header says the technical UI audit is
  pending, and the final section says it is still pending, while the product docs now contain a
  dated source audit. Update these to say the source audit is recorded and runtime visual,
  accessibility, broader responsive, and performance verification remain pending. Keep the
  draft unpublished until its stated evidence gates are met.

## Readiness

Ready for continued technical integration as a **partial, source/build-checked change**, with
the documentation corrections above. Not ready to mark the overall UI/UX request complete,
claim visual/accessibility verification, claim Windows docs are complete, publish the gated
marketing proposals, or close either memory goal. No source, product, or marketing files were
changed in this review.
