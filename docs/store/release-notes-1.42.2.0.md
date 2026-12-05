# RoRoRo v1.42.2.0: release notes

> **PREPARED 2026-12-05 on `docs/release-1.42.2`, NOT SHIPPED.** One change on top of v1.42.1.0: a
> launch that 1.42.1 held is given a fresh Roblox tray client instead (PR #321, `fix/tray-swap`).
> Everything below the `---` is the GitHub release's notes.
>
> **What is measured, from RoRoRo's own log on the owner's PC, real accounts, ordinary use:**
> - Six launches got a fresh tray client on the release code (a dev build of `fix/tray-swap`) between
>   2026-12-03 23:10 and 2026-12-05 09:18, across five accounts. In all six Roblox's record named the
>   fresh client 3.7 to 4.2 s after the launch line, the old one was ended as a client the record no
>   longer names, and the launch was adopted 9.4 to 10.3 s after the launch line. An ordinary handoff
>   in the same log is adopted 5.5 to 6.1 s after it. That difference is the "about four seconds".
> - In the same span: one owner-path adoption (2026-12-04 09:26), no held launch, no swap that failed.
> - Before that, two swaps on the throwaway spike build (2026-12-03 21:33 and 21:49), recorded in
>   `docs/decisions.md`.
>
> **Not done, and said so in the known issues:**
> - Two launches racing for one tray client: tests only (`TraySwapLaunchTests`).
> - A swap that fails and falls back to the hold: tests only (`TraySwapperTests`, `TraySwapLaunchTests`).
> - The packaged build. The sideload MSIX cannot be installed beside the Store build, so the first
>   packaged run is the Store build after certification. **Check it before the GitHub release is
>   published, and rewrite the "measured on a development build" item below with the result.**
> - A Roblox update day (owed since v1.41).
>
> **Known issues were re-verified against this diff, not carried over unread.** Shipped files changed
> since v1.42.1.0 (`git diff --stat v1.42.1.0..4a97b66 -- src ':!src/ROROROblox.Tests'
> ':!src/ROROROblox.PluginTestHarness'`, 4 files, +401 / -19): `Core/Diagnostics/TraySwapper.cs` (new),
> `MainViewModel.cs` (the launch path and the handoff gate), `AppStorageDefender.cs` (a read of the
> stored name, and the test-only path override), `App.xaml.cs` (one registration). No resx, manifest,
> proto or NativeMethods change.
>
> - **Dropped:** "only that account can launch next"; "a background Roblox client RoRoRo cannot name
>   holds every launch"; "Roblox restarts its background client on its own" (the reason for this
>   release); the line under Updating from the Store that the first launch after an update may be held.
> - **Rewritten:** the held launch (now the fallback, not seen since the swap went in); the adoption
>   count; what a handed-off launch showed (one check on a swapped launch, name not recorded).
> - **Carried as written:** the unreadable tray note, the tray note's layout, "Sign in again" not seen
>   on a real account, the hour to notice a lifted refusal, the named stale notice, the health badges.
>   `TrayHandoff.cs`, `TrayOwner.cs` and `AccountBackoff.cs` did not change.
> - **New:** the four seconds, launches into a tray client taking turns, the two things not seen
>   live, the build the measurements came from.
>
> **Also in this diff, not user-facing:** the test suite no longer writes fixture names into Roblox's
> real `appStorage.json` (`AppStorageTestIsolation`, `docs/decisions.md` 2026-12-03).

---

# RoRoRo v1.42.2.0: Live on the Microsoft Store

**Download:** [RORORO-win-Setup.exe](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/latest/download/RORORO-win-Setup.exe)

## Short list, for the GitHub release and the Discord post

```
• Changed: 1.42.1 held a launch when the helper Roblox keeps in the background carried another account's name. RoRoRo now starts a fresh helper for the account you picked, and the launch goes through, about four seconds later than usual.
• Fixed: Roblox restarts its helper on its own from time to time, and 1.42.1 then held every launch until you closed every Roblox window. Those launches go through now.
• What that means day to day: launch any account next. No more "launch that same account first".
• If RoRoRo cannot set up the fresh helper, it still holds the launch and the line at the top of the window says so.
• Quit RoRoRo before updating from the Store: right-click the tray icon, then Quit.
• Nothing else moved. Accounts, themes, plugins, history and every other setting carry over untouched.
```

## Changed

