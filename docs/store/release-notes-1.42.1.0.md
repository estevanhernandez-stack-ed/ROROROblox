# RoRoRo v1.42.1.0: release notes

> **SHIPPED 2026-12-05, both channels.** Tag `v1.42.1.0` on `1f9e807`. The public catalog
> (`displaycatalog`) served 1.42.1.0 for x64 and arm64 at the 02:46:34 CST poll; the GitHub release was
> published as Latest at 06:57 CST. A hotfix on v1.42.0.0 for two things seen live the morning 1.42
> published, prepared 2026-12-03 on `fix/1.42.1-hotfix`. Everything below the `---` is the GitHub
> release's notes. The tray restart item under "New in 1.42.1" was added on 2026-12-05, on the owner's
> word, before publishing; it is not in the Store's What's new.
>
> **Edited 2026-12-05, after publishing:** the steps under "If Roblox keeps asking an account to prove
> it's human" were replaced with the order from the rewritten support page (PR #323), in the published
> release and here.
>
> **Rewritten 2026-12-03 15:50 to the measured mechanism.** The first draft said a launch "could
> open as the wrong account". That was not shown and is no longer claimed. What is measured: a launch
> Roblox hands to a background client that was already running comes up under the name that client
> had stored, so Roblox's human check is drawn under another account's name. Seen three times on one
> PC, two of them captured; in both cases with log data the name was the one RoRoRo's stamp line
> reported as `was`. In a test where Roblox did not ask for the check, the same kind of launch signed
> in as the account launched. The hold is the fix and stays. The held-launch sentence in the app
> ("Roblox would have opened it as {0}") is kept as verified: it describes what the user would see.
> See the three 2026-12-03 entries at the end of `docs/decisions.md`.
>
> **Done 2026-12-03:**
> - Live pass of the held launch on the owner's PC, dev build, 12:36 to 12:41. Two accounts stopped
>   with RoRoRo's Stop (each left a background Roblox client). Launching the one that did not own the
>   client Roblox's record named was held: the log says why, the line at the top read "That launch was
>   held: Roblox would have opened it as ELeonDog. Launch ELeonDog first, or close every Roblox
>   window.", and no ticket was asked for. Launching the owner was adopted and joined as the owner
>   (`userid:` in Roblox's log). Launching the other account then got a fresh client and joined as
>   itself, in the same server.
> - `ci.yml` green on `main` at `21e2dd3` (run 47160531051: guards, x64, arm64).
> - Translation verifier on the four new keys, six languages, both review shapes, at commit `944bb18`:
>   22 of 24 approved, 2 sent back (pt-BR "segurado" in both held-launch lines, now "suspenso").
>   Minor findings taken: fr "retenu" to "suspendu" and "sous un autre utilisateur"; pl badge word
>   "Zaloguj się ponownie".
> - Verifier run again at `910f8d4`, both review shapes: 24 of 24 approved, none sent back. Four minor
>   findings left as they are: in fr and ru the two held-launch lines address the reader informally
>   and the status line formally. Each matches its shipped neighbours (`RobloxLine_StaleHandoff` is
>   informal in both languages, `Shell_Status_Limited` formal), so changing them would split a family.
>
> **Known issues were re-verified against this diff, not carried over unread.** Shipped files changed
> since v1.42.0.0 (`git diff --name-only v1.42.0.0..21e2dd3 -- src ':!src/ROROROblox.Tests'
> ':!src/ROROROblox.PluginTestHarness'`, 18 files): `TrayOwner.cs` and `ProcessParent.cs` (new),
> `TrayHandoff.cs`, `RobloxProcessInfo.cs`, `RobloxRunningProbe.cs`, `AccountBackoff.cs`,
> `AccountSummary.cs`, `MainViewModel.cs`, `RobloxNoticeResolver.cs`,
> `MainViewModelLaunchInvokerAdapter.cs`, `App.xaml.cs` (wiring) and the seven `Strings*.resx`.
>
> - **Rewritten:** the tray adoption item (now owner-only, and seen nine times on one PC); "no launch
>   is refused" in the tray-note item (a launch can now be held, and an unreadable note leaves the
>   wrong-user launch possible); the refused-account pause (a "Sign in again" row cannot launch); the
>   named stale notice (raised on a real crash 2026-12-03); the health badges (Limited was raised on
>   two real accounts 2026-12-03).
> - **Dropped:** none.
> - **Carried as written:** every other v1.42 item. `TrayHandoff.cs` changed only to carry the tray
>   client's parent and start time; the plan it makes is the same, so the update-day item stands.
> - **New:** the held launch not seen live, a tray client RoRoRo cannot name (an outside game, or one
>   left before RoRoRo restarted), the relaunch-first limit, and the open question of cause.

---

# RoRoRo v1.42.1.0: Live on the Microsoft Store

**Download:** [RORORO-win-Setup.exe](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/latest/download/RORORO-win-Setup.exe)

## Short list, for the GitHub release and the Discord post

```
• Fixed: after you closed or stopped one account's game and launched a different account, Roblox could run the new launch in a helper it keeps in the background, and its "prove you're human" check then showed the wrong account's name. RoRoRo now holds that launch, and the line at the top of the window says which account to launch first.
• What that means day to day: after one account's game closes while others keep running, launch that same account next, or close every Roblox window first.
• Changed: an account Roblox keeps refusing now says "Sign in again", and Launch opens the sign-in instead of trying a join that can only fail.
• Quit RoRoRo before updating from the Store: right-click the tray icon, then Quit.
• Nothing else moved. Accounts, themes, plugins, history and every other setting carry over untouched.
```

