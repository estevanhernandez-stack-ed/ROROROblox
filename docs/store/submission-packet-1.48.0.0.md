# Submission packet — v1.48.0.0

> **SHIPPED 2027-01-01: Store live (published on certification) and GitHub Latest.** Submission
> 1152921505702918439. Source: `main` at `b3026686` (PRs #404 to #409) on top of v1.47.0.0.

## The owner's word

"Take it all" (2027-01-01) covered the release up to the Store commit: the What's new, the notes and
letter (#408), the stamp (#409), the lanes, the tag and the draft. The session stopped before the Store.
"are we over explaining" led to the shorter letter; "yes swap it in and run the store steps" covered the
letter, `apply`, the packages, the Partner Center paste and the commit, with the publish mode named
(Immediate). "yes" covered GitHub Latest and the records.

## 1. Version

`1.48.0.0`. A minor on 1.47.0.0: new links on two pages. Stamped by `finalize-store-build.ps1 -StampOnly`
(#409). The plugin catalog drift check passed (6 of 6).

## 2. Listing

Audited against the 1.48 notes: short description, long description and the 20 features unchanged. The
submission writes What's new on the 12 listings and nothing else. No image change (experiment to
2027-02-20). `docs/PRIVACY.md` gained one sentence on the browser links; the hosted page is hub issue #400.

## 3. What's new

`whats-new-1.48.0.0.md`, one bullet (the About links). The Plugins link (#360) is left out by the listing
house rule (no plugin marketplace in a public field). Verifier: 8 of 8 languages, every finding Rule 3 on
shipped UI names, overruled (reasons on #408).

## 4. Notes for certification

`reviewer-letter-1.48.0.0.paste.txt`, 2,670 characters. #360 breaks the old letters' "no discovery
surface" line, so the letter names the link as that change in five lines, with no plugin named. The first
draft (3,774 characters) named the three input-sending plugins and carried a FIX and a TEXT bullet; it was
cut on the owner's "are we over explaining". Section 3 measured against `v1.47.0.0`: manifest, `.proto` and
both `NativeMethods.txt` unchanged; input, native, registry and file-write greps 0; the only web addresses
are the four links. Fallback if certification objects: hide the Plugins link on the packaged build.

## 5. Smoke

**`smoke-gate.ps1 -Version 1.48.0.0 -Release -Rehearsal`: GATE: pass.** Record: `dist/smoke/1.48.0.0/smoke-gate.json`.

| Package | Lane | Result |
|---|---|---|
| `RORORO-Store-x64-1.48.0.0.msix` (sha256 `c5d3449b…`) | runner, installed (`smoke-lane.yml` run 53214524279, on `b3026686`) | 38 checks passed |
| `RORORO-Store-arm64-1.48.0.0.msix` (sha256 `1862d981…`) | runner, installed, native arm64 | 38 checks passed |
| `RORORO-Sideload-x64-1.48.0.0.msix` (sha256 `15724832e018…`, signer `8232F92D…`) | unpacked on this PC | 27 passed, 1 not run (installed package, by design) |
| same | installed in Windows Sandbox | 18 passed, 3 not run (by design) |
| same | rehearsal: the 1.44 human check | 3 of 3 readings |
| `RORORO-win-Setup.exe` (sha256 `f5adcb8e…`, signature Valid) | Setup lane in Windows Sandbox | 12 passed, 5 not run |

Dev build on a test data folder: the three About links were clicked and opened in Chrome. **Not started by
any lane:** the Store edition's Plugins link (it shows only in a packaged build; `PluginsViewModelMarketplaceTests`
pins when it shows), a Setup-installed version updating to this one, and a real Roblox event.

## Submission

- **Tag** `v1.48.0.0` on `b3026686`. `release.yml` run 53217352432 drafted the release; the sideload msix and
  1.47's `dev-cert.cer` (thumbprint matches the signer) were attached before un-draft.
- **Console:** `apps/rororo-live/config.toml` on `chore/rororo-live-1.48`, `ref = "b3026686"`. Plan: 12
  `releaseNotes` fields, nothing else.
- **`ship.py --yes`** created submission 1152921505702918439, uploaded both Store packages and verified.
- **Reviewer letter** saved on the Additional Testing Info page from Chrome; the box held 1.47's letter
  (3,769 characters). After a reload its SHA-256 matched the paste file.
- **Committed** 2027-01-01 at 17:57 CST (`--commit-only --notes-done`). The smoke gate matched both Store
  packages by hash; release log: `"smokeGate": "pass", "problems": [], "waiver": null`. Publish mode Immediate.

## Shipped

- **Store live:** the submission read `Published` by 19:22 CST (about 1 h 25 min after the commit).
- **GitHub Latest:** `--draft=false --latest` at 19:23 CST. `verify-published.ps1`: 7 of 7 (catalog x64
  and arm64, Latest v1.48.0.0, 9 of 9 release files, the feed expects 1.48.0 Full, the Setup link, the
  privacy page).
- **Records:** this packet, `CLAUDE.md`, `docs/feature-ledger.md`, `docs/decisions.md`. Console:
  `chore/rororo-live-1.48`. Hub: issue #400 for the privacy sentence.
