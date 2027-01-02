# Evidence: Update Roblox action and the compat ceiling (roadmap Next 8)

Read from the tree at `5c9233c6` (main, v1.48.0.0) on 2027-01-01. Facts only; the scope is in `scope.md`.

## The compat banner cannot fire today

- `RobloxCompatChecker.CheckAsync` (`src/ROROROblox.Core/RobloxCompatChecker.cs`) compares the installed version with `knownGoodVersionMin` and `knownGoodVersionMax` from the signed `roblox-compat.json`, using `Version.TryParse`.
- The installed read (`GetInstalledRobloxVersion`) returns the raw `FileVersion`, which Roblox spells `0, 748, 0, 7481526`. `Version.TryParse` rejects it, so `CheckAsync` returns no drift every time.
- `RobloxVersion.TryParseInstalled` (`Core/KnownIssues/RobloxVersion.cs`, since v1.41) already normalises that spelling. Its comment says the drift banner cannot fire and was "deliberately not fixed here".
- The published ceiling is `0.729.24.7290838`, dated 2026-07-10. The installed client was 0.748 in November. Fixing the parse alone puts a drift banner on every install.
- `GetInstalledRobloxVersion` orders version folders by `LastWriteTimeUtc`, which moves when a client runs. Its own comment (F-104) says it does not answer "what will run"; `GetHandlerRobloxVersion` does.

## What already exists for Roblox updates

- `RobloxUpdateProbe` (`Core/Diagnostics/RobloxUpdateProbe.cs`): a process scan for `RobloxPlayerInstaller.exe` and one GET of `clientsettingscdn.roblox.com/v2/client-version/WindowsPlayer`, compared parsed since v1.41.
- The update notice (v1.41): "Roblox has an update. The next launch installs it." It is a statement, not a warning. It is off under Bloxstrap or Fishstrap.
- The pre-warm gate (v1.7): a batch launch starts the first client and holds the rest up to 120 s while Roblox installs.
- The known-issues feed: a signed list that can name Roblox versions and is pushed with the `compat` workflow. It is the other candidate for "tell users a Roblox version is bad".

## What the roadmap says (section 8)

- The action runs Roblox's own installer once, waits for parity, and replays the launch.
- Lessons from RoRoRo Mac: a strict-equality gate dead-ended when the version endpoint ran ahead of what the installer would install, so gate only when numerically behind and offer "Launch anyway"; a 180-second wait was too slow. (The Mac clone on this PC does not hold the driver; the lessons are taken from the roadmap.)
- The spike is open: does `RobloxPlayerLauncher.exe` self-update when run with no link, and does the Windows installer hold a single-instance lock?

## Rules this work meets

- No launch path awaits a Roblox feed (`NoFeedInLaunchPathFenceTests`). A pre-launch version gate is a launch path.
- The macro wall: starting Roblox's own installer is a process start, not input. It goes in the reviewer letter by name.
- Owed live since 1.41: the update-day runs on Roblox's next client day.
