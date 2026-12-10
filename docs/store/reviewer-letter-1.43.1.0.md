# Notes for certification — reviewer letter (v1.43.1.0)

> **STAMPED 2026-12-09, NOT SUBMITTED.** The owner gave the release word that evening; the
> passages listed below as changed after his approval go as written unless he says otherwise
> before the letter is posted. **COPY APPROVED by the owner 2026-12-09.** The
> paste-ready text is `reviewer-letter-1.43.1.0.paste.txt`, from the greeting to
> `support@626labs.dev`; the text below the `---` is the same bytes. **Partner Center only:**
> `submit_write.py` never sends `notesForCertification`. The box is on the product-level
> **Additional Testing Information** page and holds the v1.43.0.0 letter: select everything and
> replace it.
>
> **Section 3 was measured on the branch `spec/1.43.1-signin-reset` against `v1.43.0.0` on
> 2026-12-09**, before any version stamp, with `git diff v1.43.0.0..HEAD -- src` less the two test
> projects, counting added lines. **Measured again on the stamped tree of `chore/release-1.43.1`
> that evening** (`submission-packet-1.43.1.0.md`, section 7): every count in section 3 is the
> same. The stamp adds two changed files the letter already names (the csproj's version and the
> manifest's Version attribute, one line each), so the tree shows 23 changed files where the
> letter's 21 counts the ones that carry the change.
>
> **Changed after the owner approved the copy, for him to read again** (2026-12-09, his ruling
> that the reset leaves games open): the second NEW bullet in section 1, the "Ending processes"
> paragraph in section 2, and two lines of section 3 (two calls end processes, not one; 17 new
> strings, not 16). **And for the notification** (2026-12-09 evening, his yes): a second NEW
> bullet in section 1 (the button's bullet is now the third), the "One notification"
> paragraph in section 2, and two counts in section 3, measured again that evening on the
> working tree (19 strings, not 17; 21 files, not 20).
>
> **Cut to fit the box, 2026-12-09.** The Additional Testing Information box takes 6,000
> characters and the letter had grown to 6,191. Seven sentences or clauses that repeated something
> said elsewhere in the letter came out; `submission-packet-1.43.1.0.md` section 4 lists them. It
> is 5,803 characters now. No claim was added or changed.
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
new capability, no new process start.

1. WHAT CHANGED

- NEW: the official Roblox client sometimes refuses its own sign-in on a PC
  and shows "Error Code: 403. An error was encountered during
  authentication." It does this for every account on that PC, whether the
  client was started from this app or from a browser. The app now recognises
  it and says so in the line at the top of the main window.
- NEW: when that line asks for a click and the app's main window is not the
  window in front, the app shows one of its existing tray notifications. It
  says the same thing and names the button. Clicking it brings the app's
  window forward and does nothing else. It is shown once per refusal.
- NEW: that line carries a button, "Reset Roblox's sign-in". On the click the
  app closes the one Roblox client whose sign-in was refused, renames one
  file in Roblox's data folder, and launches the account again. Game windows
  that are open stay open. If Roblox refuses the sign-in again, the button
  then offers to close every Roblox client first, and its own text says how
  many game windows that will close. With no game window open, the first
  click closes every Roblox client: the refused one and Roblox's background
  client. Roblox writes a new file at its next sign-in. The file is renamed
  and nothing else: the app never opens it, reads it, copies it, sends it or
  deletes it.
- NEW: one setting, off by default: "Reset Roblox's sign-in automatically
  when no game is open." With it on, the same reset runs without the click,
  and only while no Roblox game window is open.
- If the reset does not clear the refusal, the app says so and does not try
  again by itself.

2. WHAT A CODE REVIEW WOULD FIND

Ending processes: two new callers of existing methods.
Core/Diagnostics/RobloxSignInReset.cs calls IRobloxInstanceStopper.StopAccount,
the method behind the app's existing per-account "Recycle" action, which ends
one account's RobloxPlayerBeta process. It runs on the user's click while a
game window is open, and ends only the client whose sign-in was refused. The
same file calls IRobloxInstanceStopper.StopAll, the method behind the app's
existing "Stop all Roblox instances" action, which ends the running
RobloxPlayerBeta processes. That runs on the user's click when no game window
is open or when the first reset did not clear the refusal, or, with the
setting above turned on, when no Roblox game window is open.

One file rename outside the app's own folder. The same class renames
%LOCALAPPDATA%\Roblox\LocalStorage\RobloxCookies.dat to
RobloxCookies.dat.rororo-aside (File.Move with overwrite, so one set-aside
copy is kept). That file is the Roblox client's own stored
sign-in. No stream is ever opened on it.

One metadata read. Core/Diagnostics/StoredSignInFile.cs reads whether that
file exists, its size and its last-write time through FileInfo, and the app
writes those three values to its local log at each launch.

One log read, of the kind v1.42.0.0 added for another notice.
Core/Diagnostics/RefusedSignIn.cs opens the Roblox client's own
log files in %LOCALAPPDATA%\Roblox\logs read-only, with shared access, and
reads at most the first 64 KB of each, looking for one line that holds both
"authentication-ticket/redeem" and "status:403". Those are words it looks
for in a log. The app does not request that address; the Roblox client does.

One new true/false value in the app's local settings file.

One notification, through the app's existing tray notification
(ITrayService.ShowToast, called from App/ViewModels/MainViewModel.cs), with
fixed text from the resource files.

No new process start: the launch after a reset is the ordinary launch.
No new native import. No new registry access. No new network address.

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
    registry or starts a process. Two added lines end processes: the
    StopAccount and StopAll calls described above.
  - Text: 19 new English strings, each translated into the eight other
    languages. No existing string changed.
  - Shipped source: 21 files changed, three of them new (named above).

The app still launches the official Roblox client unmodified and injects into
nothing. It is not affiliated with, endorsed by, or sponsored by Roblox
Corporation.

4. HOW TO SEE IT

The setting: open Settings and find "Reset Roblox's sign-in automatically
when no game is open." It is off on a fresh install.

The notice and the button cannot be produced on demand. They appear only
after the Roblox client itself refuses a sign-in with its "Error Code: 403"
dialog, which is a state of the Roblox client on a PC and not something this
app or a reviewer can cause.

Thank you,
626 Labs LLC
support@626labs.dev
