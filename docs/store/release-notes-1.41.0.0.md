# RoRoRo v1.41.0.0: release notes

> **SHIPPED 2026-11-29, both channels.** Tag `v1.41.0.0` on `92ebc9d`; GitHub release published as
> Latest at 06:29 CST. **Store live 2026-11-29.** The Store certified submission 1152921505702529761, and the public
> catalog (`displaycatalog`) served 1.41.0.0 for x64 and arm64 between 05:51 and 05:56 CST. The tag
> and GitHub release follow, and Este ruled the release ships without checklist item 15's three
> update-day runs (`docs/decisions.md`, 2026-11-29). This was drafted from
> `git log v1.40.0.0..release/v1.41.0.0` (56 commits), the cycle's spec and smoke record
> (`docs/cycles/2026-11-26-roblox-feeds/`, `docs/store/smoke-2026-11-26-roblox-feeds.md`) and the
> shipped What's new (`whats-new-1.41.0.0.md`). Everything below the `---` is the GitHub release's notes.
>
> **Known issues were re-verified, not carried over unread.** I read v1.40's list against the shipped
> files changed in this diff (`git diff --name-only v1.40.0.0..release/v1.41.0.0 -- src
> ':!src/ROROROblox.Tests' ':!src/ROROROblox.PluginTestHarness'`, 50 files). Besides the new feeds
> code, the diff touches `DisplayDate.cs` (adds a month-year format, nothing removed),
> `KnownIssuesNoticeModel.cs` (the known-issues notice now shares the Roblox line), `MainWindow.xaml`
> (that line), `ThemeBuilderWindow.xaml` (the button-row fix) and `SettingsPage.xaml` (the new
> switch).
>
> - **Rewritten:** "The Store update check has not been run on a Store-installed build". 1.41 is the
>   first release that check can find. Nobody has reported seeing it yet.
> - **Dropped:** none. No v1.40 item is fixed by this diff.
> - **Carried as written:** every other v1.40 item. The diff doesn't touch the files behind them.
> - **New:** the update notice and the batch fix on a real Roblox update day (checklist item 15,
>   runs 1 to 3, not recorded), the status line during a real incident, what "updated" tracks, the
>   drift warning that can't fire, and the false-hold wording ("could", because the Neb log search
>   hasn't come back).
>
> The false-hold bullet says "could show", the same wording the Store What's new shipped with.

---

# RoRoRo v1.41.0.0: Live on the Microsoft Store

**Download:** [RORORO-win-Setup.exe](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/latest/download/RORORO-win-Setup.exe)

## Short list, for the GitHub release and the Discord post

```
• New: RoRoRo tells you when Roblox has an update waiting, before you launch. The next launch installs it, and Launch multiple holds your other accounts until it is done. The notice clears by itself once the update is in.
• New: when Roblox reports a problem with its website, games, avatars or joining games, one line says so and links to Roblox's status page. When nothing is wrong, nothing shows.
• New: your saved games show how many people are playing right now and when each game last changed.
• Fixed: Launch multiple could show "Roblox is updating" and hold your other accounts when Roblox was already up to date.
• Fixed: the theme builder's buttons stay inside the window.
• To read Roblox's status page, RoRoRo asks Status.io, a third party that hosts it, and sends nothing about you. One switch in Settings turns the status line and the player counts off.
• Quit RoRoRo before updating from the Store: right-click the tray icon, then Quit.
• Nothing else moved. Accounts, themes, plugins, history and every other setting carry over untouched.
```

## Longer form

### One Roblox line above your accounts

RoRoRo now has a single line at the top of the main window for anything Roblox-side you should know
about before you launch. Only one thing shows at a time, in this order: another tool holding
the multi-instance name, a Roblox outage, a known issue, an update waiting. If more than one is
true, a "more" count opens the rest inline. When nothing is true, the line takes no space.

The known-issues notice moved onto this line. A known issue hidden behind a higher notice isn't used
up. It shows once the line is free, and it's gone only after you dismiss it.

### Roblox has an update waiting

While the main window is open, RoRoRo compares your installed Roblox client with the current version
Roblox publishes, about every 30 minutes. When yours is behind, the line says an update is waiting
and offers **What changed**, which opens Roblox's release notes in your browser. The next launch
installs the update, and Launch multiple holds the rest of the batch until that first client is in.
The notice clears by itself within about a minute of the update landing. There's nothing to click.

