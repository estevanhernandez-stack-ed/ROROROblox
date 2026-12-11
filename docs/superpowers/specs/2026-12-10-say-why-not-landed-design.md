# RoRoRo: say why an account did not land

Roadmap Now 1, ratified 2026-12-10. Spec only; nothing here is built. Evidence:
`docs/cart-runs/2026-12-10-say-why-not-landed/known-answers.md`. Run list beside it.

## The problem

On 2026-12-09 Roblox put its human check in front of one account in the middle of a session. Nobody
was at the PC. Five minutes later Roblox dropped the client with code 278, and the window sat open
and dead for 3 h 9 min. RoRoRo's row said the account was not in a game. It did not say why, and no
alert went out, because the drop alert waits for the process to be gone and the process was not
gone. Every line that explains it was in Roblox's own client log the whole time.

The response half exists: the follow mark, follow-only launches and the Launch All banner shipped in
v1.36. The mark is still set by hand, after the owner has worked out what happened. This is the
recognition half.

## What is measured, and what is not

Three outcomes have a client-log line that held against every launch with a known outcome: the
refused sign-in (shipped, 1.43.1), the join refused behind the human check, and the drop with
Roblox's code. Two have one case: a lost connection, and a check that loaded and was never drawn.
Kicks, the age gate, an expired session, a wrong answer and other kinds of check have no sample and
are not built. The table, the false friends and the limits are in `known-answers.md`. This
design builds only on rows marked "held", and says so wherever it uses a one-case row.

## Design

### 1. Read: follow the log, do not re-read it

`ClientLogFollower` in `Core/Diagnostics`, beside `RefusedSignIn`. For one log file it keeps a byte
offset and any unfinished last line, and returns the complete lines written since the last read.

- Opened read-only with `FileShare.ReadWrite | FileShare.Delete`, the way `RefusedSignIn` opens it.
  Never written, renamed, copied or deleted. A missing, locked or shrunken file is no lines, never
  an exception; a file shorter than the offset starts again from zero.
- At most 256 KB a read. A log that is behind catches up over several reads.
- One read every 30 seconds per tracked client while a client is running, and one last read when
  its process exits. No timer runs with no client. The 1.43.1 sign-in check is untouched.
- The folder is the one `StaleTrayHandoff.DefaultLogDirectory` already names. No new
  `LocalApplicationData` site.

Measured cost to hold it to: session A wrote 520 KB in 4.5 hours, about 1 KB per read. Roadmap
Now 5 measures the real figure.

### 2. Recognise: one line, one signal

`ClientLogSignals`, static and pure: a line in, a signal or nothing out. Matching is on the path and
the status number, never on spacing, body size or the reason phrase.

| Signal | The line | Standing |
|---|---|---|
| `JoinRefused(request, kind, challenged)` | `HttpTraceError`, `status:403`, path `/v1/join-game` or `/v1/play-with-user` on `gamejoin.roblox.com`. `challenged` is true when the line ends `challengedByGcs`. | held |
| `CheckStage(stage)` | `"feature":"challengePageLoaded"`, `…Parsed`, `…Initialized`, `…Displayed` | held (Displayed); one case (the first three alone) |
| `Joined(userId)` | `Report game_join_loadtime` with its `userid:` | held, 9 of 9 |
| `Dropped(code)` | `Client:Disconnect setting replicator disconnect reason to N` | held for 278 |
| `ConnectionLost` | `Client has been disconnected with reason:` | one case |

A request reported twice under one `HttpResponse(#N` is one refusal. Bare `Client:Disconnect`,
`Sending disconnect with reason`, the session-history letters, 4xx on any other path and the exit
code produce nothing.

`LandingFold` folds a log's signals, in order, into one state for its client:

| State | When | Cleared by |
|---|---|---|
| `JoinRefused` | a refused join, no check drawn within 60 s | a later `Joined` |
| `CheckWaiting` | a refused join, then `challengeDisplayed` | a later `Joined` |
| `Dropped(code, afterCheck)` | `Dropped`; `afterCheck` when the state was `CheckWaiting` | a later `Joined` |
| `ConnectionLost` | that line, and no `Joined` after it | a later `Joined` |

`challengeDisplayed` with no refused join before it is logged and shown nowhere: no case of it is on
record, and other kinds of check may use the same page.

### 3. Bind: whose log is it

A log's signals reach a row only when the log is bound to that account. Three rules, in order.

1. **By the join line.** A log whose `Joined` user id equals the account's is that account's. This
   is how a client that was already running when RoRoRo started is bound: the newest log naming the
   account, written in the last two minutes.
2. **By time, for a launch alone.** A log created from 4 s before to 10 s after the attach, when no
   other account's attach is within 5 s of the log's creation. A launch may own two logs.
3. **By elimination, in a burst.** When several accounts launch together and all but one are bound
   by their join lines, the one unbound log left belongs to the one unbound launch.

A log that names a different account on its join line is never bound, whatever its time. No other
line with a user id is read for this: session B's log named two other saved accounts and not its
own. An unbound log's signals are written to RoRoRo's log without an account and shown nowhere.

### 4. Say: the row, while the window is still open

The row's status line (`SecondaryStatusText`) gains one rung, above "in game" and below the
sign-in states, because a client stuck on a check can still read as in a game:

| State | The row says |
|---|---|
| `CheckWaiting` | Roblox is asking this account for a human check. Clear it in the Roblox app on your phone. |
| `JoinRefused` | Roblox refused this join. |
| `Dropped(278, afterCheck)` | Roblox disconnected this client (278) after the human check went unanswered. |
| `Dropped(N)` | Roblox disconnected this client (code N). |
| `ConnectionLost` | Roblox lost the connection to the game server. |

