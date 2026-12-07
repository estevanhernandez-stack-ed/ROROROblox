# Submission packet — v1.42.2.0

> **SHIPPED 2026-12-06, both channels** (section 8). Merged, stamped and built 2026-12-05.
> Source: main at `929341e`, which is the
> merge of #324 (these docs) on top of `50c9b9c`, the merge of #321 (`fix/tray-swap`), plus the
> version stamp in this commit. One change on top of v1.42.1.0, which went live on both channels the
> same morning: a launch that 1.42.1 held is given a fresh Roblox tray client instead.

## Open items for Este, before anything is submitted

1. ~~Approve the copy.~~ **Approved 2026-12-05, 10:13 CST** ("all reads well").
   `whats-new-1.42.2.0.md` (seven blocks) and the release notes' short list.
   The first bullet is "Changed", not "Fixed": the hold was 1.42.1's fix and did what it said. The
   third bullet says the hold is still there when the fresh helper cannot be set up.
2. ~~Merge PR #321, then this branch's PR.~~ **Merged 2026-12-05, about 10:20 CST,** in that order
   on the owner's word ("merge 321 then 324, then we ship"): `50c9b9c`, then `929341e`.
3. ~~The ship word.~~ **Given in the same sentence.** It is read as it was for 1.42.1: the version
   stamp, the tag and the builds. It is not read as the Store-write word.
4. ~~The Store-write word.~~ **Given 2026-12-05:** written from the console, the owner's two Partner
   Center pages after that, and committed from the console at 11:46:37 CST once he named the commit.

Owed live, and not blocking by the owner's earlier ruling for 1.41 (update day) or by tests (the
other two): two launches racing for one tray client; a swap that fails and falls back; a Roblox
update day. ~~The packaged build is the one to do before the GitHub release is published.~~ **Done 2026-12-06**
(section 8): one non-owner launch on the Store build, and the release notes' item rewritten with
what happened.

## 1. Version

`1.42.2.0`. A patch bump: one behaviour change in the launch path, no new text, no new setting.
Fourth component 0. `finalize-store-build.ps1 -Version 1.42.2.0` stamped the csproj and the manifest
on 2026-12-05; the manifest's only change is the Version attribute.

## 2. Listing

### The three-surface audit

Read against the 1.42.2 release notes on 2026-12-05:

- **Short description:** unchanged. "Several saved accounts side by side, one click each" is what
  the app does, and 1.42.2 removes the one case (the hold) where a click answered with a line.
- **Long description:** unchanged. No feature added or removed, no host, no data claim moved, so
  the privacy paragraph stands.
- **Product features (20/20):** unchanged. The change is to how a launch gets through, not a
  feature claim.
- **Hub page (`docs/index.md`):** unchanged, same reasons.

Outcome: **listing audited, unchanged.** No image changes (variant B experiment runs to 2027-02-20).

## 3. What's new in this version

`whats-new-1.42.2.0.md`. English 899 characters; translations 1,003 (ru) to 1,093 (fr). Every block
is under the 1,500 cap and every line is 64 characters or fewer. The quit and nothing-else
paragraphs are v1.42.1's, lifted by script. The six `listing-copy-<lang>.md` sheets carry the same
blocks (synced by script 2026-12-05), and `scripts/export-listing-translations.py` points at
1.42.2.0.

## 4. Notes for certification

