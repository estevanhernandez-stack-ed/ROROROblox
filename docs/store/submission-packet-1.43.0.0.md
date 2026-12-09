# Submission packet — v1.43.0.0

> **SHIPPED 2026-12-08 on both channels (section 8).** What follows was written before the
> submission and is kept as the record of that state.
>
> **STAMPED AND BUILT 2026-12-07, NOT SHIPPED.** Source: main at `41d44e1` (the merge of the
> release docs, PR #336; its `src/` is the tree of `a2a1c88`, the merge of PR #335), stamped
> 1.43.0.0 on `chore/release-1.43`. Three packages built (section 7). No tag, no Store write.
> Contents since v1.42.2.0, which
> went live on both channels on 2026-12-06: the interface in Turkish and Indonesian (PRs #328 to
> #330), three History and launch fixes (#331, #332, #335), and the startup clean-up fix (#334).

## Open items for Este, before anything is submitted

1. **Approve the copy. APPROVED by Este, 2026-12-07** ("copy approved"), as committed at `d6c556d`.
   `whats-new-1.43.0.0.md` (nine blocks, the first release with Turkish and
   Indonesian ones) and the release notes' short list. Two wording calls in it: the wrong-name and
   Store-update bullets both say "could", because each was seen on one PC on one evening. A change
   to any block after this reopens the approval for that block, and the verifier for that language.
2. **The "Error Code: 403" known issue.** The release notes tell people to rename a file in
   Roblox's own folder (`RobloxCookies.dat`). That cleared it once, on one PC, on 2026-12-07. It is
   worded as exactly that. Keep, soften or cut. Not answered separately: the copy approval above
   was given with this item in the release notes as worded, so it stays in as written unless Este
   says otherwise before the GitHub release is published.
3. **Listing images for Turkish and Indonesian.** The variant B product page experiment runs to
   2027-02-20, and the standing rule is that no submission changes the existing listings' logo or
   screenshots until then. The two new listings have no images on the Store yet. Frames exist
   (`docs/store/screenshots/tr/` and `docs/store/screenshots/id/`, PR #329, frames 06 to 09 in both
   languages). Not known: whether
   Partner Center accepts a new listing language with no screenshots, whether adding screenshots to
   a new language counts as a change to the experiment, and whether the listing console can create
   a listing language through the API at all. The careful route is text-only listings for both and
   a look at the Partner Center page before anything is written.
   **ANSWERED 2026-12-07: full listings with ten screenshots each, created through the API.** The
   owner first said text-only; Microsoft requires a description and at least one screenshot per
   listing, so that route does not exist. His ruling on the two that do: "We need to go ahead and
   do the screenshots." The API created both languages, the ten existing listings' images were
   not written, and nothing flagged the new ones (`docs/decisions.md`, 2026-12-08).
4. **The merge word** for this branch's PR (given 2026-12-07, PR #336 merged as `41d44e1`), then
   **the ship word** (given the same day for the version stamp and the builds: "go ahead, stamp and
   build"). Still Este's: the merge of the stamp, the tag, **the Store-write word**, and the commit
   by name from the console. As on every release.
5. **Optional:** the published v1.42.2.0 GitHub release body still says the account whose game left
   the background client launches straight into it. The repo copy carries a "Found after shipping"
   banner; the published body does not.

Owed live, and stated in the release notes: a real Store update landing with games open on the
fixed build; "Clear strays" with games open; two launches racing for one tray client; a fresh
client that fails; a Roblox update day (since v1.41). The packaged build is the one to run before
the GitHub release is published, as for 1.42.2.

## 1. Version

`1.43.0.0`. A minor bump: two interface languages are a user-visible feature, and the manifest
changes. Fourth component 0. Stamped 2026-12-07 by `finalize-store-build.ps1 -Version 1.43.0.0`:
the csproj `<Version>` and the manifest's `Version` attribute, one line each, nothing else.

## 2. Listing

### The three-surface audit

Read against the 1.43 release notes on 2026-12-07:

- **Short description:** already reads nine languages in every sheet, since the wave 2 refresh
  merged with PR #328 on 2026-12-06. That text has not reached the Store; it goes with this
  submission, which is the release that ships the two languages.
- **Long description:** the same refresh carries the nine-languages line and the language bullet.
  The three fixes add and remove no feature, host or data claim, so the privacy paragraph stands.
- **Product features (20/20):** the language entry was updated in the same refresh. No new entry:
  the fixes are not feature claims.
- **Hub page (`docs/index.md`):** it still listed six translated languages. Edited on this branch
  to add Turkish and Indonesian. The page goes live when this branch merges, which is ahead of the
  Store by the certification time. `README.md` has said nine languages since PR #328.
- **New listings:** `listing-copy-tr.md` and `listing-copy-id.md`, written and verified in wave 2
  (PR #328 and its four-string delta). They become Store listings with this submission.

Outcome: **listing text changes are the wave 2 refresh, already merged; the hub page is edited
here.** No image change to any existing listing (experiment). Images for the two new listings are
open item 3.

**The console's `ref` (`apps/rororo-live/config.toml`, at `f6ee454`) does not move until the
submission.** A commit that carries the nine-language lines must not be pointed at before then.

## 3. What's new in this version

`whats-new-1.43.0.0.md`. English 1,086 characters; translations 1,155 (tr) to 1,311 (fr). Every
block is under the 1,500 cap and every line is 66 characters or fewer. The quit and nothing-else
paragraphs are v1.42.2's in all eight translations. The eight `listing-copy-<lang>.md` sheets carry
the same blocks (synced by script 2026-12-07), `scripts/export-listing-translations.py` points at
1.43.0.0, and `listing-translations-1.43-delta.json` is the What's-new slice for the verifier.

## 4. Notes for certification

`reviewer-letter-1.43.0.0.md` / `.paste.txt`. It leads with the manifest's two `Resource Language`
lines, says the fresh background process is v1.42.2.0's mechanism used for one more case with no
new process start, and says the startup change ends fewer processes, never more. Its "how to see
it" gives the language switch and a three-account launch.

## 5. Age rating, privacy, screenshots

Age rating unchanged. Screenshots of existing listings unchanged (experiment). Privacy policy:
`docs/PRIVACY.md` has no change since `v1.42.2.0`, and the release names no new file, network call
or third party, so **hosted privacy page: unchanged.** The 1.41 and 1.42 handoffs still wait on hub
PR 626Labs-LLC.github.io#334 (still open when read on 2026-12-07).

## 7. Verification

- **Section 3 of the letter, measured on `a2a1c88` against `v1.42.2.0`, 2026-12-07:**
  - `git diff --stat v1.42.2.0..a2a1c88 -- src/ROROROblox.App/Package.appxmanifest '*.proto'
    '*NativeMethods.txt' docs/PRIVACY.md docs/index.md`: the manifest only, 2 insertions
    (`<Resource Language="tr" />`, `<Resource Language="id" />`).
  - `git diff --stat v1.42.2.0..a2a1c88 -- '*.resx' docs/store/translations`: the two new resx
    files (3,912 lines each) and their sources, `ui-tr.json` and `ui-id.json` (1,296 lines each),
    plus the wave 2 review notes. No change to `Strings.resx` or to the six existing culture files.
    English, Turkish and Indonesian each carry 1,294 keys.
  - Added lines under `src/ROROROblox.App` and `src/ROROROblox.Core` (tests excluded) matching
    `SendInput|keybd_event|mouse_event|SetWindowsHookEx|SendMessage|PostMessage|WriteProcessMemory|OpenProcess|DllImport|LibraryImport`:
    **0**.
  - Added http(s) addresses in the same scope, resx excluded: none. Inside the two new resx files:
    `ntfy.sh`, `roblox.com/games/` and the repo's issues link, each already in `Strings.resx`.
  - Added lines matching `Registry\.|RegistryKey|CreateSubKey|SetValue\(`, resx excluded: none.
  - Added lines matching
    `Process\.Start|ProcessStartInfo|\.Kill\(|TerminateProcess|File\.Write|FileMode\.(Create|Append|OpenOrCreate)|FileAccess\.(Write|ReadWrite)`,
    resx excluded: **none**. `TraySwapper.cs` is not in the diff.
  - Shipped source: 19 files, +8,199 / -78.
  - **Again on the stamped tree, 2026-12-07** (the working tree of `chore/release-1.43` against
    `v1.42.2.0`): shipped source is 20 files, +8,201 / -80, the difference being the stamp's two
    lines (the csproj joins the list; the manifest's `Identity` line changes its `Version`). The
    manifest differs from the tag by that `Version` and the two `Resource Language` lines. No
    `.proto`, `NativeMethods.txt` or `docs/PRIVACY.md` change. Between `a2a1c88` and `41d44e1`
    nothing outside `docs/` moved except `CLAUDE.md` and the export script's version line.
- **Live runs, dev build of main (`532ab1b`, the tree of `a2a1c88`), owner's PC, real accounts,
  2026-12-07** (`docs/decisions.md`, same date):
  - Wrong-name fix, 07:55:59 CST: an account's relaunch into the tray client its own game left got
    a fresh one (record moved at 3.3 s, adopted at 8.8 s), joined as its own user id, no check.
  - Restart fix, 07:58:39: started as a Windows restart with one game and the recorded tray client
    up; the tray client was kept, no stale-record warning at 30 s or 60 s, and the next launch got a
    fresh tray client (3.7 s, adopted 9.4 s) and joined as its own user id.
- **Not seen live:** a real Store update on the fixed build; "Clear strays" with games open
  (`StopWindowlessTrayRecordTests`, 11); two launches racing for one tray client; a swap that
  fails; the packaged 1.43 build; a Roblox update day.
- **UI translations:** Turkish and Indonesian went through the verifier at app scale in wave 2
  (PR #328) and a four-string delta after it. No UI string has been added or changed since, in any
  language, so there is no UI verifier run for this release beyond those.
- **Listing verifier (What's new, eight languages):** run 2026-12-07 on
  `listing-translations-1.43-delta.json` at `1d71016`, one language per call, no cap violations.
  French, German, Portuguese (Brazil), Turkish and Indonesian: approve, no issues. Russian, Polish
  and Spanish: revise, five issues in all, every one the verifier's rule 3 (UI names stay English)
  on the tray's Quit label and the History page name. All five are overruled: the quoted words are
  the shipped strings a user of that language sees (`Tray_Quit` is Выйти / Zakończ / Salir,
  `ShellWindow_History` is История / Historia / Historial), read from the three culture resx files
  on this branch. No copy changed after the run, so the verdicts stand for the text as committed.
  The verifier's gate still reads 0 of 8 approved; no approval was recorded in the tool.
- **Human checks during the live runs:** two of four accounts launched that morning drew Roblox's
  press-and-hold check at the join step, each under its own name; the owner cleared one on his
  phone and closed the other. Neither was a launch into a tray client.
- **Plugin catalog drift check:** clean on 2026-12-07 (`scripts/check-plugin-catalog-drift.ps1`,
  exit 0): Ur Task 0.13.1, Ur OCR 0.4.0, Ur AFK 0.5.2, ur-mcp 0.5.0, Ur Score 0.7.0, catalog, tag
  and manifest agreeing on all five. A plugin release between now and the tag makes this stale;
  `release.yml` runs the same check on the tag.
- **Full suite:** see the commit that adds this file; CI on the PR is the x64 and arm64 record.
- **Packages:** built 2026-12-07 from the stamped tree, in a worktree at `41d44e1` plus the stamp.
  Each was opened and its `AppxManifest.xml` read: identity `626LabsLLC.RoRoRoBlox`, version
  `1.43.0.0`, publisher `CN=177BCE59-0966-4975-9962-10E36652141F`, nine `Resource Language`
  entries (`en-us`, `pt-BR`, `fr`, `de`, `ru`, `pl`, `es`, `tr`, `id`), and eight satellite
  folders, `tr` and `id` among them.
  - `RORORO-Store-x64-1.43.0.0.msix`: x64, 112,733,672 bytes, unsigned (Partner Center signs),
    SHA-256 `A1D5116C2B8EFCB7BDBDE115B5F7BE68AB6EC7CAB5D9E5AF5BBFB1B331166E57`.
  - `RORORO-Store-arm64-1.43.0.0.msix`: arm64, 106,245,521 bytes, unsigned,
    SHA-256 `6B84912C4F99E20A2970F2BD61E17F6AAB4A07CE0E3E990CF6102DF05BE59087`.
  - `RORORO-Sideload-x64-1.43.0.0.msix`: x64, 112,756,386 bytes, signed by the dev cert
    (thumbprint `8232F92D...`, the same as `dev-cert.pfx` and as every release's attached
    `dev-cert.cer`; subject equals the manifest's publisher),
    SHA-256 `F325021A0D8540DEB089216EF629352AF425D36F2A284266096982D85200EA27`.
  - Not done at build time: no package was installed or run. The packaged-build check ran on
    2026-12-08 before the GitHub release was published (section 8).

## 8. Shipped

- **Store:** submission `1152921505702631379`, written and committed through the Store API from
  the listing console's master engine. Committed at 19:24 CST 2026-12-07 on the owner's word
  ("commit it"), `CommitStarted` for about four minutes, in certification at 19:29. The owner
  reported the pass and his publish click at about 21:37 CST on 2026-12-08; a poll of the public
  catalog first read 1.43.0.0, x64 and arm64, at 21:46:55 CST. About 26 h 22 min from commit.
- **What the submission held:** text for twelve listings (the ten existing ones plus Turkish and
  Indonesian, created by the API); twenty new screenshots, ten per new language, with captions;
  both packages. One ZIP, 225,968,451 bytes, 22 entries. No Packages page and no listing page were
  opened. The ten existing listings' images and the seven trailers were not written and compared
  identical to the published submission before the commit (the variant B experiment).
- **Notes for certification:** posted from Chrome on the owner's word, on the product-level
  Additional Testing Info page (the API reads that field as 0 characters). The saved text matched
  `reviewer-letter-1.43.0.0.paste.txt` by SHA-256 after a reload (4,641 characters).
- **Read on the public catalog after publish:** the English product name is the name-test value,
  unchanged. Turkish and Indonesian serve their own description and ten screenshots each, under the
  name "RoRoRo": a listing with no product name of its own takes the package's `DisplayName`.
  Whether they get a longer reserved name is not decided.
- **Tag:** `v1.43.0.0` on `2c88a6a`, the merge of #337 (the version stamp). `release.yml` run
  47942204425 green; `ci.yml` run 47940950850 green on `main` at the same commit.
- **The packaged check, 2026-12-08, Store build 1.43.0.0 on the owner's PC,** launches asked for
  through the plugin host with accounts he named. Roblox client 0.750, which had updated from 0.749
  that morning.
  - 22:08:35 and 22:09:21: two accounts launched, each confirmed on the PC from Roblox's log
    ("Connection accepted") and its window title.
  - 22:11:42: the first stopped after three minutes in game. It left tray client 45364, which
    Roblox's record named, with the second account's game still open.
  - 22:12:19.880, a third account: stamp at 19.885, Roblox's record naming fresh tray client 32888
    at 23.189 (3.3 s), the old one ended only then, the log reading "started fresh for this launch
    in place of pid 45364", adoption at 28.315 (8.4 s). Roblox's join line carries that account's
    own user id; its log holds no refused join and no 403.
  One swap. Not run on the packaged build: relaunching the account whose own game left the tray
  client (dev build only, 2026-12-07). The direct download has not been run.
- **GitHub release:** published as Latest 2026-12-09 04:33:03 UTC (2026-12-08 22:33 CST) on the
  owner's word ("approved, publish it"), titled "RoRoRo v1.43.0.0 — Live on the Microsoft Store",
  13 assets, including `RORORO-Sideload-x64-1.43.0.0.msix` (112,756,386 bytes, SHA-256
  `F325021A0D8540DEB089216EF629352AF425D36F2A284266096982D85200EA27`, signer
  `8232F92D70CE24B9EF2CCEB4B458F8C26D94AB87`) and `dev-cert.cer` (832 bytes, exported from that
  package's signature). The body is the release notes below their `---`.
  `releases/latest/download/RORORO-win-Setup.exe` redirected to the v1.43.0.0 asset and
  `releases.win.json` named 1.43.0 right after. It followed the catalog by about 46 minutes, held
  for the packaged check.
- **Changed in the GitHub notes after the Store copy was locked,** approved by the owner
  2026-12-08: the known issue on which build the fresh background client has run, now the Store
  build once and a development build twice.
- **Listing console:** its PR #62 (create a listing language, limit media per listing, carry
  published names) and PR #63 (the create flag off the two rows once published) are merged.
  `[media] listings` stays on the two new languages until the experiment ends on 2027-02-20.
- **Still owed live:** a real Store update landing with games open on the fixed build; "Clear
  strays" with games open; a Roblox update day's runs; a native read of Turkish or Indonesian.