**A launch that 1.42.1 held now goes through.** When one account's game closes, Roblox keeps a
background client behind, and it hands the next launch to it. That client shows the account name it
loaded when it started, so 1.42.1 let only the account whose game left it use it and held everyone
else. RoRoRo now replaces it instead: it starts a fresh background client after it has written the
name of the account you picked, waits for Roblox to switch over to the fresh one, and sends your
launch there. Roblox does the same swap to itself on a timer.

The account whose game left the background client still launches straight into it, as in 1.42.1.

What this means day to day: launch any account next. A launch that gets a fresh background client
takes about four seconds longer than one that does not.

## Fixed

**After Roblox restarted its own background client, every launch was held.** Roblox restarts that
client on a timer, with your games still running. RoRoRo could not tell whose name the restarted
one carried, so 1.42.1 held every launch, with no account named, until you closed every Roblox
window. Those launches get a fresh background client now, like any other.

## If Roblox keeps asking an account to prove it's human

Nothing in this release changes that, and nothing in RoRoRo can pass the check for you. What got
our accounts back, step by step:
[When Roblox keeps asking an account to prove it's human](https://estevanhernandez-stack-ed.github.io/ROROROblox/support/roblox-human-check/).

## Known issues

Everything in the [v1.42.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.0.0)
and the [v1.42.1.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.1.0)
still stands, except the items below.

**Gone in 1.42.2**

**"Only that account can launch next."** Any account can.

**"A background Roblox client RoRoRo cannot name holds every launch."** It is replaced.

**"Roblox restarts its background client on its own", and the hold that followed.** Fixed above.

**"After the update the first launch may be held."** It gets a fresh background client.

**New in 1.42.2**

**A launch that gets a fresh background client takes about four seconds longer.** Measured on six
launches on one PC: about 10 seconds from the click to RoRoRo following the game, against about 6.

**Launches into a background client take turns.** A second launch waits for the one ahead of it to
settle, for up to a minute. If the one ahead is still on its way in after that, the second launch is
held and the line at the top of the window names the account ahead of it.

**Two launches racing for one background client have not been seen live.** The turn-taking is
covered by tests only.

**A fresh background client that fails has not been seen live.** If RoRoRo cannot read where Roblox
is installed, cannot start the fresh client, or Roblox does not switch over to it within 20 seconds,
the launch is held as in 1.42.1 and the line at the top of the window says so. A fresh client Roblox
never switched to is closed before the next launch. Covered by tests only.

**The fresh background client was measured on a development build.** Six launches on one PC between
2026-12-03 and 2026-12-05, all six went through. The Store build and the direct download run the
same code. Neither had been run when this release went to certification.

**Changed from the 1.42.1 list**

**A held launch is now the fallback, not the rule.** None has been seen since the change went in.

**Adoption of a launch Roblox hands to its background client** was seen 24 times on one PC between
2026-11-30 and 2026-12-05. Seven were on this release's code: six into a fresh client, one into the
client the account's own game had left.

**What a handed-off launch shows when Roblox asks for its human check.** In 1.42.0 the check came up
under the name the background client had already loaded (seen three times on 2026-12-03). With a
fresh client, one launch was asked for the check, on 2026-12-04, and nobody recorded the name it
showed. The fresh client starts only after RoRoRo has read back the launching account's name from
Roblox's stored identity. Whether a wrong name is why the check loops on a PC, or why Roblox flags
accounts, is still not established.

## Compatibility

**No migration.** Your accounts, notes, history and settings carry over.

**Network:** no new host and no new request.

**New on your PC:** RoRoRo now starts Roblox's own client in its background mode
(`RobloxPlayerBeta.exe --launch-to-tray`, from the Roblox install that is already running). It is
the command Roblox runs itself. Before it does, RoRoRo reads the account name in Roblox's stored
identity file, which it has written before a launch since v1.4.2.

**Plugins:** the plugin contract did not change. A launch a plugin asks for gets a fresh background
client the same way.

**Updating from the Store:** quit RoRoRo first (right-click the tray icon, then Quit). An update that
lands while RoRoRo is running can fail to install.

**Building from source:** the test suite no longer writes test account names into Roblox's real
stored identity file. Before this release it did, on every run.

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

**Full Changelog**: https://github.com/estevanhernandez-stack-ed/ROROROblox/compare/v1.42.1.0...v1.42.2.0
