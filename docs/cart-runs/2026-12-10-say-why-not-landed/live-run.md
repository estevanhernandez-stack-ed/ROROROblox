# Item 11: the first real occurrences, read against the build

Read 2026-12-17 from RoRoRo's log of 2026-12-15 (Store build 1.44.0.0). Roblox had deleted the
client logs of the sessions that matter by then. Every time below is CST and comes from RoRoRo's
log, because the Roblox client logs were not there to read.

**Result: the build recognised a real disconnect and raised its alerts. It missed a real human
check, because the check came on a private-server launch, and that refused-join path has no
known-answer row.** Item 11 stays open for the check path: no check of a shape the build knows has
come up live since 1.44 shipped.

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

**Next.** Dashboard task `task-1797570267026-s0fowxshu` (decision `acjK3D7eVhbDrghvkHL4`): capture
the next refused `join-private-game` line the same day, add a known-answer row, then add the path to
`ClientLogSignals` with its false friends. Consider keeping a copy of any client log that shows a
shape RoRoRo has no sample of, so the sample outlives Roblox's one-day retention.
