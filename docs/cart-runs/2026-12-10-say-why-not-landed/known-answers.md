# Known answers: what Roblox's client log says when an account does not land

Read 2026-12-10, before any code, for Roadmap Now 1. Read-only: no launch, no staged refusal, nothing
written to Roblox's folders.

**Verdict.** Three outcomes have a log line that held against every launch whose outcome is known:
the refused sign-in (shipped in 1.43.1), the join refused behind Roblox's human check, and the drop
with Roblox's own code. Two more have one case each. Four have none on this PC and stay unbuilt until
a sample exists. The reader 1.43.1 shipped cannot see any of the new ones: it reads the first 64 KB
of a log, and the lines sit hours and hundreds of kilobytes in.

## What was read

- **Roblox's client logs**, `%LOCALAPPDATA%\Roblox\logs`, `*_Player_*.log`: 39 files, 2026-12-08
  07:18 to 12-10 20:56 CST, all client 0.750. Roblox keeps about three days.
- **RoRoRo's own log** for 12-08 and 12-09: 18 launches with a pid line. Each was matched to the
  client log created within 15 s of it. All 18 matched, two of them to two logs each; 19 logs had
  no launch behind them (tray clients, which Roblox restarts itself; the long-lived ones end at
  14,400 s).
- **Earlier cases whose logs are gone**: the human-check ledger
  (`docs/investigations/2026-12-04-human-check-ledger.md`) and the dashboard decisions of 12-02 to
  12-07. Each was read from the logs the same day. They are cited as "on record", never as re-read.
- **What counts as a known outcome**: a join is a `! Joining game` line (and `userid:` on the
  `Report game_join_loadtime` line beside it); a refused sign-in is one RoRoRo already recognised;
  a check is one the owner saw, or the ledger recorded.

## The three sessions this turns on

**A. Check in the middle of a session, then dropped.** PapasbbBri, 12-09. Launched 16:35:03, joined,
reloaded every 15 minutes (eight reloads, nine joins). At session second 4547 the game's own
teleport was refused; the check was on screen three seconds later; nobody was there. The game retried
its teleport nine times. At 4843 s, 4 min 53 s after the check was drawn, Roblox dropped the client
with reason 278. The window stayed
open, dead, until 21:04:39, **3 h 9 min later**. RoRoRo logged presence "Offline" at Debug 18 s
after the drop and nothing else: no reason on the row, no alert. The drop alert needs presence out
of game *and* the process gone, and the process was not gone.

**B. Check on a Follow, never drawn.** ItsJustEstePapa, 12-08 22:39:36, target Follow. Refused at
1 s; the check page loaded, parsed and initialized at 12 s and was never displayed; the client
closed after 2 m 45 s with exit code 0 and no join. Who closed it is not in the logs. RoRoRo logged
a normal exit.

**C. Lost connection, no check.** estehernandez, 12-09. In game from 07:27, eleven joins. At
26,543 s (14:50:08) Roblox logged "Lost connection to the game server, please reconnect". No
refused join, no check line anywhere in the log. Presence read "Offline" 7 s later; the window stayed
up until 14:52:45, when a plugin's stop request found it gone. RoRoRo named no reason.

## The table

Standing: **held** = every known case for it carries the line and no known case against it does.
**one case** = seen once. **none** = no sample; do not build on it.

