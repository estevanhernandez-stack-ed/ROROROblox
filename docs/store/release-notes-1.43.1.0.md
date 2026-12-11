# RoRoRo v1.43.1.0: release notes

> **SHIPPED 2026-12-10 on both channels.** The public Store catalog served 1.43.1.0 at 18:48
> CST; the GitHub release went Latest at 18:49 CST with everything below the `---` as its notes,
> unchanged. The owner asked for no change to the copy listed further down. No check on the
> Store build came before the GitHub release this time (packet section 8), so the known issue
> "The reset has not run on the Microsoft Store build" stands as written. The rest of this
> banner is the state on 2026-12-09, before the tag, and is kept as written.
>
> **STAMPED AND BUILT 2026-12-09, NOT SHIPPED.** PR #339 merged as `8691536` that evening and the
> owner gave the release word ("go ahead with the 1.43.1 release"). The version is stamped on
> `chore/release-1.43.1` and three packages are built (`submission-packet-1.43.1.0.md`, section 7).
> No tag and no Store write when this was written. Everything below the `---` is the GitHub
> release's notes, held until the public catalog serves 1.43.1.0.
>
> **COPY APPROVED by the owner 2026-12-09**, then changed in the places listed further down. He was
> told twice that reading those again gated the release, and gave the release word without asking
> for a change. They ship as written unless he says otherwise before the GitHub release is
> published.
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
> **Written at release time, 2026-12-09:** `whats-new-1.43.1.0.md` and its eight sheet blocks, the
> submission packet and the ledger line. In this file: the title and download line, the short list
> in the fenced form the Discord post needs with the two standing lines (quit before a Store
> update, nothing else moved), the pointer to the human-check page, and "Other channels". All of
> that is 1.43's structure with no new claim.
>
> **Known issues were read against this diff, not carried over unread.** Shipped files changed
> since v1.43.0.0 (`git diff --stat v1.43.0.0 -- src ':!src/ROROROblox.Tests'
> ':!src/ROROROblox.PluginTestHarness'` on the stamped tree: 23 files, +1,814 / -10): three new
> files for the sign-in check, the reset and the file's size and date; `MainViewModel.cs`; the
> Roblox line and its window; the Settings page; the setting itself; nine resource files; and the
> two version lines. Nothing in it touches the tray handoff, the startup clean-up, History or the
> translations' existing strings, so every entry in the 1.42.0, 1.42.1, 1.42.2 and 1.43 lists stands
> as published except the "Error Code: 403" entry, which moves to Gone.

---

# RoRoRo v1.43.1.0: Live on the Microsoft Store

**Download:** [RORORO-win-Setup.exe](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/latest/download/RORORO-win-Setup.exe)

RoRoRo 1.43.1 does one thing: when Roblox's own client refuses the sign-in on your PC, RoRoRo
says so and can clear it.

## Short list, for the GitHub release and the Discord post

```
• New: Roblox's "Error Code: 403" on every launch is recognised. RoRoRo tells you it is Roblox on this PC, and one button resets Roblox's saved sign-in and launches again. Games you have open stay open.
• New: a setting, off until you turn it on, runs that reset by itself when no game is open.
• New: a notification by the tray says where the button is when RoRoRo is behind another window.
• Still true: quit RoRoRo before updating from the Store (right-click the tray icon, then Quit).
• Nothing else moved. Accounts, themes, plugins, history and every other setting carry over untouched.
```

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

## If Roblox keeps asking an account to prove it's human

Nothing in this release changes that, and nothing in RoRoRo can pass the check for you. What got
our accounts back, step by step:
[When Roblox keeps asking an account to prove it's human](https://estevanhernandez-stack-ed.github.io/ROROROblox/support/roblox-human-check/).

## Known issues

Everything in the [v1.42.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.0.0),
the [v1.42.1.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.1.0),
the [v1.42.2.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.2.0)
and the [v1.43.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.43.0.0)
still stands, except the items below.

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

## Other channels

Also on the [Microsoft Store](https://apps.microsoft.com/detail/9NMJCS390KWB). The Store build
updates itself through the Store.

A signed sideload MSIX ships with each release for anyone who prefers it. The dev certificate did not
rotate this release, so nobody needs to re-import anything.

**If you only ever installed from the Store,** your saved accounts and settings live inside the app's
own package folder, and uninstalling RoRoRo removes them. If you've ever run the direct download on
that PC, they live in `%LOCALAPPDATA%\ROROROblox` and survive an uninstall. The privacy policy
explains how to tell which one you have.

## Issues, ideas

[Open an issue](https://github.com/estevanhernandez-stack-ed/ROROROblox/issues): bugs, requests,
anything that reads wrong. [Privacy policy](https://github.com/estevanhernandez-stack-ed/ROROROblox/blob/main/docs/PRIVACY.md).

**Full Changelog**: https://github.com/estevanhernandez-stack-ed/ROROROblox/compare/v1.43.0.0...v1.43.1.0
