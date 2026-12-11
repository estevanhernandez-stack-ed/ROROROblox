# Submission packet — v1.44.0.0

> **SHIPPED 2026-12-11 on both channels.** Section 8 has the record. Prepared, submitted, certified and published the same day. Source: `spec/now1-say-why-not-landed`, Roadmap Now 1 on top
> of v1.43.1.0 (live on both channels since 2026-12-10). One change: RoRoRo reads Roblox's client
> log while a client it started runs, says on the account's row why the account did not land, and
> stops launching that account by itself while Roblox's human check stands in front of it.

## The owner's word, and how it is read

2026-12-11, about 00:08 CST: "once your done with the long run please run the fully autonomous
store flow. I am pre approving your drafting messages. We will leave it unpublished if it gets
approved in case I need to updatre the privacy page".

Read as: finish the Now 1 run list, then the release (stamp, pull request, merge, tag, packages)
and the Store submission through the API, the reviewer letter and the commit to certification
included; the drafted copy is approved in advance; **the submission stays unpublished after it
certifies.** Not read as covering: the Publish click, the GitHub release going Latest, or the clan
post. Those wait for him.

## Open items for Este

1. **Publish is yours.** RoRoRo's publish mode is manual, so a certified submission sits at
   `Release` until someone clicks **Publish now**. Nobody clicks it for 1.44 without your word.
2. **The privacy page, which is why it is held.** `docs/PRIVACY.md` has a new section, "Saying why
   an account did not land". Two things in it you may want to weigh: RoRoRo reads every Roblox
   client log that is being written while one of its own clients runs (it cannot know whose log
   it is until the join line), and there is no switch to turn the read off. The page is live on
   GitHub Pages from the merge; the Store's privacy link points at it. A change to that page needs
   no new submission.
3. **Copy you pre-approved and have not read:** the What's new (nine blocks), the reviewer letter,
   the release notes. The What's new is public the moment the submission publishes and cannot be
   changed on this submission after the commit.
4. **The row was built on four picks you did not make.** The mock (`row-mocks.html` in the run
   folder) offered A or B, O1 or O2, G1 or G2, C1 or C2. Built: B taken further, O1, G2, C2. The
   built rows are in `mocks/compare/`.
5. **One listing line now has an exception, and the listing was not edited.** Section 2.
6. **Nothing here has met a real human check.** Run list item 11 stays open until one happens.

## 1. Version

`1.44.0.0`. A minor on 1.43.1.0: a user-visible feature. Fourth component 0. Stamped by
`finalize-store-build.ps1 -Version 1.44.0.0`: the csproj `<Version>` and the manifest's `Version`
attribute, one line each.

## 2. Listing

### The three-surface audit

Read against the 1.44 release notes on 2026-12-11:

- **Short description:** unchanged. It sells the launcher.
- **Long description:** unchanged, with one line noted. The privacy paragraph is about what leaves
  the machine, and 1.44 sends nothing new and contacts no new address. The trademark paragraph
  ("does not inject into, hook into, or alter the Roblox process in any way") still holds: 1.44
  reads a log file. **The line with an exception:** "Rejoin if it drops out. ... an alt whose
  Roblox window is still open but has fallen out of the game (an idle kick, a failed join) is
  closed and joined again on its own." From 1.44 that does not happen while RoRoRo can see the
  account stopped at Roblox's human check. Left as it is, for three reasons: the rejoin it
  promised never worked in that case (every launch into a refusal on record met the check again);
  the honest replacement is "it holds off when it can see a check", and the hold has not met a
  real check yet; and the What's new says it plainly for this release. Proposed for the release
  after the first real occurrence: "never your main, and not while Roblox is asking that account
  for a human check".
- **Product features (20/20):** unchanged. "Knows when an account needs you. Session expired,
  needs verification, limited by Roblox: each has its own badge" is still true; the fifth badge is
  not added to a Store claim before it has been seen on a real account.
- **Hub page (`docs/index.md`):** unchanged.
- **`docs/PRIVACY.md`:** changed (the new section, a summary bullet, the history row).

Outcome: **listing audited, unchanged.** The submission writes What's new and nothing else on the
listings. No image change to any listing (the variant B experiment runs to 2027-02-20).

## 3. What's new in this version