| Outcome | The line that marks it | Known cases for | Known cases against | Standing |
|---|---|---|---|---|
| Sign-in refused (this PC, not the account) | `HttpTraceError` with `authentication-ticket/redeem` and `status:403`, in the first second | 7 logs, 0 joins in all 7, body 53 in all 7 | the 9 launches that joined: 0 carry it | held; shipped 1.43.1 |
| Join refused behind the human check | `HttpTraceError` with `status:403` on `gamejoin.roblox.com/v1/join-game` (a launch to a place, or the game's own teleport) or `/v1/play-with-user` (a Follow). Both lines here end `challengedByGcs`, Roblox's own mark that the request was challenged | A (teleport, 4547 s), B (Follow, 1 s). On record with the path named: five launches (12-02 to 12-05, two PCs) and three teleports (12-04, 12-05) | the 8 launches that joined and never met a check: 0 carry it, across 36 joins | held |
| Join refused on a private-server launch | `HttpTraceError` with `status:403` on `gamejoin.roblox.com/v1/join-private-game`. Whether it ends `challengedByGcs` is not known | One, 2026-12-15 05:31 CST, read from RoRoRo's own log (the 1.44 unsampled-path line); Roblox had deleted the client log. The same client drew a check page; the log was bound to ELeonDog by elimination. Added 2026-12-18 | none | one case, guarded: with `challengedByGcs` it counts at once; without it, only if `challengeDisplayed` follows within 60 s (1.46) |
| The check is on screen | in-client web view event `"feature":"challengeDisplayed"`, after `challengePageLoaded`, `challengeParsed`, `challengeInitialized` | A, 3 s after the refusal. On record: seven drawn checks read from a log, each 2 to 13 s after its refusal | the 8 launches that joined and never met a check, C among them: 0 challenge lines of any kind | held |
| The check is loading and not drawn | the first three events with no `challengeDisplayed` | B. On record: CECPapa 12-03 ("check page loaded, never drew") | | one case here, one on record |
| The check was cleared | a `! Joining game` line after `challengeDisplayed`, same log | none here. On record once: the other PC, 12-05 16:07:48, 53.5 s after the check, same client, no relaunch | | one case, log gone; not re-read |
| Dropped by Roblox, with its code | `[DFLog::NetworkClient] Client:Disconnect setting replicator disconnect reason to N` | A: N = 278, 4 min 53 s after an unanswered check, after nine `raiseTeleportInitFailedEvent`. On record: four more, 12-04, each 278 after nine retries, 5 to 22 min after the check | C dropped without this line | held for 278 after a check; no other N seen |
| Dropped, connection lost | `[FLog::Network] Client has been disconnected with reason: <words>` (no number on the line) | C | A dropped without this line | one case |
| Died at start on the stale tray handoff (#309) | already recognised (1.42): exit in 2 s, 1 KB log | PapasbbBri 12-09 14:48:10, named by RoRoRo at the time | | held; shipped |
| Kicked (267), 277, same account elsewhere (273), age gate (542) | not seen | none. The other PC logged the words "joined a game from another device" on 12-05; the number was not recorded | | none |
| Session expired | not seen in a client log | none. RoRoRo reads this from its own 401, not from the client | | none |
| A check answered wrong, or a different kind of check (two-step, the camera step) | not seen | none; no check has been answered on a PC in anything captured | | none |

## Lines that look like an answer and are not

Each of these is in a session that carried on, or says less than it seems to.

| Line | Why it is not a marker |
|---|---|
| bare `Client:Disconnect` | 91 lines in 9 logs. It is written at every teleport, and Pet Simulator 99 teleports every 15 minutes. Only the form ending `reason to N` is a drop. |
| `Sending disconnect with reason: 285` | 3 lines in one healthy session, beside "connected to server after falling back from RbxTransport to RakNet". The session ran another hour. |
| the join 403 a second time | The client reports the same refused request a second time: same `HttpResponse(#N` number, same timing figures. B at 13 s (the refusal was at 1 s), A at shutdown, 16,172 s (the refusal was at 4,547 s); on record 12-02 and 12-05. Count refusals by request number, or one refusal reads as two. |
| `403` on other hosts | `platform-chat-api/.../get-conversation-metadata` in healthy sessions; `user-channel`, `realtime-replay-api`, `stream-notifications` in tray clients at 0 s. The marker is the path, never the status alone. |
| `Session history: IPJSP…` | The trace ends `E` in both drops (A `…PEET`, C `…PET`), but its letters are not validated. One check run: the count of `J` equals joins minus one in 9 of 9 logs with a join, so `J` is a teleport and the first join is not a `J`. Nothing else about it is known. Corroboration at most. |
| the exit code | 0 in A, B and C. It says nothing. |
| body size, and the reason phrase | 82 on every refused join with a check, 53 on every refused sign-in. The refused joins are written `status:403` with two spaces and no phrase; the other 403 lines read `status:403 Forbidden`. The body itself is not in the log, and no refused join *without* a check is on record, so neither separates anything yet. Match on the path and the status number, never on spacing. |
| `400` on `multiget-playability-status` | once, in B. Meaning unknown. |
| a Roblox user id anywhere but the join timing line | B's log names two other saved accounts and not its own. `rbxuid=` was already struck off on 12-03. Only `userid:` on `Report game_join_loadtime` is validated (9 of 9). |
| RoRoRo's presence read | It went "Offline" 18 s after A's drop and 7 s after C's. True that the account is out of the game; silent on why; and "InGame" can be the owner's phone. |

## What the design has to respect

1. **The answers are deep in the file.** A's refusal is line 1,862 of 3,652 in a 520 KB log; C's drop
   is near the end of 1.36 MB. `RefusedSignIn.ReadCapped` reads 64 KB from the top. The new reader
   follows a tracked client's log from where it last read; it does not re-read from the top.
2. **Which account a log belongs to.** Checked three ways.
   - **The join timing line names the account.** `userid:` on `Report game_join_loadtime` equals the
     launched account's user id in 9 of 9 logs with a join (45 lines, one id per log, three
     accounts). This is the only line to bind on.
   - **Any other user id in the log is a false friend.** B's log, refused before any join, holds no
     line with its own account's id and does hold the ids of two other saved accounts. Five more
     logs carry another saved account's id somewhere.
   - **The log does not name its process.** A's pid appears nowhere in A's log.
   - **Time works for one launch and not for a burst.** A direct launch's log is created 1.7 to
     3.1 s after RoRoRo's attach line (17 logs). Two launches of the 18 made two logs each: one
     pair was created 1.5 and 2.3 s *before* the attach line, and the other launch's second log
     8.0 s after it. But 57 of 156
     back-to-back attaches of different accounts over eight days are under 5 s apart, so in a burst
     time cannot say whose log is whose. A log refused before any join, inside a burst, has no
     owner RoRoRo can prove.
3. **A check and a drop are two events.** A had both, 4 min 53 s apart. On record (12-05 13:05) a
   mid-session check sat 37 minutes with the game still running in its old server and no drop at
   all. The row needs "check waiting" while the window is still alive, which is the moment the
   owner can still act.
4. **A refused join is read with its check.** Both refused joins here carry `challengedByGcs` at
   the end of the line, and none of the 100 other 4xx lines in the 39 logs does, 38 of them 403
   (the word appears four times in all, the two requests reported twice each). That is two requests: enough to
   record, not enough to stand alone. No join refused for any other reason is on record, so what
   such a line looks like is unknown. `challengeDisplayed` is what makes it a check on screen.
5. **Nothing here supports a relaunch.** Every launch into a refusal on record met the check again,
   and the 12-03 run that stopped and relaunched accounts through the check left
   one account whose phone check failed until morning (decision `2v7nSTmtbkhR0a8Lpwjf`).
   `AutoRejoinMonitor` (set per account, off by default) relaunches a client that is out of a game
   for three minutes, up to three times an hour, and looks for none of these lines.

## Limits

- One PC for the retained logs, one game, one household, three days. The older cases are same-day
  readings on earlier client versions; the line shapes they record match the ones read here on
  0.750.
- The two Ur Task decisions of 12-03 the roadmap asks to be read were not reachable (the dashboard
  search covers the newest 500 decisions). The RoRoRo decision of the same day on the same run was
  read instead.
- No marker in the table has been tested against a kick, an age gate, an expired session or a solved
  check on this PC. Those rows say "none" and mean it.
- What would break a "held" row: a launch that joined and carries the line; a check the owner saw
  with no `challengeDisplayed` in that client's log; a 278 with no check before it (that would make
  278 an ordinary idle drop here, which is what PS99 Ops reads it as).