`reviewer-letter-1.42.2.0.md` / `.paste.txt`. It names the one new process start
(`RobloxPlayerBeta.exe --launch-to-tray`, path read from the running Roblox process) and the one new
file read (the Username field of Roblox's `appStorage.json`). Its "how to see it" steps use three
accounts; the letter's header says why the v1.42.1.0 letter's two would not have shown the hold.

## 5. Age rating, privacy, screenshots

Age rating unchanged. Screenshots unchanged (experiment). Privacy policy: `docs/PRIVACY.md` has no
change since `v1.42.1.0`, so there is nothing to hand to the hosted privacy page. The 1.41 and 1.42
handoffs still wait on hub PR 626Labs-LLC.github.io#334.

## 7. Verification

- **Section 3 of the letter, measured on `4a97b66` against `v1.42.1.0`, 2026-12-05:**
  - `git diff --stat v1.42.1.0..4a97b66 -- src/ROROROblox.App/Package.appxmanifest '*.proto'
    '*NativeMethods.txt' docs/PRIVACY.md docs/index.md`: empty.
  - `git diff --stat v1.42.1.0..4a97b66 -- '*.resx' docs/store/translations`: empty. No new or
    changed string, so there is no UI translation delta and no UI verifier run this release.
  - Added lines under `src/ROROROblox.App` and `src/ROROROblox.Core` (tests excluded) matching
    `SendInput|keybd_event|mouse_event|SetWindowsHookEx|SendMessage|PostMessage|WriteProcessMemory|OpenProcess|DllImport|LibraryImport`:
    **0**.
  - Added http(s) addresses in the same scope: none.
  - Added lines matching `Registry\.|RegistryKey|CreateSubKey|SetValue\(`: none.
  - Added lines matching
    `Process\.Start|ProcessStartInfo|\.Kill\(|TerminateProcess|File\.Write|FileMode\.(Create|Append|OpenOrCreate)|FileAccess\.(Write|ReadWrite)`:
    **2**, both in `Core/Diagnostics/TraySwapper.cs` (`StartTrayClient`): the `ProcessStartInfo` and
    the `Process.Start`. No added kill and no added file write. The one added file open is
    `AppStorageDefender.ReadUsername` (`FileMode.Open`, `FileAccess.Read`).
  - Shipped source: 4 files, +401 / -19 (`TraySwapper.cs` new, `MainViewModel.cs`,
    `AppStorageDefender.cs`, `App.xaml.cs`).
- **Listing verifier (What's new, six languages).** Cloud server, fed
  `listing-translations-1.42.2-delta.json` at `f5a9b05`, one language per call, 2026-12-05: 6 of 6
  judged, no cap violation. All six came back "revise" with one finding each, and it is the same
  finding in all six: Rule 3 asks for the tray item's label in English (`Tray_Quit`: Quitter,
  Beenden, Выйти, Sair, Zakończ, Salir). Each block quotes its own culture's shipped label, the
  app's UI is localized, and the sentence is v1.42.1's unchanged, so this is the rubric assuming
  an English UI, the class the owner has overruled since v1.36. **No finding in any of the three
  new bullets, in any language.** A second pass sliced by field was not run: for one field it
  judges the same six pairs.
- **Real use, dev build of `fix/tray-swap`, owner's PC, read from RoRoRo's log on 2026-12-05:** six
  launches got a fresh tray client between 2026-12-03 23:10 and 2026-12-05 09:18, across five
  accounts. All six: Roblox's record named the fresh client 3.7 to 4.2 s after the launch line, and
  the launch was adopted 9.4 to 10.3 s after it (an ordinary handoff: 5.5 to 6.1 s). One owner-path
  adoption, no held launch, no failed swap in that span. None of these was staged.
- **Not seen live:** two launches racing for one tray client; a swap that fails; the packaged
  build; a Roblox update day. The first two have tests (`TraySwapLaunchTests` 15, `TraySwapperTests`
  10); each guard was watched red first (`docs/decisions.md`, 2026-12-03).
- **One human check on a swapped launch,** 2026-12-04 15:58. The name it showed was not recorded
  (`docs/investigations/2026-12-04-human-check-ledger.md`).
- **Plugin catalog drift check:** clean (5 entries), run 2026-12-05 10:23 CST.
- **Full suite:** 4,470 unit + 27 harness pass on the docs branch (Debug, 2026-12-05 10:04 CST; the
  running dev build holds `bin/Release`), and CI was green on PR #321 and PR #324 (x64, arm64,
  guards).
- **Full suite on the stamped tree:** 4,470 unit + 27 harness pass (Debug, 2026-12-05 10:30 CST; 15 + 1 skipped by design). No `LibraryPulseRenderTests` failure on this run.
- **An intermittent failure in the suite, not from this branch, cause not established.** Three full
  runs the same morning (09:29, 09:34, 09:46 CST) each failed one or two tests in
  `LibraryPulseRenderTests`, different ones each time, all among the six that show a real window:
  the Library page held fewer items than its fixture seeded, or none. Three later full runs passed
  (two with temporary diagnostics in, one on the committed tree), as did the rendering tests alone,
  three times. This branch changes no source, and free memory was lower on the last green run than
  on the red ones. What a probe did measure: in those six tests the off-screen window is the active
  window of its thread with the Library's search box focused, and that box filters the list as it
  is typed in. In the probed run the machine's foreground window was another program. Whether
  keystrokes on the PC can reach that box is the lead, and it is not shown. The third failure was
  at 09:48:11, a minute in which the owner was typing in the editor the run was started from.