`whats-new-1.44.0.0.md`. English 1,146 characters; translations 1,241 (ru) to 1,382 (fr). Every
block is under the 1,500 cap and every line is 64 characters or fewer. The quit and nothing-else
paragraphs are 1.43's in all eight translations, copied by script. The eight
`listing-copy-<lang>.md` sheets carry the same blocks (synced by script 2026-12-11),
`scripts/export-listing-translations.py` points at 1.44.0.0, and
`listing-translations-1.44-delta.json` is the What's-new slice for the verifier.

Wording calls: no bullet says RoRoRo passes or avoids the check, and the closing paragraph says
the check is the person's to pass. "Human check" is each language's shipped term. No translation
quotes a UI label in the new bullets.

## 4. Notes for certification

`reviewer-letter-1.44.0.0.md` / `.paste.txt`, 5147 characters against the box's 6,000. It leads with
what the app reads and says twice that it does not answer the check. Section 2 names what a code
review finds: a log reader, words matched in a log, what is kept, one new reason string for
plugins, one browser open. Section 4 says the new text cannot be produced on demand.

## 5. Age rating, privacy, screenshots

Age rating unchanged. Screenshots unchanged (experiment). Privacy policy: `docs/PRIVACY.md` changed
since `v1.43.1.0`, so **the hosted privacy page needs the handoff**: `hub-privacy-1.44.0.0.md` (one
passage, with a deploy check). The live hosted section was read on 2026-12-11 and is current
through 1.43.1 (hub issue #349 closed).

## 7. Verification

- **Section 3 of the letter, measured on the stamped tree against `v1.43.1.0`, 2026-12-11:**
  - `git diff --stat v1.43.1.0 -- src/ROROROblox.App/Package.appxmanifest '*.proto'
    '*NativeMethods.txt' '*.csproj' docs/PRIVACY.md docs/index.md`: `docs/PRIVACY.md` (+20 / -1)
    the test project's csproj (+5, the new fixtures), and one line each in the manifest and the
    app's csproj: the version. No `.proto`, `NativeMethods.txt` or `docs/index.md` change. No
    capability change (`runFullTrust` alone, read from all three built packages).
  - Added lines under `src` (the two test projects excluded): 2,636. Matching
    `SendInput|keybd_event|mouse_event|SetWindowsHookEx|SendMessage|PostMessage|WriteProcessMemory|OpenProcess|DllImport|LibraryImport`:
    **0**.
  - Web addresses in those lines: one `https://`, the help page on github.com that the Human
    check badge opens in the browser; one host name besides, `gamejoin.roblox.com`, twice, both
    in `ClientLogSignals.cs` as text matched in a log.
  - Matching `Registry\.|RegistryKey|CreateSubKey|SetValue\(`: **0**.
  - Matching `Process\.Start|ProcessStartInfo|\.Kill\(|TerminateProcess|File\.Write|File\.Move|File\.Delete|File\.Copy|FileMode\.(Create|Append|OpenOrCreate)|FileAccess\.(Write|ReadWrite)|StopAccount|StopAll`:
    **0**. The one file open added is `new FileStream(path, FileMode.Open, FileAccess.Read,
    FileShare.ReadWrite | FileShare.Delete)` in `ClientLogFollower.cs`.
  - Shipped source: 32 files, +2,636 / -38. Two are the version stamp. Six are new (`ClientLogSignals.cs`, `LandingFold.cs`,
    `ClientLogFollower.cs`, `ClientLogWatch.cs`, `SessionLanding.cs`, `LandingText.cs`), nine are
    resource files. 14 new English strings; no existing string changed.
- **Not seen live: everything.** No real human check has happened with the build running and none
  was staged. The stand-ins: fixtures cut from the real logs of 2026-12-08 to 12-10, a replay of
  the reader over that week's 39 whole logs (run by hand on 2026-12-10: three sessions named, 36
  silent), and the real window rendered at 900 px with five made-up accounts.
- **Mutation checks:** 85 deliberate breaks of a stated guarantee across the five built items.
  82 failed a test at once; two were second guards on a rule enforced a line later; one had no
  test and has one now.