## Measured while building, 2026-12-10

- **Each client writes two files under one stamp**: its own log and a `..._Player_<id>_CrashHandler_last.log`
  (six lines, about 2 KB, first and last lines hours apart). 39 client logs and 38 crash-handler logs
  were in the folder. Both match `*_Player_*.log`. The counts in this file are of client logs.
- **How long a live log goes quiet.** Of the 39 client logs, 13 ran over ten minutes. Seven of those had
  a join: five never went more than 20.2 s without a line, and two went 120.1 s. The six with no join
  (tray clients) went up to three hours. So "written in the last two minutes" is a tenth of a second
  too short for a live game client, and a tray client's log says nothing by being quiet.
- **Session A's log kept its 20-second rhythm for the 3 h 9 min the window sat dead.** A dead window
  and a live one cannot be told apart by whether the log is growing.
- **The replay.** The built parser and follower, run over the 39 whole logs, gave: session A dropped
  with 278 after a check at 23:55:49Z; session B a refused join with the check page at Initialized;
  session C a lost connection at 20:50:08Z; the other 36 nothing; 45 joins in 9 logs, each naming one
  account; no 403 on a `gamejoin` path other than the two sampled.
- **The refused-sign-in fixture, as first cut, did not hold a refused sign-in.** The cutter drops any
  line containing "ticket", and the one marker line is the request to `authentication-ticket/redeem`.
  That line carries no ticket; it was added back the same day, sanitized like the rest.

## Fixtures cut the same day

Roblox rotates these logs out in about three days, so the marker lines were cut on 2026-12-10 into
`fixtures/`, six files: sessions A, B and C, a clean three-join session, a refused sign-in and a
tray client. Each holds only the lines that match a marker or a false friend, in order (3 to 109
lines). Every address, user id, GUID, pointer and callback id is replaced; no line with a ticket, a
token or a query string was selected; the files were scanned for the eight saved accounts' names and
ids and hold none. Place and universe ids are the public game's.

## How this was produced

Four read-only scripts in the session scratchpad (inventory, context, HTTP shapes, and the join of
client logs to RoRoRo launches). They print host and path only, never a query string, a ticket or a
body. Nothing from them is in this repository but the figures above.
