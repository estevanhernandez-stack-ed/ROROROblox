# RoRoRo v1.43.1.0: release notes

> **COPY APPROVED by the owner 2026-12-09. NOT STAMPED, NOT SHIPPED.**
> No version bump, no tag, no Store submission. Written from the branch `spec/1.43.1-signin-reset`
> (four build commits on `8efd77e`), which is not merged.
>
> **What is measured, from Roblox's client log on the owner's PC, real accounts:**
> - **The refusal, three times** (2026-12-02, 12-07, 12-09). On 12-09: Windows booted at 07:10:15
>   CST, Roblox's own login-start client was refused at 07:12:44 before RoRoRo ran, and three
>   launches of one account each logged 403 on `auth.roblox.com/v1/authentication-ticket/redeem`
>   0.39 to 0.53 s into the client's life. A restart did not clear it.
> - **The rename, by hand, twice** (12-07 07:43, 12-09 07:27). Every Roblox process ended,
>   `RobloxCookies.dat` renamed aside, one launch: sign-in accepted, Roblox wrote a new file two
>   seconds later. No restart, no reinstall.
> - **From inside the Store package's container**, a stand-in process (`cmd.exe`) renamed a probe
>   file in place (12-09). The file and its folder were made minutes earlier under
>   `%LOCALAPPDATA%` from an ordinary shell. Not RoRoRo's own process, not Roblox's file.
>
> **The built flow, in a staged run** (12-09, 14:44 to 14:55, the refused file put back by rename;
>   record in `docs/cart-runs/2026-12-09-roblox-signin-reset/live-run.md`): two refused sign-ins,
>   both recognised; the button's reset cleared the second and the relaunch signed in. A by-hand
>   reset that left a game open cleared the first.
>
> **The reset that leaves games open** (the owner's ruling, 2026-12-09, built the same day): with
>   a game window open the first click ends only the refused client. Two live trials: the
>   by-hand reset above, and the built button, pressed by the owner at 16:09 on 12-09 with one
>   of his games open. The game stayed and the account signed in 5 s after the click.
>
> **The automatic reset, once** (12-09, 16:35, the setting on, no game open): recognised, reset
>   and signed in with no click, 14 s after the launch. Both are in the second table of
>   `live-run.md`.
>
> **What is tests only:** the no-loop latch, the second reset the gentle one falls back to, and
> the notification (built after that day's two refused sign-ins were spent). Suite on the
> branch: 4,651 unit + 27 harness, 0 failed.
>
> **Changed after the owner approved the copy, for him to read again:** the first known issue
> under "New in 1.43.1", which said the button had not met the error; and, for the gentle reset,
> the first line of the short list, the paragraphs "One button clears it" and "If closing
> everything", and the known issue "The reset that keeps your games open". And, after the second
> sitting and for the notification (12-09, evening): the third line of the short list, the
> paragraph "A notification points at it", and the two known issues that count how often the
> reset has worked.
>
> **Not done, and said so in the known issues:**
> - A reset on the packaged build, and on the direct download.
> - A second PC.
>
> **Translation verifier:** nineteen strings in eight languages, 152 pairs, judged at
> `d1c60b3`: 151 approve, 1 to revise. The notification's two strings are 16 of 16 approve.
> The one flag is the finding overruled on 2026-12-09, this time raised for Indonesian: the
> setting's description says "Roblox window" where the English says "Roblox game window".
>
> **Still to write at release time:** the what's-new text and its eight sheet blocks, the
> submission packet, the ledger line, and the full known-issues list carried from 1.43 (only the
> entries that change are below).

---

RoRoRo 1.43.1 does one thing: when Roblox's own client refuses the sign-in on your PC, RoRoRo
says so and can clear it.

## Short list, for the GitHub release and the Discord post

- **New:** "Error Code: 403" on every launch is recognised. RoRoRo tells you it is Roblox on this
  PC, and one button resets Roblox's saved sign-in and launches again. Games you have open
  stay open.
- **New:** a setting, off until you turn it on, that runs that reset by itself when no game is
  open.
- **New:** a notification by the tray says where the button is when RoRoRo is behind another
  window.

## New

**RoRoRo recognises Roblox's "Error Code: 403" at sign-in.** Roblox's client sometimes refuses its
own sign-in on a PC. Every account gets the same dialog, "Error Code: 403. An error was encountered
during authentication," launched from RoRoRo or from a browser, and restarting Windows does not
clear it. Until now RoRoRo said nothing: the client opened, showed the dialog and closed. Now the
line at the top of the window reads "Roblox refused the sign-in on this PC (Error 403)."

**One button clears it, and your games stay open.** "Reset Roblox's sign-in" closes the one
Roblox client that was refused, sets Roblox's saved sign-in file aside, and launches your account
again. Games you have open keep running. If Roblox still refuses the sign-in, the line says so and
the button changes to "Close 3 Roblox windows and reset": that second reset closes every Roblox
client first. Roblox makes a new file at its next sign-in. RoRoRo renames that file and nothing else. It never opens, reads, copies or deletes it,
and your saved accounts in RoRoRo are not touched. The set-aside copy stays in
`%LOCALAPPDATA%\Roblox\LocalStorage` as `RobloxCookies.dat.rororo-aside`; delete it whenever you
like.

**A notification points at it.** Roblox's error box sits in front, and the fix is in RoRoRo's
window behind it. So when RoRoRo is not the window in front, one notification by the tray says
Roblox refused the sign-in and names the button. Click it and RoRoRo comes forward. It resets
nothing by itself, it shows once per refusal, and it uses the alert sound you picked. It is not
one of the alerts in Settings, so muting an account does not silence it.

**It can run by itself, if you say so.** After a reset that worked, the line offers "Do this
automatically next time." The same switch is in Settings: "Reset Roblox's sign-in automatically
when no game is open." It is off until you turn it on. With it on, RoRoRo resets without asking
only while no Roblox game window is open. With a game open it still waits for your click.

**If closing everything and resetting does not clear it either, RoRoRo says so and stops.** It
does not reset again on its own.
Reinstalling Roblox cleared it the one time the smaller fix was not tried.

## Known issues

**Gone in 1.43.1**

**"Error Code: 403. An error was encountered during authentication" on every launch.** RoRoRo now
recognises it and offers the reset above. The steps the 1.43 notes gave by hand are what the
button does.

**New in 1.43.1**

**The reset has been proven on one PC.** Renaming the file by hand cleared the error twice.
RoRoRo's own reset cleared it three times, in tests that put the refused file back: the button
with no game open, the button with a game open, and the automatic setting. If it does not
clear it for you, the line will say so; open an issue and attach a diagnostics bundle.

**Why Roblox gets into this state is not known.** In two of the three times it was seen, the last
account signed in on the PC was one Roblox had been asking to prove it was human. That is a
pattern, not a cause. RoRoRo now logs when Roblox's saved sign-in file was last written, at each
launch, so the next time can be traced.

**The reset that keeps your games open has worked twice.** Once by hand and once through the
button, with one game open each time. If it does not clear the error for you, the button
offers the reset that closes every Roblox window, which has cleared it four times out of
four. The automatic setting still only runs with no game open.

**The reset has not run on the Microsoft Store build.** A test from inside the Store package
renamed a file in place the way the reset does. The first real reset on a Store install is the
proof.

## Compatibility

**No migration.** Your accounts, notes, history and settings carry over.

**Network:** no new host and no new request.

**New on your PC:** one file RoRoRo may leave in Roblox's folder,
`RobloxCookies.dat.rororo-aside`, and only after a reset. RoRoRo reads the size and date of
Roblox's saved sign-in file at each launch and writes them to its own log; it never reads what is
in the file. The privacy policy has the details.

**Plugins:** the plugin contract did not change.

**Updating from the Store:** quit RoRoRo first (right-click the tray icon, then Quit). An update that
lands while RoRoRo is running can fail to install.

## Issues, ideas

[Open an issue](https://github.com/estevanhernandez-stack-ed/ROROROblox/issues): bugs, requests,
anything that reads wrong. [Privacy policy](https://github.com/estevanhernandez-stack-ed/ROROROblox/blob/main/docs/PRIVACY.md).

**Full Changelog**: https://github.com/estevanhernandez-stack-ed/ROROROblox/compare/v1.43.0.0...v1.43.1.0