- **UI translations:** 14 strings in eight languages, 112 pairs, through the cloud verifier at
  `5a07e6b`, one language per call, each complete on the first call: **106 approve, 6 revise.**
  - **Taken (1):** French `Shell_Landing_FollowOffer`. The verifier called "en suivant à partir
    de maintenant" a calque that can read as "subsequently". Its own fix, "en le suivant", would
    say the account follows itself. Rewritten as "Désormais, lancer ce compte en suivant", which
    keeps the shipped badge's wording ("Rejoint en suivant") and moves the time word out of the
    ambiguity. Judged again at the release commit; result below.
  - **Overruled (4):** German "Bot-Prüfung" for "human check" in `Shell_Status_CheckWaiting`,
    `Shell_Landing_CheckUnanswered`, `Shell_Launch_Clause_CheckPending` and
    `Shell_Health_HumanCheck`; the verifier wants "Mensch-Prüfung". "Bot-Prüfung" names the same
    check the way German does (a check that you are not a bot); "Mensch-Prüfung" is a word-for-word
    rendering no German speaker uses. The Russian term, "проверка на робота", is built the same
    way and was approved in all its strings.
  - **Overruled (1):** Russian `Shell_Launch_Clause_CheckPending`, "{0} с проверкой на робота";
    the verifier wants "{0} на проверке на робота". The banner's sibling clauses are all built
    with "с" ("{0} с истёкшей сессией", "{0} с ограничением"), and the clause reads as one of a
    list.
  - No approval was recorded in the tool.
