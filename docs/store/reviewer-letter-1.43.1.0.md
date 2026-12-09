# Notes for certification — reviewer letter (v1.43.1.0)

> **DRAFT 2026-12-09, NOT APPROVED, NOT SUBMITTED.** The owner has not read this copy. The
> paste-ready text is `reviewer-letter-1.43.1.0.paste.txt`, from the greeting to
> `support@626labs.dev`; the text below the `---` is the same bytes. **Partner Center only:**
> `submit_write.py` never sends `notesForCertification`. The box is on the product-level
> **Additional Testing Information** page and holds the v1.43.0.0 letter: select everything and
> replace it.
>
> **Section 3 was measured on the branch `spec/1.43.1-signin-reset` against `v1.43.0.0` on
> 2026-12-09**, before any version stamp, with `git diff v1.43.0.0..HEAD -- src` less the two test
> projects, counting added lines. Measure it again on the stamped tree before the letter is
> pasted: the stamp changes the csproj version and the manifest's Version attribute.
>
> **Why the letter leads with what the app ends and renames.** A reviewer reading
> `RobloxSignInReset.cs` sees code that ends other processes and renames a file in another
> program's data folder. Both are true, both are named, and both run on a click or behind a
> setting that is off by default.
>
> **Why it says "the app does not request that address".** The text
> `authentication-ticket/redeem` is in shipped source as words matched against Roblox's log. The
> app's own ticket request (`auth.roblox.com/v1/authentication-ticket`) is unchanged; the redeem
> call is the Roblox client's.
>
> **Why section 4 has nothing to click.** The refused sign-in is a state of the Roblox client on a
> PC. It cannot be staged on a reviewer's machine.
>
> **Not run before this letter was written:** the reset on a packaged build. From inside the Store
> package's container a stand-in process renamed an existing file in an existing real AppData
> folder in place on 2026-12-09 (`docs/decisions.md`); the app itself has not.

---

Hello reviewer,

RoRoRo is a launcher that runs several Roblox clients side by side, each signed
in as a different account the user saved. This is v1.43.1.0. Certification
last saw v1.43.0.0, so this is one version's delta: the app recognises one
failure of the official Roblox client and offers to clear it. No new host, no
new capability, no new process start, no change to existing English text.

1. WHAT CHANGED

- NEW: the official Roblox client sometimes refuses its own sign-in on a PC
  and shows "Error Code: 403. An error was encountered during
  authentication." It does this for every account on that PC, whether the
  client was started from this app or from a browser. The app now recognises
  it and says so in the line at the top of the main window. It recognises it
  by reading the log file the launched Roblox client wrote, the same kind of
  read v1.42.0.0 added for another notice.
- NEW: that line carries a button, "Reset Roblox's sign-in". On the click the
  app closes the Roblox clients that are running (when game windows are open
  the button's own text says how many it will close), renames one file in
  Roblox's data folder, and launches the account again. Roblox writes a new
  file at its next sign-in. The file is renamed and nothing else: the app
  never opens it, reads it, copies it, sends it or deletes it.
- NEW: one setting, off by default: "Reset Roblox's sign-in automatically
  when no game is open." With it on, the same reset runs without the click,
  and only while no Roblox game window is open. With a game window open the
  app still waits for the click.
- If the reset does not clear the refusal, the app says so and does not try
  again by itself.

2. WHAT A CODE REVIEW WOULD FIND

Ending processes: one new caller of an existing method.
Core/Diagnostics/RobloxSignInReset.cs calls IRobloxInstanceStopper.StopAll,
the method behind the app's existing "Stop all Roblox instances" action,
which ends the running RobloxPlayerBeta processes. It runs on the user's
click, or, with the setting above turned on, when no Roblox game window is
open.

One file rename outside the app's own folder. The same class renames
%LOCALAPPDATA%\Roblox\LocalStorage\RobloxCookies.dat to
RobloxCookies.dat.rororo-aside (File.Move with overwrite, so one set-aside
copy is kept, not a pile). That file is the Roblox client's own stored
sign-in. No stream is ever opened on it.

One metadata read. Core/Diagnostics/StoredSignInFile.cs reads whether that
file exists, its size and its last-write time through FileInfo, and the app
writes those three values to its local log at each launch.

One log read. Core/Diagnostics/RefusedSignIn.cs opens the Roblox client's own
log files in %LOCALAPPDATA%\Roblox\logs read-only, with shared access, and
reads at most the first 64 KB of each, looking for one line that holds both
"authentication-ticket/redeem" and "status:403". Those are words it looks
for in a log. The app does not request that address; the Roblox client does.

One new true/false value in the app's local settings file.

No new process start: the launch after a reset is the ordinary launch.
No new native import. No new registry access. No new network address.

The app never writes to a process, injects into nothing, and sends no input.

3. NOTHING ELSE MOVED

Measured against the v1.43.0.0 tag on 2026-12-09, not assumed:

  - Package.appxmanifest and the project files: unchanged. No new capability.
    (The Version attribute is stamped at build.)
  - plugin_contract.proto and both NativeMethods.txt: unchanged. No capability,
    consent prompt or RPC.
  - Network: no new host and no new request. In every added line of shipped
    source the only web address is auth.roblox.com, once, in a comment.
  - Input synthesis and native calls: in every added line of shipped source
    the count of SendInput, keybd_event, mouse_event, SetWindowsHookEx,
    SendMessage, PostMessage, WriteProcessMemory, OpenProcess, DllImport and
    LibraryImport is zero.
  - Registry and process starts: no added line of shipped source touches the
    registry or starts a process. One added line ends processes: the StopAll
    call described above.
  - Text: 16 new English strings, each translated into the eight other
    languages. No existing string changed.
  - Shipped source: 20 files changed. Three are new (the three files named
    above), nine are the resource files.

The app still launches the official Roblox client unmodified and injects into
nothing. It is not affiliated with, endorsed by, or sponsored by Roblox
Corporation.

4. HOW TO SEE IT

The setting: open Settings and find "Reset Roblox's sign-in automatically
when no game is open." It is off on a fresh install.

The notice and the button cannot be produced on demand. They appear only
after the Roblox client itself refuses a sign-in with its "Error Code: 403"
dialog, which is a state of the Roblox client on a PC and not something this
app or a reviewer can cause. In ordinary use nothing on the main window
changes from v1.43.0.0.

Thank you,
626 Labs LLC
support@626labs.dev
