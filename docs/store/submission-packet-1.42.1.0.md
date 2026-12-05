# Submission packet — v1.42.1.0

> **SHIPPED 2026-12-05, both channels** (section 8). Prepared 2026-12-03 on `docs/release-1.42.1`.
> Source: this branch, which is
> `21e2dd3` (main after #318) plus five translated strings the UI verifier sent back (fr, pl and pt-BR
> resx, `910f8d4`). The packages are built from the branch, not from `21e2dd3`. A hotfix: one fix and
> one changed row state on top of v1.42.0.0, which went live the same morning.

## Open items for Este, before anything is submitted

1. ~~Approve the copy.~~ **Approved 2026-12-03, about 18:30 CST.** `whats-new-1.42.1.0.md` (seven
   blocks) and the release notes' short list.
   The first bullet says the check "showed the wrong account's name". It does not say a launch signed
   in as another account, because that was never shown.
2. ~~The Store-write word.~~ **Given 2026-12-03:** written from the console about 18:30 CST, the
   owner's two Partner Center pages after that, committed on his word about 19:10 CST.

Already covered by "ship" on 2026-12-03: merging #319, the version stamp, the tag and the builds.

## 1. Version

`1.42.1.0`. A patch bump: a fix to which launches may reuse a background
Roblox client, and a row state for an account Roblox keeps refusing. Fourth component 0.
`finalize-store-build.ps1 -Version 1.42.1.0` stamps the csproj and the manifest.

## 2. Listing

### The three-surface audit

Read against the 1.42.1 release notes on 2026-12-03:

- **Short description:** unchanged. "Several saved accounts side by side, one click each" is still
  what the app does.
- **Long description:** unchanged. "Launch any of them with one click" stays: a held launch is the
  one case where the click answers with a line instead of a game, and it is named in What's new and
  in the known issues. No new host and no data claim moved, so the privacy paragraph stands.
- **Product features (20/20):** unchanged. "Live status for every account" covers the new "Sign in
  again" word; the fix is a fix, not a feature claim.
- **Hub page (`docs/index.md`):** unchanged, same reasons.

Outcome: **listing audited, unchanged.** No image changes (variant B experiment runs to 2027-02-20).

## 3. What's new in this version

`whats-new-1.42.1.0.md`. English 925 characters; translations 990 (pt-BR) to 1,083 (fr). Every block
is under the 1,500 cap. The six `listing-copy-<lang>.md` sheets carry the same blocks (synced by
script 2026-12-03), and `scripts/export-listing-translations.py` points at 1.42.1.0.

## 4. Notes for certification

`reviewer-letter-1.42.1.0.md` / `.paste.txt`. It names the three read-only native imports in
`Core/Diagnostics/ProcessParent.cs` and says `OpenProcess` appears twice, instead of claiming zero
(section 7).

## 5. Age rating, privacy, screenshots

Age rating unchanged. Screenshots unchanged (experiment). Privacy policy: `docs/PRIVACY.md` has no
change since `v1.42.0.0`, so there is nothing to hand to the hosted privacy page. The 1.41 and 1.42
handoffs still wait on hub PR 626Labs-LLC.github.io#334.

## 7. Verification

- **Section 3 of the letter, measured on `21e2dd3` and again on the branch at `cf07f52` against
  `v1.42.0.0`, 2026-12-03, with the same result both times** (the branch differs from `21e2dd3` in
  five resx values and nothing else under `src`):
  - `git diff --stat v1.42.0.0..21e2dd3 -- src/ROROROblox.App/Package.appxmanifest`: empty.
  - `git diff --stat v1.42.0.0..21e2dd3 -- '*.proto' '*NativeMethods.txt'`: empty.
  - Added lines under `src/ROROROblox.App` and `src/ROROROblox.Core` (tests excluded) matching
    `SendInput|keybd_event|mouse_event|SetWindowsHookEx|SendMessage|PostMessage|WriteProcessMemory|OpenProcess|DllImport|LibraryImport`:
    **5**, all in `Core/Diagnostics/ProcessParent.cs`: three `DllImport` lines (kernel32
    `OpenProcess`, kernel32 `CloseHandle`, ntdll `NtQueryInformationProcess`), the `OpenProcess`
    declaration, and one `OpenProcess` call with `PROCESS_QUERY_LIMITED_INFORMATION` (0x1000). The
    same access was already used by `Core/Diagnostics/ProcessCommandLine.cs` at the v1.42.0.0 tag.
  - Added http(s) addresses in the same scope: none.
  - Added lines matching `Registry\.|RegistryKey|CreateSubKey|SetValue\(`: none.
  - Shipped source: 18 files, +466 / -16. Four new strings (`Shell_Status_SignInAgain`,
    `Shell_Health_SignInAgain`, `RobloxLine_HandoffRefused`, `RobloxLine_HandoffRefused_Named`) in
    English and six cultures.
  - `git diff --stat v1.42.0.0..21e2dd3 -- docs/PRIVACY.md docs/index.md`: empty.
- **UI translation verifier (the four new strings):** 24 of 24 approved at `910f8d4`, after fixes to
  pt-BR, fr and pl (`763e913` records the re-run).
