# Run List: say-why-not-landed

Branch `spec/now1-say-why-not-landed`, attended. Spec: `docs/superpowers/specs/2026-12-10-say-why-not-landed-design.md`. Evidence: `known-answers.md` and `fixtures/` in this folder. No worker launches the app or a Roblox client, and no worker reads the real Roblox log folder. The full suite (`dotnet build ROROROblox.slnx -c Release`, then `dotnet test ROROROblox.slnx -c Release --no-build`) runs before every commit. Workers do not commit. Nothing is pushed without the owner's word.

**Items 1 to 3 are built (2026-12-10, on the owner's word: "all three as recommended, build 1 to 3"). Nothing is shown yet: no row, no badge, no alert, no hold. The next stop is item 4, the mock, which is the owner's to approve before items 5 and 8.** The three open questions are ruled, all as recommended; the spec's banner lists six places the build tightened it.

- [x] **1. A line of Roblox's log becomes a signal, and a log's signals become one state**
  Spec ref: spec > Design 2; `known-answers.md` > The table, Lines that look like an answer
  What to build: `src/ROROROblox.Core/Diagnostics/ClientLogSignals.cs`, static and pure: `Parse(string line)` returning `JoinRefused(request, kind, challenged)`, `CheckStage(stage)`, `Joined(userId)`, `Dropped(code)`, `ConnectionLost` or nothing, each with the line's own UTC timestamp. Match on host, path and status number; never on spacing, the reason phrase or the body size. `LandingFold`: folds signals in order into `None`, `JoinRefused`, `CheckWaiting`, `Dropped(code, afterCheck)` or `ConnectionLost`; one request number is one refusal; a `Joined` clears every state; `challengeDisplayed` with no refused join before it yields nothing; a refused join with no `challengeDisplayed` inside 60 s of log time is `JoinRefused`. Copy `fixtures/` into `src/ROROROblox.Tests/Fixtures/ClientLogs/`. An opt-in replay test, skipped unless `RORORO_REPLAY_ROBLOX_LOGS` names a folder, prints one verdict a log. `RefusedSignIn` is not touched. Size M.
  Acceptance: Done when tests over the six fixtures show: A gives `JoinRefused` at its refusal, `CheckWaiting` three seconds on, `Dropped(278, afterCheck: true)`, and its second report of request 3713 changes nothing; B gives `JoinRefused` and never `CheckWaiting`; C gives `ConnectionLost` and no refusal; the clean session, the refused sign-in and the tray client give `None`; the 41 bare `Client:Disconnect` lines and the three `reason: 285` lines across A and C give no signal; a join line after a check gives `None`.
  Verify: the full suite. Loosen the path match to any `status:403` and see the tray and refused-sign-in fixtures fail; drop the request-number rule and see A report two refusals.
  Stop class: go
  Built: `ClientLogSignals.cs`, `LandingFold.cs`, `ClientLogSignalsTests.cs`, fixtures and `PROVENANCE.md` under `src/ROROROblox.Tests/Fixtures/ClientLogs/`. Both breaks were made and caught (12 and 6 tests failed). The refused-sign-in fixture had lost its one marker line to the cutter's "ticket" filter, so it could not have failed anything; the line is back, sanitized, and a test holds the fixture to what the 1.43.1 reader recognises. The replay over the 39 real logs of 12-08 to 12-10, whole files through the follower, gave the known answers: A dropped with 278 after a check at 23:55:49Z, B a refused join with the check page at Initialized, C a lost connection, the other 36 nothing, 45 joins in 9 logs each naming one account, and no 403 on a join path without a sample.

- [x] **2. A reader that follows a log from where it left off**
  Spec ref: spec > Design 1
  What to build: `src/ROROROblox.Core/Diagnostics/ClientLogFollower.cs`: holds a path, a byte offset and an unfinished last line; `ReadNew()` returns the complete lines since the last call, at most 256 KB a call. `FileAccess.Read` with `FileShare.ReadWrite | FileShare.Delete`. Missing, locked or unreadable is no lines and no exception; a file shorter than the offset restarts at zero. Size S.
  Acceptance: Done when tests show a marker written at 300 KB is returned on the second read; a half-written last line is held and returned whole once its end arrives; a missing file, a file opened exclusively by another handle and a truncated file each return no lines without throwing; while the follower holds the file, another handle appends to it and deletes it.
  Verify: the full suite. Cap the read at the first 64 KB and see the 300 KB test fail.
  Stop class: go
  Built: `ClientLogFollower.cs`, `ClientLogFollowerTests.cs`. The 64 KB break was made and caught (3 tests). Also there: a tail probe for a log's last line time, and a source fence that the four client-log files name no write, move, copy or delete.

- [x] **3. Each tracked client's log is found, bound to its account and read on a timer**
  Spec ref: spec > Design 1, 3 and 8; `known-answers.md` > What the design has to respect, 2. Depends on 1 and 2.
  What to build: a `ClientLogWatch` owned by `MainViewModel` and registered like the other trackers. On attach it lists Player logs created from 4 s before to 10 s after the attach. Binding, in order: a `Joined` user id equal to the account's; time, when no other account's attach is within 5 s of the log's creation; elimination, when one unbound log and one unbound launch are left in a burst. A log naming another account on its join line is never bound. For a client re-attached at startup: the newest log naming the account, written in the last two minutes. One read per bound or candidate log every 30 s while any tracked client runs, one more at process exit, none with no client; off the UI thread, results through `IUiDispatcher`; a test seam for the clock and the delay so nothing sleeps. It publishes one state per account and a check-pending flag, both in memory. Log lines per spec Design 8. The log folder comes from the one seam the sign-in check uses; `AppStorageTestIsolation` already points it at an empty folder. Extend `NoFeedInLaunchPathFenceTests`: no launch-named method and nothing in `RobloxLauncher.cs` awaits the watch. No new `LocalApplicationData` site (`AppDataRootFenceTests` unchanged). Size M.
  Acceptance: Done when tests show a lone launch bound by time; two launches 2 s apart unbound until one joins, then the other bound by elimination; two unbound logs publishing nothing; a log naming another account never bound; a re-attached client bound by its join line; session A's fixture, fed in three reads, publishing `CheckWaiting` then `Dropped`; an event more than two minutes old on first read changing the state and marked stale; the timer stopped with no client; the fence failing when a launch method is made to await a read.
  Verify: the full suite. Bind on any line holding a user id and see the session B test fail.
  Stop class: go
  Built: `ClientLogWatch.cs` in Core (no UI dependency), owned by `MainViewModel` as `ClientLogs`, fed from `OnProcessAttached` and `OnProcessExited`; `ClientLogWatchTests.cs`, `ClientLogWatchWiringTests.cs`, three fence tests in `NoFeedInLaunchPathFenceTests`. Seven breaks were made and each was caught: binding whatever a join line names (3 tests), time binding beside another launch, a relaunch inheriting the earlier log, an old log bound though nothing was written since the attach, a crash-handler log followed, a pending check not outliving its client. Not done here, and why: the state is published by the watch on a worker thread and is not yet marshalled to the row, because there is nothing on the row to set until item 5. `StopPeriodicRefresh()` ends the watch's loop and leaves the watch readable, since the shared test builder calls it at construction and items 5 to 7 need to read by hand. Full suite at this point: 4,747 unit and 27 harness passed, 0 failed, 18 opt-in skips (the replay is the eighteenth).

- [ ] **4. A mock of the row in each state, for the owner**
  Spec ref: spec > Design 4 and 7; the standing rule that built UI is compared to its approved mock
  What to build: static frames, through the `626labs-design` skill and the app's real tokens: a row with a human check waiting (status line, the fifth badge and its symbol, the follow-mark offer), a row disconnected after a check with the window still open, a row with a refused join, a row with a lost connection, and the compact view of the first. No clickable mock. The symbol is a plain Unicode character, not colour emoji, distinct from the four in `AccountHealthInfo.Glyph`. Size S.
  Acceptance: Done when the owner has seen the frames and said which stand.
  Verify: the owner's word.
  Stop class: go

- [ ] **5. The row says what happened**
  Spec ref: spec > Design 4. Depends on 3 and on 4's approval.
  What to build: a rung in `AccountSummary.SecondaryStatusText` above "in game" and below the sign-in states, with the five sentences in the spec; "The window is still open." follows a drop while the process is alive. `AccountHealth.HumanCheck` between `NeedsVerification` and `Limited`, with a word, a glyph, an action ("How to clear it", opening the help page) and a colour key in `AccountHealthInfo`; set by `CheckWaiting` and by a drop after a check; kept after the client closes until the account's next join. A reason field on the session history row, written when the client exits; `StoreWrongShapeTests` and `StoreSalvageTests` get rows; History shows it. English in `Strings.resx`, the same keys in the eight `docs/store/translations/ui-<culture>.json` files, then `python scripts/gen-culture-resx.py <culture>` for each. No sentence promises the phone clears it. Size M.
  Acceptance: Done when tests show each state's sentence on the row; the rung outranking "in game"; a code with no sample printing as its number; the five health states distinct with colour removed; the badge kept after exit and gone after a join; the reason in History and absent from old rows without error; the accessible-naming, button, type-ladder, loc and culture-parity fences passing; and the built rows compared to the approved frames by screenshot.
  Verify: the full suite, and the screenshot comparison against item 4.
  Stop class: go

- [ ] **6. The alert carries the reason, at the moment it is true**
  Spec ref: spec > Design 5. Depends on 3.
  What to build: an optional reason on `AlertTrigger`; `AccountDroppedOut` raised at `CheckWaiting` on the log alone, and at `Dropped` or `ConnectionLost` once presence also reads not in a game; wording at the site that words "dropped out" today (`Core/Discord/WebhookPayload.cs`) and in the ntfy and Pushover senders' titles. One alert a session from the log; the close alert for that session is not sent; a stale event (item 3) raises nothing. Destinations, mute, cadence and cooldown are the ones "dropped out" already has. Size M.
  Acceptance: Done when tests show session A raising exactly one alert, at the check, worded with the phone instruction; nothing at its drop or its exit; session C raising nothing until presence reads out of game, then one; a muted account raising none; a stale check raising none; the payload for each destination carrying the reason and no line of Roblox's log.
  Verify: the full suite. Remove the once-a-session rule and see session A raise three.
  Stop class: go

- [ ] **7. Nothing automatic launches a check-pending account**
  Spec ref: spec > Design 6; `docs/roadmap.md` > Now 1, "It never relaunches into a check". Depends on 3. Open questions 1 and 2 decide two of its branches.
  What to build: `AutoRejoinCandidate` gains the flag and `AutoRejoinMonitor.Tick` holds such an account as it holds unknown presence; when its client exits, `Pause` with a new `AutoRejoinPauseReason.HumanCheck` on the existing paused alert. A pending relaunch for the account is dropped and the row says why. A plugin launch or recycle is refused with `PluginLaunchReasonCodes.HumanCheckPending` (`human-check-pending`); no proto change. Launch All leaves the account out and counts it in the banner with its own clause. A person's click on the row's Launch goes through. All of it reads the flag in memory. Strings as item 5. Size M.
  Acceptance: Done when tests show no `Rejoin` action for a check-pending account across the 3-minute and 5-minute limits, and one for the same account without the flag; the pause and its reason at exit; the pending relaunch dropped; the plugin result carrying the code and no client started; the banner counting it; a direct click launching; and a join clearing all of it.
  Verify: the full suite. Remove the hold from `Tick` and see a relaunch; remove the plugin check and see a client started.
  Stop class: go (was hold; the owner ruled on questions 1 and 2 on 2026-12-10: a person's click goes through, Launch All leaves the account out and counts it)

- [ ] **8. The row offers the follow mark, once, and a click sets it**
  Spec ref: spec > Design 7. Depends on 5 and on 4's approval.
  What to build: when a row first shows a human check and the account does not carry `JoinViaFriend`, the offer in the form the mock settled. A click sets the existing mark through the existing path. Dismissed or accepted, it is not offered again for that account until a later check after a join. Nothing sets the mark without a click. Size S.
  Acceptance: Done when tests show the offer on the first check, none on an account already marked, the mark set by the click and by nothing else, and no second offer in the same run of checks.
  Verify: the full suite. Set the mark from the state change and see the "nothing else" test fail.
  Stop class: go

- [ ] **9. The new strings pass the translation verifier**
  Spec ref: CLAUDE.md > the eight culture catalogs; `scripts/export-ui-translations.py`
  What to build: `python scripts/export-ui-translations.py`, slice `docs/store/ui-translations.json` to the keys items 5, 7 and 8 added, ingest from a pushed commit, review per language, apply fixes to the `ui-<culture>.json` sources and regenerate. The push is the owner's word. Size S.
  Acceptance: Done when every new key in the eight cultures has a verdict and no open fix, and `CultureKeyParityFenceTests` passes.
  Verify: the verifier's review status for the batch; the full suite.
  Stop class: go

- [ ] **10. Docs, disclosure and a whole green suite**
  Spec ref: CLAUDE.md > Decisions, Hard rules; `docs/PRIVACY.md`; `docs/features.md`
  What to build: `docs/PRIVACY.md` says RoRoRo reads Roblox's client log for the clients it launched, while they run, keeps the outcome and its time and nothing else, and sends nothing but the alert text to the places the user chose. The next reviewer letter says the same. `docs/features.md` gains the row; `docs/support/roblox-human-check.md` says what the row and the alert now show; `docs/decisions.md` gains the entries already on the dashboard; `CLAUDE.md` gains one hard rule (read-only follower, bind on the join line only, no launch awaits it, nothing automatic launches a check-pending account, the tests that hold each). The human-check ledger gets session A as a row. Size S.
  Acceptance: Done when the build has 0 errors, the full suite passes, and the docs name what was run and what was not.
  Verify: the two commands in the header.
  Stop class: go

- [ ] **11. The first real occurrence, read against the build**
  Spec ref: spec > What cannot be tested before release
  What to build: not a build item, and nothing is staged. The next time Roblox challenges or drops an account with a dev build or the release running: read RoRoRo's log and the client's log the same day, and record whether the row, the alert and the hold each did what the spec says, with times from Roblox's log. Until then the replay test over that week's real logs is the stand-in, run by hand.
  Acceptance: Done when `live-run.md` in this folder says which of the row, the alert and the hold were seen, and which were not.
  Verify: Roblox's client log for that session.
  Stop class: stop

## Not this run

- A Rest state that blocks launches and quiets background reads until a set time (dashboard decision `zyjVQD7mjL5GOhCbvtTD`, item 4): its own design, waiting on the rest test's readout.
- Meanings for 267, 277, 273 and 542, and an expired session read from the client: no known answer yet. Each is one parser row and one sentence once a sample exists.