- **Listing verifier (What's new, eight languages):** run at `2db5db75` before the merge, one
  language per call, no timeouts. **8 of 8 revise, 13 findings, every one overruled; no copy
  changed.** All 13 are one complaint (rule 3, untranslated tokens): the tray's Quit label and the
  word Launch should stay English "because the app interface is in English". It is not: the app
  is localized in all eight languages. Checked against the catalogs: each quoted Quit word equals
  the shipped `Tray_Quit` in its language (Quitter, Beenden, Выйти, Sair, Zakończ, Salir, Çıkış,
  Keluar) and sits in the quit paragraph carried from 1.43; the Launch wording is a verb, not a
  quoted label, and shares the root of the shipped button (Lancer, Starten, Iniciar, Uruchom,
  Başlat, Luncurkan). No finding touched "human check" or what a new bullet means.
- **French `Shell_Landing_FollowOffer`, judged again at `2db5db75`:** revise again, minor, marked
  not appliable by the tool ("en suivant" has no object). Its suggested wording, "en le faisant
  suivre", means "by making it follow". Kept as "Désormais, lancer ce compte en suivant": the
  English has no object either, and the shipped badge reads "Rejoint en suivant". The other 13
  French strings were approved again.
- **Plugin catalog drift check** (`scripts/check-plugin-catalog-drift.ps1`, 2026-12-11): five
  entries (ur-task 0.13.1, ur-ocr 0.4.0, ur-afk 0.5.2, ur-mcp 0.5.0, ur-score 0.7.0), catalog, tag
  and manifest agree for each.
- **Full suite on the stamped tree** (`dotnet build ROROROblox.slnx -c Release`, then
  `dotnet test ROROROblox.slnx -c Release --no-build`): 0 build errors; 4,850 unit passed and 19
  skipped (the opt-in captures and the log replay); 27 harness passed and 1 skipped.
- **Packages, built 2026-12-11 from the stamped tree.** Each `AppxManifest.xml` read out of the
  package: identity `626LabsLLC.RoRoRoBlox`, the Store publisher CN, version `1.44.0.0`, publisher
  display name `626Labs LLC`, one capability (`runFullTrust`), nine languages.

  | Package | Bytes | SHA-256 | Arch | Signed |
  |---|---|---|---|---|
  | `RORORO-Store-x64-1.44.0.0.msix` | 112,859,784 | `9e76119ae59abd4188aea6f6b2c6cd77b7dd66c27dd5d6655cd70c1007fe123b` | x64 | no (the Store signs) |
  | `RORORO-Store-arm64-1.44.0.0.msix` | 106,362,966 | `18854624a434609d50da5e852bf984c0c88387b3e468cb347ad86e62ef44039d` | arm64 | no (the Store signs) |
  | `RORORO-Sideload-x64-1.44.0.0.msix` | 112,882,500 | `b270314fae237d6aa629f29546bc6b5f36c12b4b2a7d4586355f9ece74ee57f8` | x64 | dev cert |

  No package was installed or run: the Store packages are unsigned until the Store signs them,
  and the sideload package cannot be installed beside the Store build on this PC (same identity).
  The packaged build has not been started by anyone. (True through the publish. Both x64
  packages were started afterwards, 2026-12-11; section 8, "First start, late".)

## 8. Shipped

- **Source:** PR #343 merged as `c2b32e8f` on 2026-12-11 after its own CI and then `main`'s CI
  were green (guards, x64, arm64). `v1.44.0.0` is tagged on that commit, whose tree is the tree
  the packages were built from (`git diff` empty). The tag is lightweight where 1.43.1's was
  annotated; `release.yml` reads neither, and re-tagging would have drafted a second release.
- **Store:** submission `1152921505702675969`, created from the published `1152921505702661723`,
  written and committed through the Store API from the listing console (pinned to `c2b32e8`).
  `plan` showed twelve changed fields, all `releaseNotes`. `media` wrote no image; the two
  1.43.1 packages went out and the two 1.44 packages in, one ZIP, 219,223,048 bytes, 27 blocks of
  8 MiB. Captions already matched. `verify --media` was clean before and after the notes.
  `targetPublishMode` read `Manual` before the commit. Committed about 02:07 CST;
  `CommitStarted` for about five minutes, `PreProcessing` from 02:12:58, `Certification` by
  02:19 with both packages `Uploaded` (x64 and arm64, 1.44.0.0) and no errors.
- **Notes for certification:** saved on the product-level Additional Testing Information page
  from Chrome, already signed in, no account picker. After a reload the box held 5,147
  characters with the SHA-256 of `reviewer-letter-1.44.0.0.paste.txt` at the tag
  (`25bb63c7…37ab99c2`). It replaced the 1.43.1 letter (5,804 characters). The submission's
  Store listing page was not opened.
- **Certified:** read as `Release` with `Manual` at 06:54 CST, errors empty: under 4.8 h from the
  commit. It was not polled between 02:30 and 06:54, so the true time is shorter and not known.
- **Publish:** the owner's own click ("published", 07:09 CST). At 07:10 the API still read
  `Release` and at 07:11 the public catalog still served 1.43.1.0. A poll every 30 seconds first
  read 1.44.0.0, x64 and arm64, at 07:15:52 CST.
- **The owner on the row:** "mocks look good" (07:07 CST), after seeing the built-row captures.
  Open item 4 at the top of this packet is closed by that.
- **GitHub:** `release.yml` drafted `v1.44.0.0` from the tag. The sideload package and
  `dev-cert.cer` were attached (the certificate's thumbprint equals the package's signer,
  `8232F92D…94AB87`) and the notes set while it was a draft. Published as Latest at 07:16:07 CST
  on the owner's word ("go ahead with latest and the ship records"), after the catalog read. The
  latest-download link for `RORORO-win-Setup.exe` resolves and `releases.win.json` names 1.44.0.
- **No compat run.** `roblox-compat.json`, `known-issues.json` and `plugins-catalog.json` are the
  same on `main` as at the tag.
- **No check on the Store build before the GitHub release.** What 1.44 adds shows only after
  Roblox stops an account, which is not staged.
- **Live pages:** GitHub Pages rebuilt from the merge. The privacy page carries the new section
  and the human-check help page carries "What RoRoRo shows (1.44 and newer)", both read
  2026-12-11, before the publish.
- **Still owed:** the hosted privacy page on 626labs.dev (`hub-privacy-1.44.0.0.md`; hub issue
  #359, whose hold ended with the publish; `docs/PRIVACY.md` did not change after the merge); the
  clan post, which is the owner's; the first real human check read against the build (run list
  item 11); a first start of the arm64 package and of an installed package (below).
- **First start, late (2026-12-11, 10:45 to 10:59 CST, after the publish):** the line above read
  "a first start of the packaged build" until `scripts/smoke-release.ps1` existed. It was run on
  the two x64 packages listed in section 7: Store x64 (`9e76119a…fe123b`) and sideload x64
  (`b270314f…ee57f8`), each **pass, 24 checks, 2 not run**, on an empty profile with the network
  on and on a seeded profile with it cut. Nothing was found wrong in the app. One finding about
  the build: both binaries are stamped `5a07e6b6`, not the tag's `c2b32e8f`, because the packages
  were built before the release commit; the tree is the tag's. **Not started: the arm64 package,
  an installed package of either kind, the nine languages, and what 1.44 adds** (the row needs a
  real stop by Roblox). Record: `smoke-2026-12-11-release-1.44.0.0.md`. The nine languages were
  started that afternoon on the Store x64 bytes (27 of 27 controls in their own words, and a
  restart that came up in Russian); the record has it.
