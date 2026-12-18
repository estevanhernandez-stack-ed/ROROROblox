# Item 11: the first real occurrences, read against the build

Read 2026-12-17 from RoRoRo's log of 2026-12-15 (Store build 1.44.0.0). Roblox had deleted the
client logs of the sessions that matter by then. Every time below is CST and comes from RoRoRo's
log, because the Roblox client logs were not there to read.

**Result (updated 2026-12-18): item 11 is done.** On 12-15 the build recognised a real disconnect and
missed a real human check on a private-server launch, a path with no known-answer row (sections 1
and 2; fixed in 1.46). On 12-18 it recognised a real check on a path it knows (section 3): the state
and the row were seen and the alert was raised; the alert reached nobody, and the hold was not
exercised.

## 1. A disconnect, 05:09 (recognised)

Four clients lost their connection within one second: CECPapa, CElCPapa, ItsJustEstePapa and
PapasbbBri. At 05:09:29 the watch logged `Roblox's client log says "ConnectionLost"` for each, with
`after a check false` and `already old when read false`.

| What the spec says | Seen? |
|---|---|
| The row names the state | Not observed. The log does not record the row, and nobody looked at the window. |
| One alert | Raised: four `Alert raised for 1 account(s)` lines at 05:09:34. All four say `routed nowhere`, so no phone got them. The line names three causes (no destination, a per-account mute, the 60-minute cooldown) and does not say which one held. |
| The hold | Not applicable: a disconnect is not a check, and nothing holds an account for it. |

## 2. A human check on a private-server launch, 05:30 to 05:36 (missed)

Something stopped every client at 05:30:36 and relaunched all six accounts into a private server
from 05:30:40 to 05:30:50. A plugin's `StopAccount` is logged for ELeonDog, so the restart was not a
click in the window.

| Time | RoRoRo's log |
|---|---|
| 05:30:50 | Launch dispatch for ELeonDog, target `PrivateServer`. |
| 05:31:05 | `A Roblox client log shows a 403 on a join request RoRoRo has no sample of: join-private-game. Nothing is shown for it.` |
| 05:31:05 | Five logs bound by their join lines: CECPapa, ItsJustEstePapa, CElCPapa, PapasbbBri, ItsJustEste. |
| 05:36:37 | The sixth log bound to ELeonDog `by "Elimination"`. |
| 05:36:37 | `The client of account "ELeonDog" drew a check page with no refused join before it. No case of that is on record; nothing is shown for it.` |

| What the spec says | Seen? |
|---|---|
| The row names the state | No. Nothing was shown, by design: neither line matched a held shape. |
| One alert | No. The memory alert at 05:40 named ELeonDog, but that alert is about memory, not a check. |
| The hold | No. `CheckPending` was never set, so auto-rejoin, Launch All and a plugin launch were not held for ELeonDog. |

**Why it missed.** `ClientLogSignals` treats a 403 as a refused join only on
`gamejoin.roblox.com/v1/join-game` and `/v1/play-with-user`, the two paths that have known-answer
rows. A private-server launch asks `/v1/join-private-game`. The build followed the rule: no new
shape without a known-answer row first. The gap matters because private servers are where the
owner's squad launches go.

**What is inferred, not read.** The 403 line names no account, and it was logged before any log was
bound. ELeonDog's is the only log that had no join line at 05:31:05, so the 403 is put on ELeonDog by
elimination. The raw line, and whether it ends `challengedByGcs` like the two held paths, are not
known. ELeonDog's client log was gone by 12-17.

**Next.** Done in 1.46 (2026-12-18, the owner's "Guarded build"): a 403 on `join-private-game` counts
at once with `challengedByGcs`, and otherwise only when a check page is drawn within 60 s after it.
The 12-15 case passes that rule; `ClientLogWatchTests` replays its shape. Keeping a copy of a client
log that shows an unsampled shape is still open, as its own design.

## 3. A human check on a Follow, 2026-12-18 06:45 (recognised)

Read the same morning from Roblox's client log and RoRoRo's log (Store build 1.45.0.0). The client
log was copied to `spike/client-logs-2026-12-18/` (git-ignored) before Roblox deletes it.
CElCPapa's client had been in game since 21:45 the night before (joins at 03:45Z and 05:04Z).

| Time (UTC, client log) | What happened |
|---|---|
| 12:45:14.2 | `play-with-user` refused, `status:403`, request #12531, ends `challengedByGcs` |
| 12:45:25.6 | check page loaded, parsed, initialized |
| 12:45:26.8 | `challengeDisplayed` |
| 12:45:36.6 (06:45:36 CST) | RoRoRo: `CheckWaiting`, request `PlayWithUser` #12531; one alert raised, routed nowhere |
| 12:45:48.5 | the same request #12531 reported a second time (folded as one) |
| 12:45:56 (06:45:56 CST) | RoRoRo: the client exited, exit code 0, up 540 min |

| What the spec says | Seen? |
|---|---|
| The row names the state | Yes. The owner saw the Human check row and closed the client (his word, 2026-12-18). |
| One alert | Raised once, 10 s after the check was drawn. Routed nowhere, like the four on 12-15, while the idle alerts of 06:40 that morning went to "Local". Why the check alert went nowhere is not known. |
| The hold | Not exercised: nothing tried to launch CElCPapa between the check and the exit. |