It doesn't show while Bloxstrap or another bootstrapper handles your launches, because then that
tool owns updates.

### Roblox reports a problem

While the main window is open, RoRoRo reads Roblox's public status page about every ten minutes. If
Roblox reports a problem with the website, games, avatars or joining games, the line says which and
links to the status page. When Roblox reports nothing, nothing shows. A launch that fails on the
connection asks for one early read, at most once a minute.

The status page is hosted for Roblox by Status.io, a third party. RoRoRo asks it one question and
sends nothing about you: no cookie, no account, no identifier. Nothing it returns is shown word for
word, written to a file or logged. It only picks which of RoRoRo's own sentences appears.

### Players now, on your saved games

The Library shows how many people are playing each saved game right now and when the game last
changed. An account panel shows the player count. RoRoRo asks only for the games on screen, in one
request, with game ids only.

### The false "Roblox is updating" hold is fixed

Roblox writes its client version with commas (`0, 748, 0, 7481526`) in one place and with dots in
another. The check compared them as text, so it could decide an update was waiting when your client
was current, show "Roblox is updating" and hold the rest of a Launch multiple batch. It now compares
the version numbers. On this machine, with a live client, the check reads "current".

### One switch, and nothing while you're away

**Settings, "Show Roblox's status and game activity"** turns off the status read and the player
counts. With it off, neither request is made. Turning it back on starts them again without a restart.
The update notice isn't behind the switch.

None of these reads run while RoRoRo is in the tray or during startup. The first comes 30 seconds
after the window is shown. No launch waits on any of them. If a read fails for any reason, the line
or the count just doesn't appear: no dialog, no error text, and no change to any account.

### Smaller

- The theme builder's button row splits in two, so no button runs off the edge of the window.

## Known issues going into the next update

**The update notice hasn't been seen on a real Roblox update day.** Roblox hasn't shipped a client
since it was built. The comparison, the hold and the clearing were tested against recorded answers,
and the "current" reading was checked live. Nobody has watched the notice appear before a launch, one
launch install the update, and the notice clear afterward. If it misbehaves on the next update day,
an issue with the Diagnostics bundle helps a lot.

**Launch multiple on a current client hasn't been run with several real accounts on this build.**
The version check reads "current" live, which is what stops the false hold. A real batch hasn't been
launched through it.

**The status line hasn't been seen during a real Roblox incident.** It was tested against four
recorded answers from the status page. If Roblox words an incident in a way RoRoRo doesn't expect,
that row reads as unknown and nothing shows.

**What "updated" on a saved game tracks isn't known.** It's the date Roblox reports for the game,
and Roblox doesn't say whether that means a publish, a settings change or both.

**The "Roblox is newer than RoRoRo was tested on" warning can't show.** That check reads the
client version with the comma form Roblox uses, which it can't parse. This is older than 1.41 and was
found during this cycle. It's left alone, pinned by a test, until we decide whether to repair or
retire it.

**The Store update check has not been seen finding an update.** This is the first release the
**Update available** button from 1.40 can find. If you're on a 1.40 Store install, it should have
shown up for this one. Nobody has reported seeing it yet. If the call doesn't work from the packaged
app, no button shows and nothing else breaks.

**Whether a downloaded direct-download update installs when RoRoRo quits or the next time it
starts isn't measured.** That's why the button says to quit RoRoRo and open it again.

**A direct-download RoRoRo you leave running learns about an update only the next time it starts.**
Its check runs once after startup, at most once a day.

**The update button isn't shown in compact mode.** The whole header is hidden there.

**An alt with an expired sign-in raising the dropped-out alert hasn't been seen on a real account.**
It was tested, with an expired session and a client exiting. After a cancelled Windows shutdown, a
real drop in the next minute stays quiet.

**A failed-launch row hasn't been seen on a real PC.** It was tested against a store that throws. Its
sentence says RoRoRo couldn't sign the account in, which reads loosely for a disk error.

**A lock on the saved-accounts file at startup still shows the "saved accounts can't be unlocked"
screen.** Its text blames a Windows restore. Start Fresh no longer sets a healthy file aside, but the
wording is wrong for a lock.