## Fixed

**A launch could come up under another account's name.** In 1.42.0, if you closed or stopped one
account's game and then launched a different account, Roblox ran the new launch in the background
client the first game left behind. That client had already loaded the first account's name. When
Roblox then asked you to prove you're human, the check was drawn under the wrong account's name,
inside a window RoRoRo titled with the account you picked. RoRoRo now checks whose game left Roblox's
background client. If it is not the account you are launching, RoRoRo holds the launch and the line at
the top of the window says who to launch first.

What this means day to day: after one account's game closes while your other accounts keep running,
launch that same account next, or close every Roblox window first. Any other account is held until
you do one of those.

**An account Roblox keeps refusing now says "Sign in again."** It used to say "Limited by Roblox —
re-capture or wait", and Launch still tried a join that could only fail. Now, once Roblox has refused
the account, RoRoRo has waited five minutes and Roblox has refused it again, the row says to sign in
again and Launch opens the sign-in.

## If Roblox keeps asking an account to prove it's human

This is what got our accounts back, measured on eight accounts on one PC:

1. Stop launching that account. Trying again on the PC gets you nothing.
2. Open the Roblox app on your phone as that account, join any game, and pass the Press and hold
   check there.
3. If the phone asks again too, wait and try the phone later. For us that meant the next morning.
4. Then launch the account from RoRoRo.

Sign the account in again only if its row says **Sign in again**. An account that got back in can
be asked again later.

Step by step: [When Roblox keeps asking an account to prove it's human](https://estevanhernandez-stack-ed.github.io/ROROROblox/support/roblox-human-check/).

*Updated 2026-12-05. These notes first said to sign in again as step one; two more days of
measurements changed the order.*

## Known issues

Everything in the [v1.42.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.0.0)
still stands, except the items below.

**New in 1.42.1**

**After one account's game closes while others run, only that account can launch next.** Launching it
uses Roblox's background client up. Closing every Roblox window also clears it. Any other launch is
held, and the line at the top of the window says so. Stopping an account from RoRoRo counts as closing
its game: to swap one account for another, close every Roblox window, or launch the stopped one first.

**The held launch was seen live once, on one PC, on 2026-12-03.** With two accounts stopped, the one
stopped last had to be launched first: launching the other was held once, then went through after it.

**A background Roblox client RoRoRo cannot name holds every launch until you close every Roblox
window.** That happens when the game that left it was started outside RoRoRo, and when RoRoRo was
restarted after the game closed: RoRoRo remembers whose game left a client only while it stays open.

**Roblox restarts its background client on its own from time to time.** After it does, a launch can
be held with no account named until every Roblox window is closed. The next update removes the wait.

**If RoRoRo cannot read Roblox's tray note, it cannot see a handoff coming.** In that case a launch
could still come up under another account's name. It has not happened: the note has been readable on every Roblox
version tried. A Roblox change to the note's layout would cause it.

**What a handed-off launch did in 1.42.0, as far as it was measured.** Roblox's human check came up
under the name the background client had already loaded: seen three times on one PC on 2026-12-03,
the wrong account's name in two of them. In a test where Roblox did not ask for the check, the launch
signed in as the account that was launched. Who the window is signed in as while the check is up is
not established. Whether the wrong name is why the check loops on a PC, or why Roblox flags accounts,
is not established either.

**"Sign in again" has not been seen on a real account,** and a row that says it cannot launch until
you sign it in again or Roblox answers one of RoRoRo's checks.

**Changed from the 1.42.0 list**

**A launch Roblox hands to its tray client is adopted only for the account whose game left that
client.** Adoption itself was seen nine times on one PC between 2026-12-01 and 2026-12-03.

**RoRoRo reads Roblox's tray note from a layout measured on two Roblox versions.** If Roblox changes
it, RoRoRo keeps every idle tray client until we catch up, and see "cannot read" above.

**When Roblox stops refusing an account, RoRoRo can take up to an hour to notice on its own.** Signing
it in again or opening its panel checks within a minute. Launching checks too, unless the row already
says "Sign in again".

**The notice that names accounts was raised on a real crash on 2026-12-03.** RoRoRo's log shows the
named form. Nobody recorded seeing it on screen.

**"Limited by Roblox" was raised on two real accounts on 2026-12-03.** Session expired and Needs
verification still have not been seen on a real account.

## Compatibility

**No migration.** Your accounts, notes, history and settings carry over.

**Network:** no new host and no new request. A held launch and a "Sign in again" row each send less:
no ticket is asked for.

RoRoRo now also reads, for each running Roblox client, which process started it. It is read from
Windows, on your PC, and goes nowhere.

**Plugins:** the plugin contract did not change. A plugin's launch for a "Sign in again" account is
answered with a failure that says to sign it in again.

**Updating from the Store:** quit RoRoRo first (right-click the tray icon, then Quit). An update that
lands while RoRoRo is running can fail to install. After the update, RoRoRo cannot name a background
Roblox client left from before it restarted, so the first launch may be held until every Roblox
window has been closed once.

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

**Full Changelog**: https://github.com/estevanhernandez-stack-ed/ROROROblox/compare/v1.42.0.0...v1.42.1.0
