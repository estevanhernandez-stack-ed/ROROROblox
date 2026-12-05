# Human-check ledger

One row per time Roblox challenged an account. The question it is kept to answer: **what makes a
challenge easy to clear, and what makes it turn into a lock?**

Two halves per row. The PC half comes from RoRoRo's log and Roblox's client log. The phone half is
what the owner saw, in his words. Roblox's client keeps about a day of logs (27 files on 2026-12-04,
the oldest from the night before), so the PC half has to be read the same day or it is gone.

## Rows

| When (CST) | Account | Where the check came up | Launches into the refusal before the phone | Left unanswered | What the phone asked | Cleared |
|---|---|---|---|---|---|---|
| 12-03 21:33 | PapasbbBri | not in the PC client | 0 | n/a | "suspicious activity" step (a live picture of yourself), then the hold worked | same evening |
| 12-03 21:44 | ItsJustEstePapa | at launch | 2 (21:44, 21:47) | no, refused again in 2 s and 11 s | hold spun and asked again | next morning, first try |
| 12-03 21:49 | CECPapa | at launch | 1 | check page loaded, never drew | hold spun and asked again | next morning, first try |
| 12-03 23:10 | ItsJustEste | at launch | 1 | no, refused again in 5 s | hold spun and asked again | next morning, first try |
| 12-04 09:11 | PapasbbBri | at launch, brand-new client | 1 | 63 s, then refused again | hold alone, passed | 15 minutes |
| 12-04 11:08 | ItsJustEste | mid-session, on the game's teleport | 0 | 22 min, then Roblox disconnected | hold alone, passed first try | same hour |
| 12-04 11:09 | ItsJustEstePapa | mid-session, on the game's teleport | 0 | 21 min, then Roblox disconnected | hold alone, passed first try | same hour |
| 12-04 14:02 | CECPapa | mid-session, on the game's teleport (in game since 09:05) | 0 | 5 min, then Roblox disconnected; client left up until 16:23 | not yet recorded | |
| 12-04 14:08 | PapasbbBri | mid-session, on the game's teleport (in game since 09:26) | 0 | 5 min, then Roblox disconnected; client left up until 16:23 | not yet recorded | |
| 12-04 15:58 | ItsJustEstePapa | at launch, into a swapped tray client, 4 hours after it was cleared on the phone | 1 | 25 min, then refused again | not yet recorded | |
| 12-04 16:31 | ItsJustEste (matched from the log: the one launch refused in the half hour before the owner's note) | at launch into a private server, brand-new client, 5 hours after it was cleared on the phone | 1 | check drawn at 16:32:09 and left; client still up at 16:56 | hold alone, passed first try | 25 minutes |
| 12-05 09:18 | ItsJustEstePapa | at launch (a Follow), into a swapped tray client started after the stamp | 1 | check drawn at 09:18:28; 24 s later the refusal was reported again; client closed at 09:19:04 | cleared on the phone (owner, 14:51); what it asked is not recorded | on the phone, before the 09:48:27 sign-in; joined at 09:51:46 |
| 12-05 10:00 | CECPapa | at launch (a Follow), brand-new client, 16 s after the owner signed the account in again in RoRoRo's sign-in window | 1 | check drawn at 10:00:12 and left 37 min; the client closed at 10:38:04 without joining | hold alone, passed (owner, 11:03) | same morning, by 11:03 |
| 12-05 13:05 | ItsJustEstePapa | mid-session, on the game's teleport (in game since 09:51, 19 joins accepted, sign-in 3 h 17 min old) | 0 | check drawn at 13:05:57 and left 37 min; the game kept running in the old server; client closed at 13:42:46 | hold alone, passed (owner, 15:00) | about two hours, by 15:00 |
| 12-05 13:05 | ItsJustEstePapa | mid-session, on the game's teleport (in game since 09:51, 19 joins accepted, sign-in 3 h 17 min old) | 0 | check drawn at 13:05:57 and left 37 min; the game kept running in the old server; client closed at 13:42:46 | not yet recorded | |
| 12-06 23:31 | ELeonDog (the owner reported it flagged earlier the same evening, time not recorded; at 21:51 to 21:53 it had been launched, stopped after 24 s and relaunched in a staged check of the Store build) | at launch, into the tray client its own game had left 7 s before (Store build 1.42.2, owner path); the check was drawn under ItsJustEstePapa in a window titled ELeonDog (owner's screenshot) | 1 seen (23:31); the 23:29 launch ran 89 s and what it showed was not recorded | not recorded; the client closed at 23:33 | not recorded | owner: cleared on the phone by 23:36; the 23:35 launch took the same route (the stamp line again read `was ItsJustEstePapa`) and what it showed was not recorded |
| 12-09 17:50 | PapasbbBri (read on 12-10 from the retained client log, session A in `docs/cart-runs/2026-12-10-say-why-not-landed/known-answers.md`) | mid-session, on the game's teleport (in game since 16:35, eight reloads) | 0 | 4 min 53 s, then Roblox disconnected with 278; the window stayed up, dead, until 21:04, 3 h 9 min later, and RoRoRo said nothing | not recorded | not recorded |

## How the phone check looks when it will pass, and when it will not (owner, 12-04 16:56)

One person's eye over two days; no log shows any of it.

- **Will pass:** the check comes up almost as soon as the game is opened. With the hold, a spinner
  appears at once, in the middle of the press-and-hold button.
- **Will not pass:** the app looks as if it is going into the game, and the check comes up late. After
  a proper hold and release, no spinner appears in the middle of the button.

## The sharpest thing on record (2026-12-04, one day)

Roblox's client log writes a join line every time a client joins a server, and Pet Simulator 99
moves players between servers during a session. Counted per client, 08:46 to 16:00:

| Account | Joins that went through | Challenged |
|---|---|---|
| estehernandez | 9 | never |
| CElCPapa | 9 | never |
| ItsjustesteAgain | 9 | never |
| ELeonDog | 20 | never |
| CECPapa | 1 (the launch) | on its first move to another server, 14:02 |
| PapasbbBri | 1 (the launch) | on its first move to another server, 14:08 |
| ItsJustEstePapa | 1 (the launch) | on its first move, 11:09; again at its next launch, 15:58 |
| ItsJustEste | 1 (the launch) | on its first move to another server, 11:08 |

- **47 joins by four accounts, none challenged. Four accounts, each challenged on the first join
  after the one that let them in.**
- Same PC, same RoRoRo build, same game, same hours. The difference is the account.
- Clearing an account on the phone bought it one join on the PC, or none (ItsJustEstePapa, cleared
  about 11:53, was challenged at its next launch at 15:58).
- Each of the four mid-session cases logs nine failed teleport retries before Roblox disconnects
  the client (reason 278), 5 to 22 minutes after the check came up.
- What the four have in common that the other four lack is not known. RoRoRo's log does not hold
  account attributes.

## Account settings, read in the Roblox app (2026-12-04, 16:31 to 18:20)

Five of the eight accounts, each opened to Roblox home from RoRoRo (no game join) and read in
Settings. Attributes only; no email, phone or birthday values are recorded here. Opening home for an
account that was in a game did not disturb the game (estehernandez, CElCPapa).

Three refused accounts (CECPapa, PapasbbBri, ItsJustEstePapa) and two healthy ones (estehernandez,
CElCPapa). Compared on each: phone on file, email, age group, birthday verified by ID, two-step
verification, third-party apps with access, the "Roblox Unknown App" entry in the devices list, and
on some of them who can see and join the current game and who can join private servers.

The per-account table is not in this repository. Which of a person's accounts has a phone, a
verified email or two-step verification is not something to publish; it is in the owner's local
notes. What it showed:

**No setting separates the refused accounts from the healthy ones.** Every attribute either differs
inside the refused group or is shared with a healthy account. One healthy account is the
weakest-verified of the five and has never been refused; it also carries both things that looked
like leads after the first two reads: the third-party app all three refused accounts have (BIG
Connect), and the untrusted "Roblox Unknown App".

About the devices list:

- **"Roblox Unknown App" is the saved sign-in RoRoRo uses** (`RORORO/<version>`, a client Roblox does
  not recognise). On CECPapa and PapasbbBri its "last active" matched RoRoRo's facts refresh to the
  minute (16:23:51 and 16:22:11). It is the one recent entry without the Trusted badge, on refused
  and healthy accounts alike, and its detail page reads "Security delays: no active delays". On
  estehernandez no recent entry carries that label, and which entry is RoRoRo's there was not
  worked out.
- **The phone is a separate entry**, "Roblox Android App", trusted (seen on ItsJustEstePapa).
- **Each launch adds a "Roblox Windows App" entry**, trusted. A relaunched account collects them.

Not read: ItsJustEste, ItsjustesteAgain and ELeonDog. After CElCPapa removed both candidate
differences, three more reads could only remove candidates, and none were left.

## What does separate the two groups: how recently RoRoRo's saved sign-in was replaced

From RoRoRo's own log, not from Roblox. Each launch line carries a fingerprint of the saved sign-in
(`cookieFp=`), so a change of fingerprint dates a re-sign-in. Eight log days, 168 launches:

| Account | Group | Saved sign-ins seen | Current one in use since |
|---|---|---|---|
| ItsJustEstePapa | refused | 5 | 12-03 21:44 |
| PapasbbBri | refused | 2 | 12-03 21:02 |
| ItsJustEste | refused | 2 | 12-03 10:20 |
| CECPapa | refused | 5 | 12-01 19:31 |
| ELeonDog | healthy | 2 | 11-30 13:43 |
| CElCPapa | healthy | 2 | 11-30 13:38 |
| ItsjustesteAgain | healthy | 1 | 11-30 13:29 or earlier |
| estehernandez | healthy | 1 | 11-26 07:57 or earlier |

- **The split is clean, four and four.** Every refused account is running on a sign-in made on or
  after 12-01 19:31. Every healthy account is on one made on or before 11-30 13:43.
- **How many times an account was re-signed does not split them** (two refused accounts have 2, the
  same as two healthy ones). How recently does.
- **The first refusals sit right behind the re-sign-ins.** ItsJustEstePapa: sign-in expired
  21:43:31, signed in again 21:43:52, launch refused 21:44, all on 12-03. PapasbbBri: signed in
  again 21:00, phone check 21:33.
- **Which way it runs was not known when this table was made; the next section answers it.** Either a new saved sign-in is one Roblox does not yet trust,
  and joins made from it get the check; or Roblox was already acting on those accounts (it expired
  CECPapa's sign-in three times in two days) and the re-sign-ins are a symptom. It would explain why
  a phone pass buys one PC join or none: the phone does nothing for the sign-in every PC launch is
  made from.
- **What would settle it.** If the first reading is right, the refusals stop on their own as the
  sign-ins age, CECPapa first (its sign-in is two days older than the other three), and a healthy
  account that is signed in again starts being refused. Until then: do not sign an account in again
  unless RoRoRo says its sign-in expired.

## Which came first: Roblox's refusal, then the re-sign-in (read 2026-12-04, 19:45)

RoRoRo reads each account's facts about every ten minutes and logs the result. Over the same eight
log days (7,732 reads), counting the reads Roblox answered 401 (sign-in not accepted) or 403 (refused):

| Account | Group | 403 reads | When | Re-signed after |
|---|---|---|---|---|
| ItsJustEstePapa | refused | 105 | 11-30 04:45 to 12:28; 12-02 21:41 to 12-03 07:40 | 11-30 13:09; 12-03 08:49 |
| CECPapa | refused | 18 | 12-01 05:30 to 19:32 | 12-01 08:14, 11:07, 19:31 |
| ItsJustEste | refused | 10 | 12-03 06:41 to 09:56 | 12-03 10:20 |
| PapasbbBri | refused | 6 | 12-03 15:41 to 20:00 | 12-03 21:02 |
| the four healthy accounts | healthy | 0 | | |

- **A 403 on the background read marks exactly the four refused accounts**, and none of the healthy
  four, in eight days.
- **The refusal came first.** On ItsJustEstePapa, ItsJustEste and PapasbbBri the first 403 came
  before the account had been re-signed at all in these logs. On CECPapa it came 16 hours after the
  11-30 re-sign-in, and hours before the next one. RoRoRo only offers Re-authenticate on a row that
  is expired or refused, so the re-sign-ins were a response. The four-and-four split on sign-in age above is that
  response showing up, not a cause.
- **It is an early warning.** PapasbbBri's reads were refused from 15:41 on 12-03; its first check
  was 21:33. ItsJustEste's from 06:41; its first check was 23:10.
- **Re-signing did not doom the healthy ones.** CElCPapa and ELeonDog were re-signed on 11-30
  (after 401s, in the same hour as CECPapa and ItsJustEstePapa) and have no 403 since.
- **One account came back without being re-signed.** ItsjustesteAgain answered 401 from 11-30 12:23
  to 12-01 18:45, was never re-signed (same `cookieFp` before and after), and has been clean since
  12-02. So a 401 here was not a dead sign-in; Roblox was holding the account and let it go.
- **None of the four had a 403 on 12-04**, and all four were still challenged on joins that day. The
  background read going clean does not mean the joins are.

So the test of re-signing a healthy account was not run. RoRoRo has no way to re-sign a row that is
neither expired nor refused short of removing the account and adding it again, and the log already
holds the cases the test would have produced.

## What a Pet Sim reload does to sign-in (read from ELeonDog's client log, 12-04 09:47 onward)

- **Sign-in happens once per client.** The log has one line from `auth.roblox.com` in eight hours,
  at second 0.5 of the run: the client redeeming the launch ticket RoRoRo handed it. Nothing signs in
  again after that.
- **Every reload asks Roblox for a new join.** 40 teleports in eight hours, in back-to-back pairs
  every 15 minutes. Each one logs `doTeleport` with an empty `ticket` and a new `joinScriptUrl`
  (`Game/Join.ashx?ticketVersion=2`) that Roblox built for that hop: user, place, server,
  `IsTeleport: true`, its own timestamp.
- **So the sign-in is reused and the permission to join is not.** Each reload is a new request to
  Roblox's join service from the client's own session, with RoRoRo nowhere in it. That request is
  the one the refused accounts get a 403 on, which is why a check can come up 15 minutes into a
  session that started clean.

## Do the reloads line up across accounts, and does that pick who gets refused (read 2026-12-05 01:35)

From the four running clients' logs: 94 teleports, each reload being two hops a few seconds apart
(out to place 13764885284, back to 8737899170).

- **Each account started its 15-minute cycle at a different moment, in three batches**: 11:08 to
  11:10 (ItsJustEste, ItsJustEstePapa, ELeonDog), 14:02 (CECPapa, CElCPapa, ItsjustesteAgain) and
  14:08 to 14:09 (PapasbbBri, estehernandez). The cycles then kept their offsets.
- **CElCPapa and ItsjustesteAgain reloaded within 3 seconds of each other, eight cycles running**
  (14:02 to 15:48). Neither was refused.
- **The cycles stopped for all four at about 15:55** and no client teleported for nine hours. Why is
  not known.
- **At 01:16:15 on 12-05 all four reloaded within 9 seconds** and landed on one server. One event,
  not the cycle. None was refused.
- **Inside one batch, Roblox refused some accounts and passed others.** In the 11:08 batch the two
  refused accounts got the check and ELeonDog passed a minute later; in the 14:02 batch CECPapa got
  it and the two healthy accounts passed 40 seconds later; in the 14:08 batch PapasbbBri got it and
  estehernandez passed.

So reloading together is not what selects an account: ten simultaneous reloads of healthy accounts
on record, no refusal, and in every mixed batch the refusal followed the account.

Not answered by any log: **which name a check shows when it comes up mid-session.** The stored
identity file is one file for every client and holds the name of the last account launched. If the
check reads it when it opens, a mid-session check would carry that name whatever the timing. One
look settles it: the next time a check comes up in a running session, the name on it against the
window title.

## Does RoRoRo relaunch an account into the check by itself (read 2026-12-05 01:55)

- **Not on this PC.** Auto-rejoin is off by default and set per account from the row menu (since
  v1.32). Eight days of logs hold no auto-rejoin line at all, so it was not turned on for any of the
  eight, or never had cause to act. Every launch into a refusal here was a person's click.
- **With it on, it would, three times.** `AutoRejoinMonitor` treats a client that has not reached a
  game five minutes after launch, or has been out of one for three minutes, as a drop, and its own
  comment lists "a captcha page" among the cases. The client is stopped and relaunched, at most
  three times an hour; the fourth turns auto-rejoin off for that account and raises an alert.
  Nothing in that path looks for the check, so a flagged account gets three more launches into it.
- **A launch gate for a refused account already exists (since 12-01).** When the background read is
  refused twice, the row is marked and `LaunchAccountAsync` does not send the launch. It marked
  ItsJustEstePapa on 12-02 and ItsJustEste and PapasbbBri on 12-03. It has never held a launch back
  in these logs, because each account was signed in again first, which clears the mark.
- **That gate does not see the check itself.** On 12-04 no background read was refused and all four
  accounts were challenged on joins, so neither the gate nor auto-rejoin's hold would have engaged.

## Rest test: does 48 hours without a join clear a refused account (set 2026-12-05 02:40)

The question: whether Roblox stops challenging a refused account once nothing joins as it for two
days, or whether the challenge goes on (or lapses) regardless of use. Owner's call, 12-05 02:33:
bench PapasbbBri and one other.

**Changed 12-05 07:21, on the owner's word: the benched pair is PapasbbBri and ItsJustEste.** As
first set at 02:40 the second benched account was ItsJustEstePapa. It came off the bench because it
is the trading account and is needed, and the owner had already opened it on the phone on 12-05
(time not given, and whether a check came up was not said), which would have voided it anyway. The
owner ruled CECPapa out as the replacement, which leaves ItsJustEste.

| | Benched (no joins) | Kept in normal use |
|---|---|---|
| Accounts | PapasbbBri, ItsJustEste | ItsJustEstePapa, CECPapa |
| First refused read | 12-03 15:41 and 12-03 06:41 | 11-30 04:45 and 12-01 05:30 |
| Refused reads in eight log days | 6 and 10 | 105 and 18 |

**Baseline, read 12-05 02:36 and again 07:21.** None of the four was running, and none was launched
from RoRoRo between the two reads. Last launch on record: PapasbbBri 12-04 16:42 (a home window, no
game), ItsJustEste 12-04 16:31 (refused, then cleared on the phone at about 16:56), ItsJustEstePapa
12-04 18:12 (a home window), CECPapa 12-04 16:31. No refused background read on any of the four
since 12-04 00:00. The four healthy accounts were in games.

**The bench.** For PapasbbBri and ItsJustEste, until **12-06 17:00 at the earliest** (48 hours
after the later of their last uses, which is ItsJustEste's phone clear at about 16:56 on 12-04):

- no launch from RoRoRo of any kind: game, private server, Follow, home window;
- no Roblox as that account on the phone or anywhere else, which includes clearing a check there;
- no signing in again.

A longer bench only makes the test stronger. If either account was opened on the phone after 16:56
on 12-04, its 48 hours count from then.

Guards on the bench: the owner turned both rows' Launch multiple dots off (12-05 07:33), and the
Ur Task agent's notes name both accounts as off-limits until the owner says they are back.

**The other pair.** ItsJustEstePapa and CECPapa are used as usual. A check on either is cleared on
the phone the usual way and gets a row above.

**What stays the same for all four.** RoRoRo keeps reading each account about every ten minutes
(the account facts check, and presence). So this tests rest from joins, not silence. If the benched
pair comes back still refused, the next run takes the background reads away too.

**The readout.** After the bench: one launch of each benched account from the PC into its usual
game, as a brand-new client. A check is `challengeDisplayed` in that client's Roblox log, or the
owner seeing it. Then both accounts run as usual for a day, because on 12-04 a launch could pass
and the check still arrive at a Pet Sim reload.

| Benched pair | Kept-in-use pair, same two days | Reading |
|---|---|---|
| joins clean, and clean for the day after | still challenged | rest clears it; a Rest state in RoRoRo is worth building |
| joins clean | also clean by then | time cleared it, or Roblox let go; rest not shown |
| challenged at the first launch | either | 48 hours without a join does not clear it |
| clean at launch, challenged at a reload | either | not cleared; the launch check is not the whole test |

**What voids an arm.** Any `Launch dispatch` line naming a benched account before the bench ends,
read from RoRoRo's log at the readout; or the owner saying the account was used on another device.

**Limits.** Two accounts an arm, one PC, one household. Whatever comes out is a lead. Roblox can
also change what it does in the same two days, which the kept-in-use pair is there to catch.

**The arms are no longer matched (since the 07:21 change).** Both benched accounts were first
refused on 12-03 and have the fewest refused reads; both kept-in-use accounts were first refused
days earlier and have the most. So if the benched pair comes back clean and the other pair does
not, rest is one reading and "the accounts Roblox flagged later and less let go sooner" is another,
and this test cannot tell them apart. A benched pair that comes back still challenged reads the
same as before: 48 hours without a join does not clear it.

### Readout (written 2026-12-17, 11 days late)

**Result: 48 hours without a join did not clear PapasbbBri, and the test does not show that rest
helps.** Do not build a Rest state on this evidence.

The readout ran late, and most of its planned evidence is gone. Roblox keeps its client logs for
about a day, and on 12-17 the oldest file on this PC was from 12-16 11:00. The client logs of both
benched accounts' first launches after the bench no longer exist. Step 2 of the plan (one fresh
launch each, read for `challengeDisplayed`) was never run as a separate step. Normal use did that
job instead.

**Both arms stand.** RoRoRo's log has no `Launch dispatch` line for either benched account on 12-05
or 12-06. Each benched account's first launch after the bench:

| Account | Rested | First launch after the bench | What is on record since |
|---|---|---|---|
| PapasbbBri | about 63 h (12-04 16:42 to 12-07 07:49) | 12-07 07:49, a brand-new client, exit code 0 after 2 min 45 s; its client log is gone | a mid-session check on 12-09 at 17:50, on the game's teleport after eight reloads (row above); none in the logs from 12-16 and 12-17 |
| ItsJustEste | about 8 days (12-04 16:56 to 12-12 14:06) | 12-12 14:06, a swapped tray client, closed after 24 s; its client log is gone | no check in any record: no ledger row, none in RoRoRo's client-log watch (from 12-14), none in the client logs from 12-16 and 12-17 |

**The kept-in-use pair, same two days.** CECPapa was challenged at a launch on 12-05 at 10:00 (row
above). ItsJustEstePapa has no row on 12-05 or 12-06. Both ran clean in every client log from 12-16
and 12-17.

**Against the readings written in advance:**

- PapasbbBri fits "clean at launch, challenged at a reload": not cleared. The launch half is not
  shown, because its log is gone. The check two days later on a reload is on record. Its first
  launch came on 12-07, a day this PC refused every sign-in at ticket redeem (Roblox's own client
  data). That 403 is a different event from the human check and is kept apart here.
- ItsJustEste fits "joins clean, and the other pair also clean by then": time cleared it, or Roblox
  let go. Rest is not shown. It rested 8 days, not 2, so it tested a longer rest than the one set.
- No check has been drawn for any of the four in the client logs on record (12-16 and 12-17). So by
  now the flag has lapsed for every account, rested or used.

**A false friend found in the readout.** PapasbbBri's clients log 403s on
`apis.roblox.com/platform-chat-api/v1/get-conversation-metadata`: 6, 3 and 1 in its three logs from
12-16 and 12-17, and none on any other account. That is a chat request, not a join and not a check.
It must not be read as a human check.

**Not known.** Whether the owner cleared a check on the phone for either benched account from 12-07
to 12-15 without telling the session. A check on the phone during that time would add a row.

## A sign-in 16 seconds old was refused (read 2026-12-05 10:50)

The owner's note at 10:43: "cec relocked after a rejoin". Read the same hour from RoRoRo's log and
from the Roblox client's own log for that process.

| When (CST) | What the logs show |
|---|---|
| 09:58:09 | RoRoRo's sign-in window opens. |
| 09:59:37 | Sign-in succeeds for CECPapa. RoRoRo adds it as a new row (a new row id; the id the account had on 12-04 is not in today's log). |
| 09:59:53 | Launch, target Follow. Stamp line: `identity stamped: CECPapa (was ItsJustEstePapa)`. |
| 09:59:54 | The launcher pid is the client pid: a brand-new Roblox process. No handoff to a tray client, no swap, no hold. |
| 09:59:59 | Roblox answers the join (`gamejoin.roblox.com/v1/play-with-user`) with 403, an 82-byte body. |
| 10:00:11 to 10:00:12 | The check page loads and is drawn (`challengePageLoaded` to `challengeDisplayed`). |
| 10:37:57 | The same 403 is reported again (same request number, same timing), then the client returns to its home screen. |
| 10:38:04 | The client exits, code 0, 38 minutes after it started. No join line anywhere in its log. |

What this row can carry:

- **The refusal came on a sign-in 16 seconds old.** That is the youngest saved sign-in on record at
  a refusal. It counts against "an old saved sign-in is what Roblox refuses", and it is one row.
- **It was not the tray client.** The process was new and started after the stamp, so it read
  CECPapa's name. The 1.42.1 and 1.42.2 changes are about a launch handed to a client that started
  earlier; this launch was not handed to anything.
- **It was the first join attempt of that client, six seconds in.** Nothing had run in the session
  before Roblox refused it.

The phone half (owner, 11:03): the phone offered the check, and the press and hold alone passed.

Not in the logs, and not yet said: which name the check showed on the PC, whether the check was
answered there or the window was closed at 10:37, and whether the account had been cleared on the
phone before 09:58.

## One sign-in, nineteen joins accepted, the twentieth refused (read 2026-12-05 13:50)

The owner's note at 13:43: "itsjustestepapa tripped again". Read the same hour from RoRoRo's log and
the two Roblox client logs. The 09:18 refusal below had not been reported; the log had it.

| When (CST) | What the logs show |
|---|---|
| 09:18:08 | Launch (Follow). RoRoRo starts a fresh tray client after the stamp and the launch is handed to it. Stamp line: `identity stamped: ItsJustEstePapa (was ItsjustesteAgain)`. |
| 09:18:16 | Roblox answers the join (`play-with-user`) with 403. Check drawn at 09:18:28. |
| 09:18:52 | The same 403 is reported again. The client exits at 09:19:04, 55 seconds after it took the launch. |
| 09:48:27 | The owner signs the account in again in RoRoRo's sign-in window (the launch line's sign-in fingerprint changes). |
| 09:51:25 | Launch (Follow), again into a fresh tray client started after the stamp. |
| 09:51:46 | First join accepted. |
| 09:51 to 12:07 | 19 joins accepted in all: the game's teleports, in pairs, about every 15 minutes. The last at 12:07:20. |
| 13:05:53 | The next join attempt, 58 minutes after the last one, is refused: 403 on `join-game`. Check drawn at 13:05:57. |
| 13:05 to 13:42 | The game keeps running in the server it was in. Roblox does not disconnect it. |
| 13:42:46 | The client shuts down from the game (the window was closed) and exits, code 0. The same 403 is reported again as it closes. |

What these rows can carry, with the CECPapa row from the same morning:

- **Roblox does not decide at sign-in.** One sign-in, one client, one PC: 19 joins accepted over
  2 h 16 min, then a refusal. Whatever flips, it flipped while the account sat in a server.
- **A fresh sign-in does not trigger it, and these rows cannot say it clears it.** CECPapa's was
  refused 16 seconds after the sign-in. This one was accepted for 3 h 17 min after the sign-in, but
  the owner had cleared the 09:18 check on the phone first (owner, 14:51), so the acceptance has two
  candidate causes and the phone is the one with a record of working. Two rows.
- **The fresh tray client does not separate them.** Refused through one at 09:18, accepted through
  one at 09:51, and CECPapa was refused at 10:00 with no tray client involved at all.
- **The 58-minute gap is not explained.** Teleports ran about every 15 minutes until 12:07, then
  none until the refused one at 13:05. Nothing in either log says why the game stopped moving the
  account, or whether the gap matters.

The owner, 14:51: the 09:18 check was cleared on the phone before the 09:48 sign-in. The owner,
15:00: the 13:05 one cleared on the phone with the press and hold alone. After the launch that met the 09:18
refusal, no other launch was made into either refusal before the phone.

Not in the logs, and not yet said: what the phone asked at 09:18, which name each check showed, and
whether either check was answered on the PC before its window closed.

## What the rows say so far

- **Ten rows when this was written (fourteen with the later ones), too few to conclude from on how hard a challenge is to clear.** Read these as leads.
- **The hard ones were all on the evening of 12-03.** Three accounts, each launched into the refusal
  at least once, each with a phone check that looped until morning.
- **The easy ones were all on 12-04.** Three, cleared on the phone on the first try.
- **Unanswered did not mean harder.** The two mid-session checks sat for over 20 minutes and were the
  easiest to clear. One day, two accounts.
- **Confounded, so not ruled in or out:** the evening rows differ from the morning rows in time of
  day, in how many launches hit the refusal, and in whatever Roblox changed overnight.

## Not on record

- The owner recalls answering a mid-session check on the PC at least once and failing. Not certain,
  and no log of it survives.
- No check on the PC has passed in anything captured.

## Adding a row

Tell the session an account locked. It reads the PC half the same day. The phone half is one line:
what Roblox asked for (the hold alone, or the "suspicious activity" step, which is a live picture of
yourself), and whether it passed or asked again.
