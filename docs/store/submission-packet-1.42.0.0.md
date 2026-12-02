# Submission packet — v1.42.0.0

> **PREPARED 2026-12-01 on `docs/release-1.42`, NOT SUBMITTED.** Source commit `aae426e` (main after
> #313, #314 and #315). Nothing is built, tagged or written to the Store yet.

## Open items for Este, before anything is submitted

1. ~~Live pass of the tray handoff adoption.~~ **Passed 2026-12-01 17:23 CST** on the `aae426e`
   build: ELeonDog's relaunch "goes to Roblox tray client pid 90016; adopting", launcher pid 45980
   exited after 5 s, "adopted Roblox tray client pid 90016, which now runs the game", presence InGame
   at 17:23:57. The release notes' first new known issue now reads "seen adopted once, on one PC."
2. ~~Approve the copy.~~ **Approved by Este 2026-12-01 14:54 CST** (`whats-new-1.42.0.0.md`, seven
   blocks, and the release notes' short list).
3. ~~The update-day known issue.~~ **Confirmed 2026-12-01:** Este did not watch the notice on
   2026-11-30, so "no run of the notice was recorded that day" stands as written.
4. **The Store-write word** for `/store-api` (plan, apply, captions, verify), then your two Partner
   Center pages, then the word for commit.

## 1. Version

`1.42.0.0`. Minor bump: a user-visible behaviour change (launches after a closed game) plus the
backoff. Fourth component 0. `finalize-store-build.ps1 -Version 1.42.0.0` stamps the csproj and the
manifest.

## 2. Listing

### The three-surface audit

Read against the 1.42 release notes on 2026-12-01:

- **Short description:** unchanged. It claims multi-instance and the vault; nothing in 1.42 moves
  either.
- **Long description:** unchanged. The privacy paragraph names Status.io and the switch without a
  cadence, so the slower read does not make it wrong. No new host, so no new sentence.
- **Product features (20/20):** unchanged. "Live status for every account" stays true: a refused
  account was already shown as limited; it is now asked less often. The tray fix is a fix, not a
  feature claim.
- **Hub page (`docs/index.md`):** unchanged, same reasons.

Outcome: **listing audited, unchanged.** No image changes (variant B experiment runs to 2027-02-20).

## 3. What's new in this version

`whats-new-1.42.0.0.md`. English 1,121 characters; translations 1,171 (ru) to 1,372 (fr). Every
block is under the 1,500 cap. `scripts/export-listing-translations.py` now points at 1.42.0.0.

## 4. Notes for certification

`reviewer-letter-1.42.0.0.md` / `.paste.txt`. New since v1.41's letter: it names the five read-only
native imports and two registry reads instead of claiming zero (section 7).

## 5. Age rating, privacy, screenshots

Age rating unchanged. Screenshots unchanged (experiment). Privacy policy: `docs/PRIVACY.md` changed
one row (Status.io cadence) in `1b15096`, already on main, so the Store's privacy URL is current.

### Text for the hosted privacy page (#300)

`hub-privacy-1.42.0.0.md`. It amends one clause of the 1.41 handoff, whose hub issue (#327) is still
open, so the two apply together.

## 7. Verification

- **Section 3 of the letter, measured on `aae426e` against `v1.41.0.0`, 2026-12-01:**
  - `git diff --stat v1.41.0.0..aae426e -- src/ROROROblox.App/Package.appxmanifest`: empty.
  - `git diff --stat v1.41.0.0..aae426e -- '*.proto' '*NativeMethods.txt'`: empty.
  - Added lines under `src/ROROROblox.App` and `src/ROROROblox.Core` (tests excluded) matching
    `SendInput|keybd_event|mouse_event|SetWindowsHookEx|SendMessage|PostMessage|WriteProcessMemory|OpenProcess|DllImport|LibraryImport`:
    **5**, all `DllImport` in `Core/Diagnostics/TrayHandoff.cs`: `OpenFileMapping`, `MapViewOfFile`,
    `UnmapViewOfFile`, `CloseHandle` (kernel32), `IsWindow` (user32). The section is opened with
    `FileMapRead` only.
  - Added http(s) addresses in the same scope: none.
  - Added lines matching `Registry\.|RegistryKey|CreateSubKey|SetValue\(`: 2, both `OpenSubKey` reads
    of the `roblox-player` handler (HKCU Classes, then HKCR). No write.
  - Shipped source: 24 files, +1,355 / -63.
- **Listing verifier.** The local server ingested the delta and judged 0 of 6 (budget, then
  "complete" with nothing judged), the same failure as 1.41. The cloud server, fed the raw file at
  `1113629`, judged the sheets' **1.41** text: the export and the console read What's new from each
  `listing-copy-<lang>.md`, not from `whats-new-<version>.md`, and the sheets had not been synced (the
  1.41 trap, `44e9769`). Synced in `25ca61d`. Cloud run on `25ca61d`, both shapes, 6 of 6 judged:
  fr approve; de, ru, pt-br, pl, es revise, and every finding in all six is the same one: Rule 3 asks
  for the tray item "Quit" in English. The app's tray menu is localized (`Tray_Quit`: Beenden,
  Quitter, Выйти, Sair, Zakończ, Salir, read from the resx on 2026-12-01), and each block quotes its
  own culture's label, so the finding is the rubric assuming an English UI, the class the owner has
  overruled since v1.36. No other issue in any language. The paragraph is v1.41's, unchanged.
- **Full suite on this branch:** 4,411 unit + 27 harness pass (Debug, 2026-12-01; the running dev
  build holds `bin\Release`).
- **Packages, built 2026-12-01** from `aae426e` plus the version stamp, with
  `finalize-store-build.ps1 -Version 1.42.0.0` (x64, then `-Architecture arm64`) and
  `build-msix.ps1 -Sideload`. Identity read back from each package's AppxManifest:
  `626LabsLLC.RoRoRoBlox` 1.42.0.0, PublisherDisplayName 626Labs LLC.
  - `dist/RORORO-Store-x64-1.42.0.0.msix`, 112,608,321 bytes,
    SHA-256 `15d32593599708fe0690152ef9f867be5e61389ed3f2c18a582349373113e726`
  - `dist/RORORO-Store-arm64-1.42.0.0.msix`, 106,113,073 bytes,
    SHA-256 `a1ffd208ca97640570a9fc9ea2636e6f8f57234babeb744c10b67e6058ddf8b0`
  - `dist/RORORO-Sideload-x64-1.42.0.0.msix`, 112,630,979 bytes,
    SHA-256 `d5d401e3c2d918b2142afc6079f376671ca6f5c3f5e14d69d1d3d5e4ae394a8a`, signed by
    `8232F92D70CE24B9EF2CCEB4B458F8C26D94AB87`, the same thumbprint as `dev-cert.pfx`. Attach v1.41's
    `dev-cert.cer` (the repo-root one is the stray).
  Plugin catalog drift check: clean (5 entries). Nothing submitted.
- **Live adoption check:** passed 2026-12-01 17:23 CST (open item 1 has the log lines).

## 8. Shipped

Not yet.
