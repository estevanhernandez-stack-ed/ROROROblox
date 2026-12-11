# Evidence: what exists today, read on 2026-12-11

Everything below was read from the tree at `e2c80a0b` (main, 1.44.0.0) and from two sibling repos.
**Nothing was started, installed or launched for this pass.** A line marked "not run" is a reading of
source, not a measurement, and the first item on the run list turns the important ones into
measurements before anything is built on them.

## The gap

1.44.0.0 was certified and published on 4,850 unit and 27 harness tests. No package was installed and
no built binary was started, by a person or a script, between `dotnet publish` and the Store commit.
The release playbook (`docs/store/release-playbook.md`, phases 1 to 8) has no step that starts the app.

## What can already drive RoRoRo's windows

| Tool | What it does | Limit |
|---|---|---|
| `scripts/capture-ui.ps1` (PowerShell 7) | Attaches to the one running `ROROROblox.App`, opens each surface in `docs/ui-routes.json` through UI Automation patterns (Invoke, Select, Expand, window close), no keyboard or mouse. `-Verify` opens and closes every routed surface and returns pass or fail. Deny lists by name and by id abort the run on anything that stops clients, removes accounts or launches. Scans UIA text for secrets before writing a PNG. | It attaches; it never starts the app, and it refuses when two RoRoRo processes exist. `-Verify` exits 0 or 1, and a deny-list hit aborts the run. A capture run that gets fewer than half its surfaces fails. |
| `docs/ui-routes.json` | 18 surfaces, 14 routable, 4 skipped with reasons (empty main window, tray menu, Squad Launch, Join by link). | The 14 cover 5 of the app's 23 windows: `MainWindow`, `ShellWindow` (ten pages and tabs), `ThemeBuilderWindow`, `WelcomeWindow`, `ExportAccountsWindow`. |
| `scripts/sweep-languages.ps1` | Switches language live through the picker by native name and proves it by reading the Settings button back. | Default list is six cultures; its map knows nine. The proof for a non-English culture is "not the English word", not "the right word". |
| Opt-in capture tests | Render real views in the test process: `RORORO_CAPTURE_ROWS` (19 references), `_RATING`, `_ROBLOX_LINE`, `_SIGNIN_RESET`, `_UPDATE_BUTTON`, `_PULSE`, `RORORO_MARKETING_*`, `RORORO_REPLAY_ROBLOX_LOGS`. | In the test host, not in the built app. They prove the view code, not the package. |
| `scripts/install-local-msix.ps1` | Installs a sideload MSIX locally. | Cannot be used on a PC with the Store build installed (same identity, `0x80073CFB`). That is every PC the owner uses. |

**A correction to the roadmap.** Roadmap Now 4 says "`RORORO_DATA_DIR` and the dev connector's UI tools
exist". The UI tools (`ui_snapshot`, `ui_press`, `ui_read`, `ui_set`, `ui_wait`, `ui_windows`) are on
the unmerged `feat/ui-driver-dev` branch of the `rororo-ur-mcp` sibling repo (head `30fbc02`), and
that code drives **Ur Task's** windows only: `UiaSurface.ProcessName` is `626labs.ur-task` and
`UiDriver.MainTitle` is `RoRoRo Ur Task` (read from source, not run). They cannot walk RoRoRo.
The tool that can is `capture-ui.ps1`.

## How a run on a test folder behaves (source, plus the November runs)

- `Program.Main` calls `AppDataRoot.Configure(isPackaged, isVelopackInstalled, rawValue)`. Packaged
  means package identity; a Velopack layout means `Update.exe` one level above the app folder. A
  payload unpacked from an MSIX into a plain folder is neither, so it should honour `RORORO_DATA_DIR`.
  **Not run for an unpacked MSIX.** The November runs (three, zero differences in the real folder and
  registry) used a `bin\Release` build.