- **Packages, built 2026-12-05 10:22 to 10:25 CST** from main at `929341e` plus the version stamp, in
  a separate worktree (the dev build was running from the main tree's `bin/Release`), with
  `finalize-store-build.ps1 -Version 1.42.2.0` (x64, then `-Architecture arm64`) and
  `build-msix.ps1 -Sideload`. Identity read back from each package's AppxManifest:
  `626LabsLLC.RoRoRoBlox` 1.42.2.0, PublisherDisplayName 626Labs LLC, architecture as named.
  - `dist/RORORO-Store-x64-1.42.2.0.msix`, 112,627,524 bytes,
    SHA-256 `8ec640d9adc07c9db15cea930e196375b9c9a48755d743d68244952e9300cf8f`
  - `dist/RORORO-Store-arm64-1.42.2.0.msix`, 106,142,087 bytes,
    SHA-256 `e2f6c9655635a53476a8fa25bbf86567c933a0a7ae67bef41b562c7144390e1f`
  - `dist/RORORO-Sideload-x64-1.42.2.0.msix`, 112,650,136 bytes,
    SHA-256 `8756842d6d21c520d9ef05209dd5ddaaae107c8e974050215b4a2656daa64194`, signed by
    `8232F92D70CE24B9EF2CCEB4B458F8C26D94AB87`, the same thumbprint as `dev-cert.pfx`. Attach
    v1.42.1.0's `dev-cert.cer` (the repo-root one is the stray).
  Both Store packages are unsigned, as Partner Center expects. Nothing submitted.

## 8. Shipped

- **Store:** submission `1152921505702609118`, committed from the console at 11:46:37 CST
  2026-12-05 on the owner's word, in certification by 11:49. The public catalog served 1.42.2.0 for
  x64 and arm64 when read at about 20:10 CST on 2026-12-06. Its availability record was last modified
  at 18:06:09 CST, about 30.3 h from commit. No poll ran this time, so when it certified and when
  the catalog first served it are not known closer than that.
- **Tag:** `v1.42.2.0` on `f6ee454`, the merge of #325 (the version stamp). `release.yml` run
  47543876307 green; `ci.yml` run 47543120147 green on `main` at the same commit. The Store packages
  were built from `929341e` plus the stamp, which is why the Store build reports `1.42.2.0+929341e`.
- **The packaged check, 2026-12-06, Store build on the owner's PC,** launches asked for through the
  plugin host on his word ("choose any of them"):
  - 21:50:21, no game running: all four idle tray clients ended, an ordinary launch. With nothing
    else up there is no swap to run.
  - A second account launched and stopped, leaving a tray client its game owned, one game still up.
  - 21:52:16.239, a third account, the non-owner: the recorded tray client kept, Roblox's record
    naming the fresh client at 21:52:19.975 (3.7 s), the old one ended, adoption at 21:52:25.361
    (9.1 s). A capture of the window showed the game and no human check.
  - 21:53:21, the next launch: ordinary, and it reached the game.
  One swap. The direct download has not been run.
- **GitHub release:** published as Latest 2026-12-07 04:02:42 UTC (2026-12-06 22:02 CST), titled
  "RoRoRo v1.42.2.0 — Live on the Microsoft Store", 13 assets, including
  `RORORO-Sideload-x64-1.42.2.0.msix` (112,650,136 bytes, SHA-256
  `8756842d6d21c520d9ef05209dd5ddaaae107c8e974050215b4a2656daa64194`, signer
  `8232F92D70CE24B9EF2CCEB4B458F8C26D94AB87`) and v1.42.1.0's `dev-cert.cer`. The body is the release
  notes below their `---`. `releases/latest/download/RORORO-win-Setup.exe` answered 200 and
  `releases.win.json` named 1.42.2 right after. It followed the catalog's availability change by
  3 h 56 min, held for the packaged check and published on the owner's word.
- **Added to the GitHub notes after the Store copy was locked,** approved by the owner 2026-12-06:
  the Store-build result in place of "measured on a development build", and a new known issue. The
  Store update that installed 1.42.2 landed with four games open; Windows restarted RoRoRo, the
  unattended start (#255) ended the one windowless Roblox client through `StopWindowless`, which
  reads no tray record, and RoRoRo then logged the #309 stale-record warning. No launch was tried
  while it stood; closing the four games cleared it. `docs/decisions.md`, 2026-12-06.
- **What follows:** the fix for that restart path is the first 1.43 item. 1.43 also carries Turkish
  and Indonesian (PRs #328 to #330) and the History fixes (#331, #332), all merged 2026-12-06.
