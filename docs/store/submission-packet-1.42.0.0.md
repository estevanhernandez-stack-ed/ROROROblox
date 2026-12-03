# Submission packet — v1.42.0.0

> **SHIPPED 2026-12-03, both channels** (section 8). Prepared 2026-12-01 on `docs/release-1.42` from
> source commit `aae426e` (main after #313, #314 and #315).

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

- **Store:** submission `1152921505702568375`, committed from the console at 20:37 CST 2026-12-01 (only the
  ten releaseNotes changed; the owner did Packages and the certification letter). In Certification with both
  1.42.0.0 packages about two minutes later. The owner reported it certified and publishing on the morning of
  2026-12-03. The public catalog still served 1.41 at 06:19 CST and served 1.42.0.0 for x64 and arm64 at
  06:25:40 CST (polled every 2 minutes), about 33.8 h from commit, the longest on record.
- **Tag:** `v1.42.0.0` on `670b8d3`, the merge of #316. `release.yml` run 46795360523 green; `ci.yml` run
  46794576342 green on `main` at the same commit.
- **GitHub release:** published as Latest 2026-12-03 12:26:24 UTC, titled "RoRoRo v1.42.0.0 — Live on the
  Microsoft Store", 13 assets, including `RORORO-Sideload-x64-1.42.0.0.msix` (112,630,979 bytes, SHA-256
  `d5d401e3c2d918b2142afc6079f376671ca6f5c3f5e14d69d1d3d5e4ae394a8a`, signer
  `8232F92D70CE24B9EF2CCEB4B458F8C26D94AB87`) and v1.41's `dev-cert.cer` (same thumbprint). The draft's body
  was empty; the notes are the release notes below their `---`.
- **#309 closed** with the release link.
- **Hosted privacy:** hub PR 626Labs-LLC.github.io#334 applies #327 (1.41) and #329 (1.42) together; it waits
  on the owner's merge, then the two deploy checks in its body.
- **v1.40's Store update button, first live chance:** the owner's PC was still on Store 1.41.0.0 when 1.42 went
  live. A relaunch of Store 1.41 at 06:28:23 CST, about 3 minutes after the catalog served 1.42, showed no
  button: the check ran and logged no failure, so `GetAppAndOptionalStorePackageUpdatesAsync` answered zero
  updates. Not yet split between the device's Store service lagging the catalog and the call answering nothing
  for this package; later relaunches and the 6-hour re-check decide it.