- The single-instance guard is a `Local\` mutex plus a named pipe; the plugin pipe and the Roblox
  singleton name are machine-wide. `RORORO_DATA_DIR` isolates none of them.
- **A RoRoRo start acts on Roblox processes.** Startup re-attaches to windowed clients by title,
  raises the leftover dialog for strays, and can end a windowless client (measured 2026-11-17: a
  test-folder run ended one tray client). With a game open that is the #309 line.
- A fresh profile raises the Welcome window. A seeded profile with accounts starts background reads
  that carry each account's cookie to Roblox (presence, facts), behind `AccountBackoff`.
- `accounts.dat` is DPAPI-protected for the current user, so a seeded vault has to be written on the
  machine that reads it, by code that uses `AccountStore`.
- `dist/staging` is deleted and rebuilt by every `build-msix.ps1` run. After a release build it holds
  only the last flavour built (for 1.44, the sideload x64). The Store x64 payload exists only inside
  its `.msix`.
- This PC is AMD64. The arm64 package cannot be started here. CI already runs `windows-11-arm`.

## Lines and files a check can anchor to (source, not yet validated)

| Fact | Where |
|---|---|
| Version the binary believes | log line `ROROROblox starting (v{Version}, OS …)` (`App.xaml.cs`) |
| Test-data mode on | window title `RoRoRo [test data]`; a Warning naming the folder |
| Second instance | `Another instance is running; signaling and exiting.` |
| Startup stopped at a gate | `Startup abandoned at …` (three variants) |
| Clean exit | `ROROROblox exiting (code {Code}).`; `last-exit.json` (`LastExitRecorder`), clean unless a crash or session end was recorded first |
| Crash | `Unhandled WPF dispatcher exception.` (Error); `Unhandled AppDomain exception` (Critical); the next start logs `Previous session ended: …` |
| Log file | `<data folder>\logs\rororoblox-.log` (rolling) |
| An outside close | a posted `WM_CLOSE` to any RoRoRo window quits the app (`ThreadCloseWatcher`); a sent close only closes that window |
| Update check | skipped unless `UpdateManager.IsInstalled` |

Known from the field, to be re-measured rather than assumed: every exit logged
`ServiceProvider.DisposeAsync did not complete within 2s; abandoning.` on 1.35 and 1.39.

## The did-not-land row (1.44) and what would show it in a running app

`MainViewModel` owns `ClientLogs = new ClientLogWatch(() => SignInLogDirectory)`. `SignInLogDirectory`
is an `internal static` that defaults to Roblox's real log folder and is set only by tests. The watch
is fed by tracker events: `OnAttached(accountId, robloxUserId, pid, attachedAtUtc)` and `OnExited`.
A log is bound to a client by its creation time (4 s before to 10 s after the attach) and its join
line. The startup scan (`RunningRobloxScanner`) attaches to any `RobloxPlayerBeta` window whose title
matches a saved account.

So on a machine with no real Roblox, a stand-in process with that name and title, plus a fixture log
written into that machine's own Roblox log folder at the right moment, would reach the row through
the shipped code path with no test code in the product. **Not run; a spike on the run list.** On the
owner's PC this is off the table: the log folder there is Roblox's real one.

## The isolated lane: two candidates, both unmeasured

| | GitHub runner | Windows Sandbox on this PC |
|---|---|---|
| Exists | `ci.yml` uses `windows-latest` and `windows-11-arm`; `release.yml` builds and packs on `windows-latest`. | `WindowsSandbox.exe` is present in System32. Not launched. |
| Unattended | Yes, and needs nothing from this PC. | Opens a window on the owner's desktop; one instance at a time. |
| arm64 | Yes. | No. |
| Not known | Whether a hosted runner's session lets WPF show a window and UI Automation drive it. How the unsigned Store packages reach it (they are not release assets). | Whether it runs the kit unattended from a logon command; PowerShell 7 is not in the image; whether an unpacked Store payload can be registered as a package there. |
| No real Roblox, no real accounts | Yes. | Yes, and networking can be switched off in the `.wsb`. |

The roadmap credits a Sandbox kit to RBX15 (2026-11-03). A search of the local
`RBX15-Shirt-and-Pants` clone for "sandbox" and `.wsb` found only the MSIX readme's unrelated use of
the word. The kit may live on the other machine or on a branch; it was not found here.

## Post-publish facts already checked by hand each release

- Public catalog: `displaycatalog.mp.microsoft.com/v7.0/products/9NMJCS390KWB` carries
  `626LabsLLC.RoRoRoBlox_<version>_x64__…` and `_arm64__…`. Lag after the publish click measured at
  7 to 8 minutes, twice.
- GitHub: `releases/latest` names the tag; the Setup link answers; `releases.win.json` names the
  version; the signed compat pair and `plugins-catalog.json` are attached.
- Pages: the support page and the privacy page answer 200.
