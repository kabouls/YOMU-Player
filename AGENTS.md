# AGENTS.md — How agents work in this repo

This file is the operating contract for every AI/human contributor working on YOMU Player.
It exists so specialist agents (engineering, marketing, review) can work in parallel without
contradicting each other or the codebase.

## Shared instructions (canonical)

- **Project identity:** YOMU Player is an independent desktop YouTube Music client.
- **Before substantial work, read** `docs/product/MASTER_PRODUCT_BRIEF.md` and the relevant
  docs in `docs/product/`. **The actual local source code is the authority** for implemented
  features; the public GitHub repo/README may be outdated — never treat them as truth over
  the local tree.
- **Feature accuracy:** always distinguish *Implemented and verified* / *Implemented, not
  fully verified* (sub-status used in FEATURES.md) / *Experimental* / *Planned* /
  *Deprecated or removed*. Never invent functionality, platform support, performance
  benchmarks, or compatibility claims.
- **Collaboration:** share knowledge through files in `docs/`; do not rely on conversation
  history as the only source of project knowledge. Preserve other agents' work; avoid
  overwriting documents without reviewing their existing contents.
- **Safety:** never expose credentials or secrets; never discard user changes; never
  publish, push, or release without explicit approval; request approval before destructive
  operations.

## Roles

| Role | Owns | May edit freely | Must not |
|---|---|---|---|
| **Technical Product Owner (Ember)** — source of truth for product facts | Code, builds, CI/release engineering, `docs/product/*`; audits the local tree as features land and updates product docs in the same session | `src/`, `linux/`, `.github/workflows/`, `docs/product/`, this file | Marketing copy in `docs/marketing/` (propose via review notes instead) |
| **Marketing agents** | Positioning, GitHub page, announcements, growth experiments | `docs/marketing/*`, README copy proposals, social assets in `docs/images/` | Application source code (unless explicitly authorized), workflows, or feature claims that contradict `docs/product/FEATURES.md` |
| **Reviewer (any agent, rotating)** | Accuracy + strategy checks | `docs/reviews/*` | Silently rewriting another role's docs — log findings in reviews instead |

## Golden rules

1. **`docs/product/FEATURES.md` is the single source of truth for what the product does.**
   Every marketing claim must trace to a row there with status *Shipped*. Parked or partial
   features (LAN remote control, phone app, portal global shortcuts) must never be announced
   as available. When in doubt, ask the technical agent or check the code — do not guess.
2. **Docs drift is a bug.** Any code change that adds/removes/changes user-visible behavior
   must update `FEATURES.md` and `CHANGELOG_INTERNAL.md` in the same commit (or a follow-up
   commit in the same PR/branch session).
3. **Branches:** `main` = stable channel source of truth. `nightly` = nightly channel
   (workflow + Windows app). `linux-port` = Linux/Avalonia development; the nightly workflow
   checks it out for Linux builds. Feature work lands on the relevant dev branch first.
4. **Commits are split for cherry-pickability:** shared Core/Desktop changes first, Avalonia
   (Linux UI) mirror second, packaging/workflow third. Keep messages imperative and specific.
5. **Pushing requires explicit user approval.** Local commits are free; `git push` is not.
   Checkpoint naming convention: `checkpoint-before-<purpose>`.
6. **Secrets never enter git:** `google-client.json`, OAuth tokens, SAPISID cookies, API keys.
   Tokens live in the freedesktop Secret Service (fallback: 0600 files in the data dir).
   Backups redact secrets by design — keep it that way.
7. **Verify before claiming:** builds must pass (`dotnet build YomuPlayer.Linux.sln`), and
   behavior claims in docs must match a test, a harness run, or a live check. Benchmark
   numbers (e.g. memory) must state how they were measured.
8. **Cross-agent handoffs** go in `docs/reviews/` (append dated notes). The user orchestrates;
   agents don't DM each other.

## Repo map (abbreviated, see TECHNICAL_OVERVIEW.md)

- `src/YomuPlayer.Core/` — playback, InnerTube, queue, parsers (shared Win/Linux)
- `src/YomuPlayer.Audio.Vlc/` — LibVLC backend
- `src/YomuPlayer.Avalonia/` — Linux app (Avalonia 11)
- `src/YomuPlayer.Desktop/` — Windows app (WinUI 3)
- `linux/build.sh`, `tools/build-channel.ps1` — packaging
- `.github/workflows/` — `linux.yml` (CI), `nightly.yml`, `stable.yml`
- `docs/product/` — product truth · `docs/marketing/` — growth · `docs/reviews/` — cross-agent notes

## Environment notes for agents on this machine

- .NET SDK 8 is at `~/.dotnet` (not on PATH): export `PATH` + `DOTNET_ROOT` before building.
- `gh` CLI is at `~/.local/bin/gh` (user-local binary; Bazzite is atomic — no `dnf install`).
- GUI launches from agent shells need `DISPLAY=:0 XAUTHORITY=/run/user/1000/xauth_TyfwRK`
  (or a Wayland display env). Headless harnesses live in `/tmp/opencode/` (ephemeral).
- D-Bus work: the daemon validates messages strictly — see TECHNICAL_OVERVIEW before touching
  `DbusWire.cs`/`MprisService.cs`. Never reintroduce Tmds.DBus.Protocol writes for MPRIS.
