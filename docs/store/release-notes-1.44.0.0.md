# RoRoRo v1.44.0.0: release notes

> **SHIPPED 2026-12-11** (Store live 07:15 CST, GitHub Latest 07:16 CST). Written as prepared: Built on `spec/now1-say-why-not-landed` (Roadmap Now 1).
> The owner asked for the release and the Store submission on 2026-12-11 ("run the fully
> autonomous store flow"), pre-approved the drafted copy, and asked that the submission be left
> unpublished if it certifies, in case the privacy page needs a change. He has not read this file.
> Everything below the `---` is the GitHub release's notes, held until the Store is live and he
> says so.
>
> **What is measured, from Roblox's client logs on the owner's PC, real accounts, 2026-12-08 to
> 12-10** (`docs/cart-runs/2026-12-10-say-why-not-landed/known-answers.md`):
> - **The case this answers.** 12-09: an account met Roblox's human check mid-session at 17:50
>   CST, nobody was there, Roblox disconnected the client with code 278 at 17:55, and the dead
>   window sat until 21:04. RoRoRo showed nothing for those 3 h 9 min.
> - **The lines it reads held against every launch with a known outcome:** the join refused
>   behind the check, the check on screen, the disconnect with Roblox's code. A lost connection
>   has one case.
> - **A replay of the built reader over that week's 39 real logs** named the three sessions
>   correctly and said nothing for the other 36.
>
> **What is tests only: all of the behaviour.** No real check has happened with this build
> running, and none was staged (the owner's standing rule). The row, the badge, the alert, the
> holds and the offer have run against fixtures cut from the real logs and in the real window
> with made-up accounts. Suite on the branch: 4,850 unit + 27 harness, 0 failed. 85 deliberate
> breaks of a stated guarantee were tried across the five built items; each one now fails a test
> or was a redundant guard.
>
> **Built without the owner's pick on the mock.** The row follows the four choices the mock
> recommended. The held submission is his chance to change them.
>
> **Translation verifier:** the 14 new strings in eight languages, 112 pairs, judged at `5a07e6b`:
> 106 approve. One fix taken (the French offer now reads "Désormais, lancer ce compte en suivant").
> Five overruled: four ask for "Mensch-Prüfung" where the German says "Bot-Prüfung", the natural
> German name for the same check; one asks the Russian banner clause to break the pattern its
> sibling clauses use. Recorded in `submission-packet-1.44.0.0.md`.
>
> **Known issues were read against this diff, not carried over unread.** Shipped files changed
> since v1.43.1.0 (`git diff --shortstat v1.43.1.0 -- src ':!src/ROROROblox.Tests'
> ':!src/ROROROblox.PluginTestHarness'` before the stamp: 30 files, +2,634 / -36): six new files
> (the log reader's four classes, the History word, the row's wording), the account row and its
> view models, auto-rejoin's monitor, the alert's wording, the History page and its store, the
> plugin launch refusal, nine resource files. Nothing in it touches the tray handoff, the startup
> clean-up, the sign-in reset or any existing string. Two earlier entries change and are listed
> below; every other entry in the 1.42.0 to 1.43.1 lists stands as published.

---

# RoRoRo v1.44.0.0

**Download:** [RORORO-win-Setup.exe](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/latest/download/RORORO-win-Setup.exe)

RoRoRo 1.44 tells you why an account is not in its game: Roblox stopped it at a human check,
refused its join, disconnected it or lost the connection. It says so on the account's row while
the window is still open.

## Short list, for the GitHub release and the Discord post

```
• New: when Roblox stops an account at its human check, the account's row says so right away and tells you where to clear it: the Roblox app on your phone.
• New: when Roblox disconnects an account, the row shows Roblox's own code and says if a human check went unanswered first. History keeps it.
• New: the dropped-out alert says why, and goes out when the check appears, not when the window finally closes.
• New: RoRoRo will not launch an account by itself while it is stopped at a check. Auto-rejoin, Launch multiple and plugins leave it alone. Your own click on Launch still works.
• Still true: quit RoRoRo before updating from the Store (right-click the tray icon, then Quit).
• Nothing else moved. Accounts, themes, plugins, history and every other setting carry over untouched.
```

## New

**The row says what happened.** Until now an account that Roblox stopped just sat there. The
window stayed open, presence could still say "in a game", and you found out hours later. On
2026-12-09 one of ours sat dead for three hours that way. Now the row reads one of these:

- **Stopped at a human check.** Roblox's check page is on screen in that client. Under it:
  "Clear it in the Roblox app on your phone."
- **Disconnected by Roblox (278).** Roblox dropped the client. The number is Roblox's own code.
  If a human check came first, the row adds "The human check went unanswered." If the dead window
  is still up, it says "The window is still open."
- **Roblox refused this join.** Roblox turned the join down and drew no check page.
- **Lost connection to the game.** Not a check. Roblox lost the game server.

RoRoRo checks about every 30 seconds while a client runs.

**A new badge: Human check.** It joins Session expired, Needs verification and Limited by Roblox.
Click it for the steps that got our accounts back. The compact view shows it too.

**The alert says why, and says it sooner.** If you use the dropped-out alert, it now reads "is
stopped at a human check" or "Roblox disconnected it (278)", wherever you get your alerts:
Windows, Discord or your phone. It goes out when the check appears. Before, it waited for the
window to close, which could be hours.

**RoRoRo will not launch into a check by itself.** While an account is stopped like this:

- Auto-rejoin holds it. It used to relaunch up to three times an hour, straight back into the
  check.
- Launch multiple and Squad Launch leave it out and the banner says how many.
- A plugin's launch is refused.

Your own click on Launch always goes through. That launch is how you find out the phone cleared
it. The first time the account joins a game, all of this lifts.

**An offer to launch by following.** Under a human check, an alt's row offers "Launch this
account by following from now on". That turns on the follow option the account already has in
its right-click menu. It is set only if you click, and it is offered once per run of checks.

**History keeps the reason.** The session's row in History says what ended it.

**How it knows.** Roblox's own client writes a log file on your PC. RoRoRo reads it, read-only,
while a client it started is running. It never presses, holds, clicks or types in the Roblox
window, and it cannot pass the check for you. Nothing new is sent anywhere. The
[privacy policy](https://github.com/estevanhernandez-stack-ed/ROROROblox/blob/main/docs/PRIVACY.md)
says exactly what is read and what is kept.

## If Roblox keeps asking an account to prove it's human

RoRoRo now tells you when it happens. It still cannot pass the check. What got our accounts back,
step by step:
[When Roblox keeps asking an account to prove it's human](https://estevanhernandez-stack-ed.github.io/ROROROblox/support/roblox-human-check/).

## Known issues

Everything in the [v1.42.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.0.0),
the [v1.42.1.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.1.0),
the [v1.42.2.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.2.0),
the [v1.43.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.43.0.0)
and the [v1.43.1.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.43.1.0)
still stands, except the items below.

**Changed from the 1.42.0 list**

**"A verification page that appears mid-game is recovered late."** RoRoRo still cannot recover
it: the check is yours. But from 1.44 the row and the alert say so within about 30 seconds of the
check appearing, instead of up to 20 minutes later.

**"None of the three health badges has been seen on a real account."** There are five now. The
new one, Human check, has not been seen on a real account either.

**New in 1.44**

**None of this has met a real human check yet.** It was built from three days of Roblox's logs on
one PC and one game, and tested against pieces cut from those logs. Nobody stages a check on
purpose. The first real one is the proof. If your row says nothing while Roblox is showing you a
check, open an issue and attach a diagnostics bundle.

**If Roblox changes what it writes in its log, the row goes quiet.** It says nothing rather than
guess. Everything else keeps working.

**Only code 278 has been seen,** and only after an unanswered check. Any other code shows as its
number, with no meaning attached.

**In a burst of launches, a refused join may not be shown.** A Roblox log names its account only
once the client joins a game. When several accounts launch within seconds and one is refused
before it ever joins, RoRoRo cannot always tell whose log it is. It then shows nothing for it.

**A launch Roblox hands to its background client may not show a refused join either,** for the
same reason. Once that client joins a game, later events are shown.

**The row forgets when RoRoRo restarts.** The reason is kept in History, not on the row.

**The row was built on four layout choices nobody picked.** A mock offered them and the release
was asked for first. If they change, a later version changes the look, not what is read.

## Compatibility

**No migration.** Your accounts, notes, history and settings carry over. History rows from before
1.44 simply have no reason on them.

**Network:** no new host and no new request.

**New on your PC:** nothing new is written outside RoRoRo's own folder. `session-history.json`
gains two optional fields on a row. RoRoRo reads Roblox's client logs in
`%LOCALAPPDATA%\Roblox\logs` while a client it started runs; it never changes that folder.

**Plugins:** the plugin contract did not change. A plugin's launch can now be refused with the
reason `human-check-pending`.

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

**Full Changelog**: https://github.com/estevanhernandez-stack-ed/ROROROblox/compare/v1.43.1.0...v1.44.0.0
