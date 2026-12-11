# Run Brief: say-why-not-landed

## Ask
"all five, that order, go ahead also /task-meditation"

"start on roadmap now 1"

## Source
- **Kind:** a roadmap item, planned from repo reality and three days of Roblox's client logs
- **Location:** `docs/roadmap.md` > Now 1; dashboard task `task-1796957865534-ie06kreur`. Evidence: `known-answers.md` and `fixtures/` in this folder. Spec: `docs/superpowers/specs/2026-12-10-say-why-not-landed-design.md`. Dashboard decision `HGgwxfPupSsIBkZDHJql`.

## Intent
When a launch does not end in a game, or a game ends, the account's row says which thing happened while the window is still open, the phone alert carries the same reason, and nothing automatic launches the account back into Roblox's human check.

## Done when
- A client that meets Roblox's human check shows it on its row within about 30 seconds and raises one alert, with the window still open.
- A client Roblox disconnects says so with Roblox's own code, and says when a check came first.
- Auto-rejoin, a pending relaunch, a plugin launch and Launch All all leave a check-pending account alone until it joins again.
- Every promise has a test that was watched failing, cut from the real log shapes in `fixtures/`, every false friend included.
- The full suite passes; `docs/PRIVACY.md` and the next reviewer letter disclose the log read.

## Out of scope
- Passing, solving or dismissing the check: the check is the user's, and the Store binary never synthesizes input.
- Preventing the check: what makes Roblox flag an account is not established.
- Meanings for codes with no sample (267, 277, 273, 542), an expired session read from the client, other kinds of check: no known answer exists to build on.
- A Rest state, and saving the check-pending state across a restart.
- The refused sign-in: shipped in 1.43.1 and left as it is.
- The version number, the Store submission and the tag: release steps, on the owner's word.

## Inferred
Each line is something the owner did not say.
- The method is Roblox's client log, followed past the 64 KB the 1.43.1 reader stops at. (from: `docs/roadmap.md` Now 1; measured, the lines sit at 4,547 s and 26,543 s)
- Only rows marked "held" in `known-answers.md` are built on. The lost-connection line (one case) is shown in Roblox's own words and raises an alert only when presence agrees; a check that loaded and was never drawn is shown as "Roblox refused this join", which the refusal line alone supports. (from: the ask's "known-answer table before any code")
- A log is bound to an account by its join line, by time when the launch stood alone, or by elimination in a burst; never by any other line with a user id. (from: measured, 9 of 9 on the join line; a refused log named two other accounts and not its own)
- The alert rides `AccountDroppedOut` with a reason, and goes out at the check, not at the close. No new alert kind, setting or destination. (from: the 1.43.1 balloon decision, which costed a new kind as "a feature"; a default)
- One alert a session from the log. (from: the v1.29 rule, one read is one alert)
- A fifth health badge, "Human check", not a reuse of "Needs verification". (from: a default; open question 3)
- A person's click on Launch goes through for a check-pending account; automatic paths do not. (from: `docs/roadmap.md`, "It never relaunches into a check"; open question 1)
- Launch All leaves a check-pending account out and counts it. (from: how it treats a limited account today; open question 2. The owner's "banner is enough" was about follow-marked accounts and is not stretched to cover this)
- A plugin's launch is refused with a new reason code and no change to the contract's shape. (from: `PluginLaunchReasonCodes`; a default)
- The reader runs every 30 s while a client runs. (from: the shortest check-to-drop on record is 4 min 53 s; a default)
- The follow mark is offered once on the row and set only by a click. (from: `docs/roadmap.md`, "it can offer the mark")
- The UI items wait for a mock the owner has seen. (from: the standing "match the mock" rule)
- The cool-off item is classed `hold`: it changes what launches, which is access gating. (from: the stop-class defaults)
- No vehicle is named. (from: nothing said; 1.44 is the obvious one)
- The live check waits for a real occurrence. (from: "no staged refusals or challenged launches without the owner's word")

## Mode
- **Mode:** Attended
- **Triggered by:** attended by default. It is the late window (21:40 local) and the list has eleven items, so unattended would be the recommendation for a build; the ask was a spec, so the run stops here for the owner's review before any item is built.
