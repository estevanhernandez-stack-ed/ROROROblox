# Notes for certification — reviewer letter (v1.44.0.0)

> **PREPARED 2026-12-11, NOT SUBMITTED.** The owner pre-approved the drafted copy for this release
> on 2026-12-11 and has not read this letter. The paste-ready text is
> `reviewer-letter-1.44.0.0.paste.txt`, from the greeting to `support@626labs.dev`; the text below
> the `---` is the same bytes. **Partner Center only:** `submit_write.py` never sends
> `notesForCertification`. The box is on the product-level **Additional Testing Information** page
> and holds the v1.43.1.0 letter: select everything and replace it. 5147 characters; the box takes
> 6,000.
>
> **Section 3 was measured on the stamped tree against `v1.43.1.0` on 2026-12-11**, with
> `git diff v1.43.1.0 -- src` less the two test projects, counting added lines
> (`submission-packet-1.44.0.0.md`, section 7). Two of the 32 changed files are the stamp: the
> csproj's `<Version>` and the manifest's `Version` attribute, one line each.
>
> **Why the letter says twice that the app does not answer the check.** A reviewer who reads
> "human check" beside a multi-account launcher will ask whether the app gets around Roblox's
> verification. It does the opposite of helping an account past it: it reads a log, shows text,
> and stops its own automatic launches of that account.
>
> **Why it says "the app does not request those addresses".** `gamejoin.roblox.com/v1/` is in
> shipped source as words matched against Roblox's log. The join request is the Roblox client's.
>
> **Why it names the browser open.** A reviewer searching added lines for `https://` finds one
> address. It is opened in the user's browser on a click, through the helper the app already uses
> for its other help links.
>
> **Why section 4 has nothing to click.** A human check is Roblox's decision about an account. It
> cannot be staged on a reviewer's machine, and the owner's rule is that nobody stages one here.
>
> **Not run before this letter was written:** any of it against a real check (release notes,
> known issues), and the packaged build.

---

Hello reviewer,

RoRoRo is a launcher that runs several Roblox clients side by side, each signed
in as a different account the user saved. This is v1.44.0.0. Certification
last saw v1.43.1.0, so this is one version's delta: the app reads more of the
official Roblox client's own log file and tells the user why an account is not
in a game. No new host, no new capability, no new process start, and no input
sent to any window.

1. WHAT CHANGED

- NEW: Roblox sometimes puts its human-verification check in front of an
  account, refuses its join, or disconnects it, and the Roblox window stays
  open without saying why. The app now reads what the Roblox client wrote in
  its own log and shows it on that account's row: "Stopped at a human check",
  "Disconnected by Roblox (278)", "Roblox refused this join" or "Lost
  connection to the game". For a human check the row adds where the user
  clears it: "Clear it in the Roblox app on your phone."
- The app does not answer, pass, dismiss or avoid that check. It reads a log
  file and shows text. The check is the user's to pass, in Roblox's own app.
- NEW: a fifth status badge, "Human check". Clicking it opens a help page on
  this app's GitHub site in the default browser.
- NEW: the existing optional "dropped out" alert now carries the reason. It
  goes to the destinations the user already chose; there is no new one.
- NEW: while an account is stopped at a check, the app does not launch it
  automatically. The existing optional auto-rejoin holds, launching several
  accounts at once leaves that account out and says so, and a plugin's
  launch request is refused. The user's own click on Launch works as before.
  The app starts fewer Roblox clients because of this, not more.
- NEW: under a human check the row offers one button, "Launch this account by
  following from now on". It turns on an existing per-account option (v1.36),
  and only on the click.
- NEW: the History page keeps the reason for the session: one word and
  Roblox's disconnect code.

2. WHAT A CODE REVIEW WOULD FIND

A log reader, extending the read v1.42.0.0 and v1.43.1.0 already made.
Core/Diagnostics/ClientLogWatch.cs lists %LOCALAPPDATA%\Roblox\logs, and
Core/Diagnostics/ClientLogFollower.cs opens the Roblox client log files there
read-only (FileAccess.Read, shared so Roblox keeps writing), about every 30
seconds while a Roblox client this app started is running and once more when
it exits. Earlier versions read the first 64 KB of a log; this one reads on
from where it stopped. Nothing in that folder is written, renamed or deleted.

Words matched in that log. Core/Diagnostics/ClientLogSignals.cs holds the text
"gamejoin.roblox.com/v1/", "join-game", "play-with-user" and a few of
Roblox's own log phrases. They are matched against log lines. The app does
not request those addresses; the Roblox client does.

What is kept: which of five things happened, Roblox's disconnect code and the
time. In memory, in the app's local log, and as one word plus the code on a
row of the app's own session-history.json. No log line is stored or sent.

One new reason string a plugin can receive when its launch request is
refused: "human-check-pending". The plugin contract's shape is unchanged.

One browser open: the badge's click passes a fixed https://github.com address
to the app's existing shell-open helper. The app itself makes no request.

3. NOTHING ELSE MOVED

Measured against the v1.43.1.0 tag on 2026-12-11, not assumed:

  - Package.appxmanifest and the app's project file: the version number
    and nothing else. No new capability.
  - plugin_contract.proto and both NativeMethods.txt: unchanged. No
    capability, consent prompt or RPC.
  - Network: no new host and no new request. In every added line of shipped
    source the only web addresses are the GitHub help page above, once, and
    gamejoin.roblox.com, twice, as text matched in a log.
  - Input synthesis and native calls: in every added line of shipped source
    the count of SendInput, keybd_event, mouse_event, SetWindowsHookEx,
    SendMessage, PostMessage, WriteProcessMemory, OpenProcess, DllImport and
    LibraryImport is zero.
  - Registry, process starts, process ends and file writes outside the app's
    own folder: no added line of shipped source does any of them.
  - Text: 14 new English strings, each translated into the eight other
    languages. No existing string changed.
  - Shipped source: 32 files changed. Two are the version number alone,
    six are new (the four log classes above, SessionLanding.cs and
    LandingText.cs).

The app still launches the official Roblox client unmodified and injects into
nothing. It is not affiliated with, endorsed by, or sponsored by Roblox
Corporation.

4. HOW TO SEE IT

Nothing new appears in ordinary use. The row text, the badge and the offer
appear only after Roblox itself stops an account at its human check or
disconnects it, which neither this app nor a reviewer can cause. The app's
help page describes what the row shows:
https://estevanhernandez-stack-ed.github.io/ROROROblox/support/roblox-human-check/

Thank you,
626 Labs LLC
support@626labs.dev
