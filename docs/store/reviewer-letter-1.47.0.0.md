# Notes for certification — reviewer letter (v1.47.0.0)

> **PREPARED 2026-12-27, NOT SUBMITTED.** Drafted from `git diff v1.46.0.0..main` (main `0c8a1ffa`)
> before the stamp. The paste-ready text is `reviewer-letter-1.47.0.0.paste.txt`, from the greeting
> to `support@626labs.dev`; the text below the `---` is the same words (3,769 characters). **Partner
> Center only:** the Additional Testing Information page holds the v1.46.0.0 letter: select
> everything and replace it. The box takes 6,000 characters.
>
> **The 10.2.2 posture did not move.** 1.47 adds no fetch, no capability and no contract change. A
> plugin's launch can now be refused with `multi-instance-off` (`PluginLaunchReasonCodes`), a new
> reason string on the existing reply. The letter leads with the launch warning because it is what a
> reviewer would meet, and says plainly that closing Roblox is the app's existing banner path, not a
> new process call.
>
> **Section 2 needs a real Roblox client.** The warning shows only while Roblox holds the name with a
> game window open. A reviewer without a saved account sees nothing new, and the letter says so.
>
> **Before submitting (owed on the day):**
>
> 1. Re-measure section 3 on the stamped tree against `v1.46.0.0` (the manifest, the `.proto`, both
>    `NativeMethods.txt`, the input-synthesis grep, the new-URL grep, registry, process calls, file
>    writes, string counts). Measured 2026-12-27 on `0c8a1ffa`: as written.
> 2. Re-count the paste file's characters if any words change (limit 6,000).
>
> No network trace is owed: 1.47 adds no network request.

---

Hello reviewer,

RoRoRo is a launcher that runs several Roblox clients side by side, each
signed in as a different account the user saved. This is v1.47.0.0.
Certification last saw v1.46.0.0, so this is one version's delta. No new
host, no new network request, no new manifest capability, no new plugin
capability, and no input sent to any window.

1. WHAT CHANGED

Several Roblox windows can open only while the app holds a named object
that Roblox's own client also creates. When Roblox creates it first (for
example, a game started outside the app), or the user turned the app's
Multi-Instance switch off, only one Roblox window can open, and a new
launch goes into the window that is already open. This version stops that
from happening without the user knowing:

- NEW: when a game window is open and only one window can open, a launch
  the user clicks shows a warning that says why. The user can let the app
  close Roblox and try again, try again after closing it themselves, turn
  Multi-Instance back on, launch anyway, or cancel. Closing Roblox uses the
  app's existing "close Roblox for me" path from the lock banner and its
  startup notice, which asks first when a game window is open.
- NEW: launching several accounts at once asks once. Launch anyway opens
  one account and the status line counts the rest.
- CHANGED: in that state, the app starts no launch on its own. Auto-rejoin
  waits and tries again later, and a launch a plugin asks for is refused
  with the reason "multi-instance-off" before any client starts.
- CHANGED: in that state, Recycle (stop and relaunch one account) asks
  before it stops anything.
- CHANGED: the lock banner shows only when Roblox holds the name, not when
  another multi-instance tool shares it.
- FIX: turning on streamer mode now hides account names already on screen.
- FIX: two accounts could get the same streamer alias; a repeat now takes
  a number.

PLUGINS (POLICY 10.2.2)

Our 1.45 and 1.46 letters still describe plugins correctly. The only change
is that a plugin's launch request can now be refused for the reason above.
The contract file and the capability list are unchanged. The Store edition
still ships no plugin catalog and no discovery surface.

2. HOW TO SEE IT

This needs a saved account and Roblox running. Start Roblox from its own
shortcut and open a game. Then start the app, choose "Start anyway" on its
startup notice, and click Launch on a saved account: the warning opens.
"Close Roblox for me" asks, closes Roblox, and launches the account. To
see the batch line, use Launch multiple with two or more saved accounts,
then Launch anyway. With no game window open, no warning shows and launches
work as before.

3. NOTHING ELSE MOVED

Measured against the v1.46.0.0 tag on the 1.47 tree, not assumed:

  - Package.appxmanifest, plugin_contract.proto and both NativeMethods.txt
    are unchanged.
  - Network: no new host. In every added line of shipped source the only
    web addresses are the two standard XAML namespaces of the new window.
  - Input synthesis and native calls: in every added line of shipped source
    the count of SendInput, keybd_event, mouse_event, SetWindowsHookEx,
    SendMessage, PostMessage, WriteProcessMemory, OpenProcess, DllImport and
    LibraryImport is zero.
  - Registry: no added line of shipped source touches it.
  - Process starts and ends: none added. The warning reuses the existing
    close-and-retry path.
  - File writes: none added.
  - Text: 17 new English strings and 3 reworded ones, each in the eight
    other languages.

The app still launches the official Roblox client unmodified and injects into
nothing. It is not affiliated with, endorsed by, or sponsored by Roblox
Corporation.

Thank you,
626 Labs LLC
support@626labs.dev