- **Listing verifier (What's new, six languages).** Cloud server, fed
  `listing-translations-1.42.1-delta.json` at `cf07f52`, one language per call: 6 of 6 judged, no cap
  violation. All six came back "revise", and every finding in all six is the same one: Rule 3 asks
  for a quoted UI label in English. Ten findings, two labels: the new row word
  (`Shell_Health_SignInAgain`: Se reconnecter, Neu anmelden, Войти заново, Entrar de novo, Zaloguj
  się ponownie, Inicia sesión de nuevo) and the tray item (`Tray_Quit`: Quitter, Beenden, Выйти,
  Sair, Zakończ, Salir). Each block quotes its own culture's label, read from the resx on this branch
  on 2026-12-03, and the app's UI is localized, so the finding is the rubric assuming an English UI,
  the class the owner has overruled since v1.36. No other issue in any language. A second pass sliced
  by field skipped all six pairs as already judged, so this is one review shape, not two.
- **Dev-build pass, real accounts, 2026-12-03 12:36 to 12:41 CST:** a launch by an account that did
  not own the background client was held, the line named the owner, and no ticket was requested; the
  owner's launch was adopted and joined as itself; the other account then opened in a fresh client.
- **What the fix is known to prevent.** Roblox's human check drawn under another account's name
  (seen three times on 2026-12-03, two captured; in both cases with log data the name was the `was`
  value on RoRoRo's stamp line). Not shown: a wrong sign-in, or that the wrong name is why the check
  loops on a PC (`docs/decisions.md`, three 2026-12-03 entries).
- **Plugin catalog drift check:** clean (5 entries).
- **Full suite on this branch:** 4,441 unit + 27 harness pass (Debug, 2026-12-03 16:11 CST, on the version stamp; the
  running dev build holds `bin/Release`).
- **Packages, built 2026-12-03** from `cf07f52` plus the version stamp, in a separate worktree (the
  dev build was running from this tree's `bin/Release`), with
  `finalize-store-build.ps1 -Version 1.42.1.0` (x64, then `-Architecture arm64`) and
  `build-msix.ps1 -Sideload`. Identity read back from each package's AppxManifest:
  `626LabsLLC.RoRoRoBlox` 1.42.1.0, PublisherDisplayName 626Labs LLC.
  - `dist/RORORO-Store-x64-1.42.1.0.msix`, 112,615,912 bytes,
    SHA-256 `6ef4faf976e80b63c6be8ca6cac89eb1e36d9a5efb347a65e9a566abbd165c0e`
  - `dist/RORORO-Store-arm64-1.42.1.0.msix`, 106,125,546 bytes,
    SHA-256 `5b5bf5ebcbe195a3114868baeb3557cb113e36b9cca906b336905a6a22b75d17`
  - `dist/RORORO-Sideload-x64-1.42.1.0.msix`, 112,638,544 bytes,
    SHA-256 `87b4a2f5ea93593f800d31eafb638761f06af7428dde35c314233a5e4018b439`, signed by
    `8232F92D70CE24B9EF2CCEB4B458F8C26D94AB87`, the same thumbprint as `dev-cert.pfx`. Attach
    v1.42.0.0's `dev-cert.cer` (the repo-root one is the stray).
  Nothing submitted.

## 8. Shipped

- **Store:** submission `1152921505702589859`. Written from the console about 18:30 CST 2026-12-03
  (apply, captions and verify green; only the ten releaseNotes changed), the owner did Packages and
  the certification letter, and it was committed on his word about 19:10 CST after a green verify.
  Read as certified at 15:57 CST 2026-12-04 (status `Release`, `targetPublishMode` `Manual`), under
  21 h from commit; the moment it certified was not read. Publishing was manual. The public catalog
  served 1.42.1.0 for x64 and arm64 at the 02:46:34 CST poll on 2026-12-05 (one poll every five
  minutes), about 31.6 h from commit, at least 10.8 h of it certified and waiting on the publish step.
- **Tag:** `v1.42.1.0` on `1f9e807`, the merge of #319. `release.yml` run 47217265564 green;
  `ci.yml` run 47216120356 green on `main` at the same commit.
- **GitHub release:** published as Latest 2026-12-05 12:57:49 UTC (06:57 CST), titled "RoRoRo
  v1.42.1.0 — Live on the Microsoft Store", 13 assets, including `RORORO-Sideload-x64-1.42.1.0.msix`
  (112,638,544 bytes, SHA-256 `87b4a2f5ea93593f800d31eafb638761f06af7428dde35c314233a5e4018b439`,
  signer `8232F92D70CE24B9EF2CCEB4B458F8C26D94AB87`) and v1.42.0.0's `dev-cert.cer` (same thumbprint).
  The draft's body was empty; the notes are the release notes below their `---`. It followed the
  catalog by 4 h 11 min: the release was staged as a draft at about 02:55 CST and published on the
  owner's word.
- **Added to the GitHub notes after the Store copy was locked:** the known issue that Roblox's tray
  client restarts itself on a timer, after which a launch is held with no account named. Found the
  evening of 2026-12-03, after the commit to certification, so the Store's What's new does not carry it.
- **What follows:** PR #321 (`fix/tray-swap`, 1.42.2) replaces the hold with a fresh tray client. The
  notes' steps for an account Roblox keeps checking are the 2026-12-03 version (sign in again first);
  the page rewritten from the 2026-12-04 measurements (stop launching, pass the check on the phone,
  wait if the phone refuses) is on `docs/human-check-help`, not merged at ship.