**A wrong-kind row in a file still makes the whole file unreadable.** A missing or null entry costs
that entry. An entry of the wrong JSON type (text where a number belongs) makes the file unreadable,
and that list starts empty.

**Nobody has seen the backup rescue a real damaged file.** Loading, repairing and scrubbing were
each tested against damaged files in a test folder. No real install has been through any of it.

**If you delete `accounts.dat` by itself to start over, your accounts come back** from the backup.
To reset RoRoRo, delete the whole folder, as the privacy policy describes.

**"Updated … ago" on an account row can read up to six hours just after you start RoRoRo,** even
though the numbers are fresher than that. It corrects itself within a few minutes.

**A close from another program has been timed with `taskkill` only.** Task Manager's End task was
seen to quit RoRoRo cleanly once, on one PC. A tool that posts a close to one of RoRoRo's dialogs
(AutoHotkey's `WinClose`, for one) quits RoRoRo, as it does for the main window.

**The crash line hasn't been seen after a real crash.** Its rules were tested and it was checked in
captures. It waits for the main window: if you keep RoRoRo in the tray, you'll see it the next time
you open the window.

**The launch messages added in 1.38 haven't been seen against live Roblox.** If Roblox signals a
rate limit or outage in a way RoRoRo doesn't recognise, you get the general "Couldn't sign this
account in to Roblox" message with its detail.

**The Store-edition fix hasn't been tried on a PC that only has the Store edition of Roblox.** If the
dialog shows when it shouldn't, or doesn't when it should, an issue with the Diagnostics bundle helps.

**Nobody has seen the rating line on a real Store install yet.** If you leave RoRoRo running for
weeks, you'll see it at your next start, not on the third day.

**The FPS caps added in 1.37 haven't been watched on a live client,** and you still can't type your
own cap.

**None of the three health badges has been seen on a real account yet.** Session expired, Needs
verification and Limited by Roblox were tested against Roblox's documented responses.

**The idle-time fix hasn't been watched live.** It was tested against a replay of the reported switch
between windows.

**A plugin's alert sound is not governed by yours.** Choosing Silent silences RoRoRo. Of the
catalogued plugins, **Ur AFK is the only one that makes a sound**, and its own "sound on grab" switch
is the way to stop it. ([#230](https://github.com/estevanhernandez-stack-ed/ROROROblox/issues/230))

**An account with Roblox presence privacy on will not get idle alerts.** Idle alerts need RoRoRo to
see that an account is in a game, and presence privacy hides exactly that.

**Plugin updates are offered on the direct-download build only.** On a Store install you can still
install and update a plugin by pasting its install link in the Plugins window.

**A verification page that appears mid-game is recovered late,** up to 20 minutes, when Roblox
idle-kicks the account behind it. Then auto-rejoin brings it back.

**A game you start outside RoRoRo can still land in a tray process** in the two minutes before that
process is closed. RoRoRo's own launches are covered.

**Nobody has watched Windows restart RoRoRo yet,** after a crash or a Store update.

**A restart while Roblox holds the multi-instance lock still asks.**

**An unattended rejoin can stop at a Windows dialog** if Roblox is mid-update when auto-rejoin
relaunches an account.

**Two spots still wait for the next open when you change language:** the memory section in Settings
and the Discord presence status line. Both are deliberate.

**Nobody has seen a large group in the alert window,** and two groups for the same stat with
different rules can both alert one account if they finish within milliseconds of each other.

## Compatibility

**No migration.** Your accounts, notes, history and settings carry over. The new switch is on for
upgrades.

**Network, new and changed (all listed in the privacy policy):**

- **`api.status.io`, new, a third party.** Roblox's public status page, while the main window is
  open: first read 30 seconds after the window is shown, then about every ten minutes. Never in the
  tray, never at startup. It sends no cookie, account or identifier. The switch turns it off.
- **`games.roblox.com`, more often.** While the Library or an account panel is open: player counts
  and last-changed dates for the saved games on screen, with game ids only, and no cookie or account.
  The switch turns it off.
- **`clientsettingscdn.roblox.com`, more often.** The current client version, now also read about
  every 30 minutes while the main window is open, as well as before a batch launch.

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

**Full Changelog**: https://github.com/estevanhernandez-stack-ed/ROROROblox/compare/v1.40.0.0...v1.41.0.0
