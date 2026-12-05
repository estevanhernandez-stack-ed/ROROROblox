# Notes for certification — reviewer letter (v1.42.2.0)

> **PREPARED 2026-12-05 on `docs/release-1.42.2`, NOT SHIPPED.** The paste-ready text is
> `reviewer-letter-1.42.2.0.paste.txt`, from the greeting to `support@626labs.dev`; the text below
> the `---` is built from it by script and is the same bytes. **Partner Center only:**
> `submit_write.py` never sends `notesForCertification`. The box is on the product-level
> **Additional Testing Information** page and holds the v1.42.1.0 letter: select everything and replace
> it.
>
> **Section 3 was measured on `4a97b66` (`fix/tray-swap`, PR #321) against `v1.42.1.0` on
> 2026-12-05** (`submission-packet-1.42.2.0.md` section 7 has the commands). This branch adds only
> docs and the export script's version line to `4a97b66`. Re-run the commands on the tagged commit;
> only the manifest's Version attribute and the csproj `<Version>` should move.
>
> **Why this letter names `Process.Start`.** It is the one thing a reviewer reading the diff would
> stop on: the app starts a process it did not start before. The letter says which executable, with
> which argument, where the path comes from, and that nothing about an account is on the command line
> (`Core/Diagnostics/TraySwapper.cs`, `StartTrayClient`). The grep the letter has always quoted counts
> zero this time, `OpenProcess` and `DllImport` included.
>
> **Section 4 uses three accounts, and the v1.42.1.0 letter's two would not have shown the hold.**
> `TrayHandoff.PlanCore` reports a handoff target only while some other Roblox client is running
> (`othersRemain`). With two accounts both stopped, only idle tray clients are left, the pre-launch
> clear ends them all, and the next launch starts fresh in 1.42.1 and 1.42.2 alike. The 2026-12-03
> live pass that the 1.42.1 steps were written from had other games running. Found 2026-12-05 while
> writing these steps; the v1.42.1.0 letter is left as it shipped.
>
> **Section 4 says "it opens", not "it is replaced".** Which of the two stopped accounts' tray clients
> Roblox's record names was measured once (the one stopped last). If it is the other, the first
> account is the owner and launches straight in. The launch opens either way.

---

Hello reviewer,

RoRoRo is a launcher that runs several Roblox clients side by side, each signed
in as a different account the user saved. This is v1.42.2.0. Certification
last saw v1.42.1.0, so this is one version's delta: a launch that v1.42.1.0
held is now given a fresh background Roblox process instead. No new host, no
new capability, no new text.

1. WHAT CHANGED

- CHANGED: the official Roblox client keeps a windowless background process
  after a game closes and hands the next launch to it. That process keeps the
  account name it loaded when it started, so v1.42.1.0 held any launch by an
  account other than the one whose game left it. v1.42.2.0 replaces the
  process instead. After the app has written the launching account's name to
  Roblox's stored identity (as it has since v1.4.2), it starts the official
  Roblox client in its background mode, waits up to 20 seconds for Roblox's
  own record to name the new process, and lets the launch go ahead. The
  earlier background process is then ended by the same rule as in v1.42.0.0.
- FIXED: Roblox restarts its background process on a timer. v1.42.1.0 could
  not tell which name the restarted one carried, and held every launch until
  the user closed every Roblox window. Those launches now get a fresh
  background process the same way.
- If any step is in doubt, the launch is held exactly as in v1.42.1.0, with
  the same notice line in the main window.
- One launch at a time is sent to a background process. A second launch waits
  for the first, for up to 60 seconds.

2. WHAT A CODE REVIEW WOULD FIND

One new process start, in one new file (Core/Diagnostics/TraySwapper.cs):
System.Diagnostics.Process.Start of RobloxPlayerBeta.exe with the single
argument --launch-to-tray, UseShellExecute false. The path is read from the
command line of the Roblox background process that is already running, so it
is the user's installed official client, unmodified. --launch-to-tray is the
argument Roblox uses itself for this process. No account data is passed on
the command line.

One new file read: the Username field of Roblox's appStorage.json in the
user's local app data. The app has written that field before a launch since
v1.4.2. It now reads it back before starting the process, and starts nothing
if the name is not the launching account's.

No new native import. No new registry access. No new network address.

Ending processes: unchanged in kind. Before a launch the app still ends idle
windowless Roblox processes that Roblox's record does not name, as in
v1.42.0.0. The replaced background process is ended by that rule, only after
Roblox's record has moved to the new one. The new file only starts a process
and waits; it ends nothing.

The app never writes to a process, injects into nothing, and sends no input.

3. NOTHING ELSE MOVED

Measured against the v1.42.1.0 tag on 2026-12-05, not assumed:

  - Package.appxmanifest: no change but the Version attribute. No new
    capability.
  - plugin_contract.proto and both NativeMethods.txt: unchanged. No capability,
    consent prompt or RPC.
  - Network: no new host and no new address in added lines of shipped source.
    A launch that gets a fresh background process sends the same requests as
    any other launch.
  - Input synthesis and native calls: in every added line of shipped source
    the count of SendInput, keybd_event, mouse_event, SetWindowsHookEx,
    SendMessage, PostMessage, WriteProcessMemory, OpenProcess, DllImport and
    LibraryImport is zero.
  - Registry: no new read or write.
  - Text: no new and no changed string, in English or the six translated
    languages.
  - Shipped source: four files changed.

The app still launches the official Roblox client unmodified and injects into
nothing. It is not affiliated with, endorsed by, or sponsored by Roblox
Corporation.

4. HOW TO SEE IT

The change shows only with Roblox running. Sign in three saved accounts and
launch all three. Press Stop on the first account, then Stop on the second,
and leave the third running. Launch the first. In v1.42.1.0 that launch was
held, and the line at the top of the main window named the second account. In
v1.42.2.0 it opens, a few seconds later than a normal launch, and no line
appears. Launch the second: it opens too.

(With only two accounts there is nothing to see: once both are stopped only
idle background processes are left, the app ends them, and the next launch
starts fresh in either version.)

Thank you,
626 Labs LLC
support@626labs.dev