A drop says "The window is still open." after it while the process is alive. No code is given a
meaning the logs have not shown: 267, 277 and 542 print as a number.

`AccountHealth` gains a fifth member, `HumanCheck`, between `NeedsVerification` and `Limited`, with
its own word, a plain symbol distinct from the other four, and the action "How to clear it", which
opens `docs/support/roblox-human-check.md`. It is set by `CheckWaiting` and by a drop after a
check, and stays after the client closes until that account's next join on this PC.

When the client exits, the state goes to History with the session. History already has an outcome
hint, but it means "this launch never ran": the close path passes null, and the stats backfill
treats a row with a hint and no end as one that never ran. So the reason is its own field on the
session row,
added the way the store adds any field, with rows in `StoreWrongShapeTests` and `StoreSalvageTests`.

### 5. Alert: the reason rides "dropped out"

No new alert kind, destination, setting or mute. `AlertTrigger` gains an optional reason, and
`AccountDroppedOut` is raised from the log:

- at `CheckWaiting`, on the log alone: "⟨name⟩ is stopped at Roblox's human check. Clear it in the
  Roblox app on your phone." This is the alert that would have gone out at 17:51 on 12-09.
- at `Dropped` or `ConnectionLost`, when presence also reads not in a game at its next read. The
  log line stands in for "the process is gone", which is what kept 12-09 silent.

One alert a session from this path. The close alert that would follow for the same session is not
sent. An event older than two minutes when it is read (a log being caught up) changes the row and
raises nothing.

### 6. Cool off: nothing automatic launches into a check

An account is **check-pending** from `CheckWaiting`, `JoinRefused` or a drop after a check until a
`Joined` for that account. While it is:

- `AutoRejoinMonitor` holds it: the candidate carries the flag and no out-of-game time accrues, as
  with unknown presence. If its client exits, auto-rejoin is paused for it with a new reason,
  `HumanCheck`, on the existing paused alert.
- A pending relaunch (Recycle's second half) is dropped, and the row says why.
- A plugin's launch or recycle of it is refused with reason code `human-check-pending`. No change
  to the contract's shape.
- Launch All leaves it out and counts it in the banner, as it does a limited account.

A person's own click on that row's Launch goes through. RoRoRo cannot see a check cleared on a
phone; the launch is the only test there is, and its join line is what clears the state.

Every one of these reads the state in memory. No launch method awaits the follower.

The state is not saved. After RoRoRo restarts, History holds the outcome and the hold is gone.

### 7. Offer the mark

When the row first shows a human check for an account that does not carry the follow mark, the row
offers it once: "Launch this account by following from now on". A click sets the existing mark.
Nothing sets it without a click. Its form is settled in a mock before any UI is built.

### 8. Record

One Information line when a log is bound (account, rule used), one Warning per state change
(account, state, the log's own timestamp, request number or code), one Information line for a
signal in an unbound log. Never a line of Roblox's log itself.

## Rules this has to keep

- Read-only on Roblox's folder. RoRoRo never presses, holds or types into the check.
- No launch path awaits the reader (`NoFeedInLaunchPathFenceTests`, extended).
- Tests never read the real log folder: the module initializer points the follower at an empty one.
- No new network call. The alert text is the only thing that leaves the PC, to the places the user
  already chose.
- Strings in nine languages through the catalogs and the verifier. No "safe", no promise that the
  phone clears it: "Clear it" is an instruction.
- `AccountHealth` stays tellable apart with colour removed.

## Tests that fail when a promise breaks

- The parser against `fixtures/`: every held line true; every false friend nothing; one request
  reported twice counted once; a 403 on another path nothing. Loosen the path match and the tray
  and chat fixtures fail.
- The follower: a marker at 300 KB is found (a 64 KB cap fails it); a half-written last line is
  held until its end; a locked, missing or truncated file is no lines; a writer can still append to
  and delete the file while it is open.
- Binding: a join line binds; another account's id never does; a burst of two with one join binds
  the other by elimination; two unbound logs show nothing.
- The view model: session A's fixture gives the row line, the badge and one alert at the check, no
  second alert at the drop, none at exit; session C raises nothing until presence agrees; a clean
  session raises nothing.
- Cool-off: remove the hold and the auto-rejoin test sees a relaunch; the plugin launch returns the
  code; Launch All's banner counts it; a join clears all four.
- A replay, opt-in by an environment variable like the capture tests: the parser over a folder of
  real logs prints one verdict a log, for a person to read against the known answers.

## What cannot be tested before release

No refusal or challenged launch is staged without the owner's word, so the first live check waits
for a real one. Until then the evidence is the fixtures and the replay. Not covered by anything:
a check answered on the PC, a kick, an age gate, a client older or newer than 0.750.

## Open, for the owner

1. **A click on Launch for a check-pending account goes through.** The alternative is to hold it
   behind "Launch anyway". Recommended: let it through.
2. **Launch All leaves a check-pending account out and counts it.** The alternative is to launch
   it. Recommended: leave it out.
3. **A fifth badge, "Human check".** The alternative is to reuse "Needs verification", whose click
   opens a Roblox window as the account. Recommended: the fifth badge.

## Out of scope

Passing, solving or dismissing the check. Preventing it. Reading any other Roblox file. A Rest
state. Meanings for codes with no sample. Saving the state across a restart. The version, the Store
submission and the tag.
