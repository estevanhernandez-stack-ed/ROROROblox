# Notes for certification — reviewer letter (v1.43.0.0)

> **PREPARED 2026-12-07, NOT SUBMITTED.** The paste-ready text is
> `reviewer-letter-1.43.0.0.paste.txt`, from the greeting to `support@626labs.dev`; the text below
> the `---` is built from it by script and is the same bytes. **Partner Center only:**
> `submit_write.py` never sends `notesForCertification`. The box is on the product-level
> **Additional Testing Information** page and holds the v1.42.2.0 letter: select everything and replace
> it.
>
> **Section 3 was measured on `a2a1c88` (main, after PR #335) against `v1.42.2.0` on 2026-12-07**
> (`submission-packet-1.43.0.0.md` section 7 has the commands), **and again on the stamped tree the
> same day:** the stamp changed the csproj version and the manifest's Version attribute and nothing
> else, so the manifest differs from the tag by that attribute and the two `Resource Language`
> lines.
>
> **Why the letter leads with the manifest.** Two `Resource Language` lines are the only manifest
> change, and they are the first time the manifest has changed for anything but the version since
> v1.24. The cross-app rule (`docs/store/localization-plan.md`): a manifest language only once the
> UI is really translated. It is, for both: 1,294 keys each, generated from
> `docs/store/translations/ui-tr.json` and `ui-id.json`.
>
> **Why it says "fewer processes, never more".** A reviewer reading `RobloxInstanceStopper.cs` sees
> code that ends other processes being changed. The change only adds a reason to skip one.
>
> **Why it says no new process start.** v1.42.2.0's letter named `Process.Start` in
> `TraySwapper.cs`. That file is unchanged; `MainViewModel.cs` now calls it on one more branch.
>
> **Section 4's launch steps use three accounts** for the reason the v1.42.2.0 letter gives: with
> every game stopped, only idle tray clients are left and the next launch starts fresh in any
> version.

---

Hello reviewer,

RoRoRo is a launcher that runs several Roblox clients side by side, each signed
in as a different account the user saved. This is v1.43.0.0. Certification
last saw v1.42.2.0, so this is one version's delta: the interface gains
Turkish and Indonesian, and three fixes. No new host, no new capability, no
new process start, no change to the English text.

1. WHAT CHANGED

- NEW: the interface is translated into Turkish and Indonesian, on top of the
  seven languages v1.42.2.0 shipped. The manifest lists the two languages
  (two Resource Language lines), and the Store listing gains a Turkish and an
  Indonesian page. Nothing else in the manifest changed.
- FIXED: the official Roblox client keeps a windowless background process
  after a game closes and hands the next launch to it. v1.42.2.0 replaced
  that process with a fresh one before a launch, except for the account whose
  game had left it. v1.43.0.0 removes the exception: every such launch gets a
  fresh background process. It is the v1.42.2.0 mechanism, in the same file,
  used for one more case.
- FIXED: when Windows restarts the app (after a Store update, for example),
  the app used to end every windowless Roblox process it found. It now leaves
  alone the one that Roblox's own record names while a Roblox game window is
  open, because ending that one made later launches crash. The app ends
  fewer processes than before, never more.
- FIXED: two display defects on the History page. A row saved with a
  translated label is now worded when shown, and a wrapped line no longer
  splits a duration.

2. WHAT A CODE REVIEW WOULD FIND

No new process start. Core/Diagnostics/TraySwapper.cs, which v1.42.2.0's
letter described (RobloxPlayerBeta.exe --launch-to-tray, path taken from the
running official client, no account data on the command line), is unchanged.
The launch path calls it for every handed-off launch now.

Ending processes: narrower. RobloxInstanceStopper.StopWindowless now reads
Roblox's tray record first (read-only, the same read v1.42.0.0 added) and
skips the process that record names while a windowed client runs.

One new stored field: a session-history row can carry a true/false flag
saying the game was joined by following someone. It is written to the same
local history file as before and sent nowhere.

Two new resource files, Strings.tr.resx and Strings.id.resx, with the same
keys as the other languages.

No new native import. No new registry access. No new network address.

The app never writes to a process, injects into nothing, and sends no input.

3. NOTHING ELSE MOVED

Measured against the v1.42.2.0 tag on 2026-12-07, not assumed:

  - Package.appxmanifest: two added lines, Resource Language tr and id. No
    new capability. (The Version attribute is stamped at build.)
  - plugin_contract.proto and both NativeMethods.txt: unchanged. No capability,
    consent prompt or RPC.
  - Network: no new host. Outside the two new translation files, no added
    line of shipped source contains a web address. The addresses inside the
    translation files are the ones the English text already carries.
  - Input synthesis and native calls: in every added line of shipped source
    the count of SendInput, keybd_event, mouse_event, SetWindowsHookEx,
    SendMessage, PostMessage, WriteProcessMemory, OpenProcess, DllImport and
    LibraryImport is zero.
  - Registry and process starts: no added line of shipped source touches the
    registry, starts a process or kills one.
  - Text: no new and no changed English string. The six existing translations
    are unchanged. Two languages added.
  - Shipped source: 19 files changed, two of them the new translation files.

The app still launches the official Roblox client unmodified and injects into
nothing. It is not affiliated with, endorsed by, or sponsored by Roblox
Corporation.

4. HOW TO SEE IT

The languages: open Settings, find Language, and pick Türkçe or Bahasa
Indonesia. The whole window switches at once. Pick English to switch back.

The launch fix shows only with Roblox running. Sign in three saved accounts
and launch all three. Press Stop on the first account and leave the other two
running. Launch the first again. In v1.42.2.0 it opened at once, in the
background process its own game had left. In v1.43.0.0 it opens a few seconds
later, in a fresh one. No line appears at the top of the main window either
way.

The restart fix cannot be seen without a Store update arriving while games
are open. It changes which leftover Roblox processes the app ends when it
starts, and nothing on screen.

Thank you,
626 Labs LLC
support@626labs.dev
