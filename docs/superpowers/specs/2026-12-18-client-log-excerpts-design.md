# Client log excerpts: keep the unsampled refusal before Roblox deletes it

Date: 2026-12-18. Owner's ruling the same day (dashboard decision AAo3LLLRwTk3EQgzOsRA): "Excerpt, local, capped."

## Why

`ClientLogSignals` recognises only the line shapes with a known-answer row. A 403 on any other join path is logged as "no sample" and shown nowhere. Roblox deletes its client logs in about three days, so by the time anyone reads the RoRoRo log, the Roblox log that held the shape is gone. `join-game-instance` has stayed unsampled for that reason. The private-server refusal waited a week for a live sample.

## What RoRoRo keeps

- **When:** the two moments `ClientLogWatch` already logs as unsampled. One is a 403 on a join path `UnsampledRefusedJoinPath` names. The other is a `join-private-game` 403 without Roblox's challenge mark. One excerpt per path per log file, as the log line is today.
- **What:** the refused line and up to 20 lines before and 20 after it, from that one log file. Nothing else from the file.
- **Scrubbed:** before it is written, every cookie shape, `.ROBLOSECURITY` value and authentication-ticket value becomes `[removed]`. The excerpt still holds Roblox user ids, server ids and place ids. The header names the log by file name only, never by full path: the path holds the Windows user name.
- **Where:** `AppDataRoot.Combine("client-log-samples")`, one `.txt` file per excerpt, written through `AtomicFile`.
- **Caps:** at most 10 files and none older than 30 days. Each save prunes the folder. Nothing deletes or touches the Roblox log itself.
- **Never sent:** no upload, and not in the support bundle. A row in `docs/PRIVACY.md` says what the folder holds.

## How

The excerpt is not cut at detection: the 20 lines after the refusal may not exist yet. `ClientLogWatch` notes the log file, the refused line's text and the time. On a later poll, at least 60 s after detection (or when the track retires), it hands the note to `IClientLogExcerpts.Keep`. Keep re-reads that one file read-only (shared read, write and delete), finds the refused line by its exact text, cuts the window, scrubs it and writes the file. Any failure (file gone, line not found, no access) logs at Debug and keeps nothing.

`ClientLogWatch` takes `IClientLogExcerpts` as an optional constructor parameter. A wiring test holds the production registration. Tests never read the real log folder and never write the real data folder (`AppDataRoot` is scoped to a temp folder).

## Not in scope

- No UI. The RoRoRo log names the excerpt file when one is kept.
- A pending note is lost if RoRoRo exits within 60 s of the refusal. The Roblox log is still on disk for about three days, so the next look by hand can recover it.
- No excerpt for shapes the watch already reads (join-game, play-with-user, the challenged private-server refusal).
