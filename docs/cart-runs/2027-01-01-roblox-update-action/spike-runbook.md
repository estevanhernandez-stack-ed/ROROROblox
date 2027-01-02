# Spike runbook: does Update Roblox work on a real update?

Written 2027-01-02 for a PC that has not launched Roblox since Roblox's last update, so the update is still waiting there. The owner gave the word for this run on 2027-01-02. A Claude session on that PC follows this file step by step.

The branch is `cart/build-roblox-update-action` (PR #411). Record every answer in `spike-findings.md` beside this file. Push it to the same branch.

## Read this first

**This is a one-shot run.** The first Roblox launch on the PC installs the update, and the waiting state is gone. After that, steps 3 to 6 cannot be run again until Roblox ships another version.

- Do not open Roblox, the Roblox app, or a game link in a browser before step 5.
- Do not start the Store RoRoRo or any other RoRoRo on this PC during the run.
- Do not launch any account. No step needs one.
- Use only the dev build on a test data folder (`RORORO_DATA_DIR`). Never run it against the real data folder.
- Do not touch `appStorage.json` or `RobloxCookies.dat`.
- Stop only the processes this run started. Do not end a Roblox process by hand unless a stop point below says so.

**Stop and ask the owner if any of these happen:** the installed version is not behind; a strap (Bloxstrap, Fishstrap) owns the `roblox-player` handler; a Roblox process is already running; the build fails.

## What the run answers

This run answers spike questions 1 and 2 from `scope.md`. Question 3 (an old client and a new client side by side) needs an old client running, and starting one would install the update first, so it is out. Question 4 (a batch that hits an update) needs a real Roblox release during a batch, so it is out.

| # | Question | Step |
|---|---|---|
| 1 | Does `RobloxPlayerInstaller.exe`, started with no arguments from the handler's version folder, update Roblox and exit? How long does it take? What does it leave running? | 5 |
| 1b | Does RoRoRo's flow read the result correctly (the result it shows, and its log lines)? | 5 |
| 2 | What happens when two installers start? | 6 |

The code path under test is `RobloxUpdater.UpdateAsync` and `RobloxInstallerLocator.Find` in `src/ROROROblox.Core/Diagnostics/`. The locator takes the folder of the exe that `HKCU\Software\Classes\roblox-player\shell\open\command` names and starts `RobloxPlayerInstaller.exe` from it with no arguments. The scope named `RobloxPlayerLauncher.exe`; the build uses the installer because that is the file in the version folder. If the installer does not update Roblox, that is the finding, and the file name and arguments change in those two classes.

## Step 1: confirm the PC is behind (read-only)

Run in PowerShell:

```powershell
Get-ChildItem "$env:LOCALAPPDATA\Roblox\Versions" -Directory | ForEach-Object { $exe = Join-Path $_.FullName 'RobloxPlayerBeta.exe'; if (Test-Path $exe) { "{0}  {1}" -f $_.Name, (Get-Item $exe).VersionInfo.ProductVersion } }
(Get-ItemProperty 'HKCU:\Software\Classes\roblox-player\shell\open\command').'(default)'
(Invoke-RestMethod -UserAgent 'RORORO/1.48.0.0' 'https://clientsettingscdn.roblox.com/v2/client-version/WindowsPlayer') | Select-Object version, clientVersionUpload
Get-Process Roblox* -ErrorAction SilentlyContinue | Select-Object Name, Id
Get-Process ROROROblox.App -ErrorAction SilentlyContinue | Select-Object Id, Path
```

Record in the findings: the installed version, the latest version, the version folder name in the handler command (not the whole path), and whether any Roblox or RoRoRo process runs.

- **Go on only if** the installed version is lower than the latest, the handler names a `version-*` folder under `Roblox\Versions`, and no Roblox or RoRoRo process runs.
- Check that `RobloxPlayerInstaller.exe` exists in the handler's version folder. Record yes or no. If it is missing, stop and ask.

## Step 2: build the branch

```powershell
git fetch origin
git checkout cart/build-roblox-update-action
git pull
dotnet build ROROROblox.slnx -c Release
```

The build must end with 0 errors. The test suite is not needed here; CI ran it on the PR.

## Step 3: start the sampler

In a second PowerShell window, from the repo root:

```powershell
powershell -ExecutionPolicy Bypass -File docs\cart-runs\2027-01-01-roblox-update-action\spike-sampler.ps1
```

It prints and logs every Roblox process start and exit (with its parent pid), every new, changed or removed version folder, and any change to the handler command. It writes to `%TEMP%\rororo-spike\`. Leave it running until step 6 ends. Its output holds paths under the user folder: keep it on that PC and never commit it. Quote lines into the findings with the paths cut down to the folder names.

## Step 4: start the dev build on a test folder

```powershell
$env:RORORO_DATA_DIR = "$env:TEMP\rororo-spike-data"
& src\ROROROblox.App\bin\Release\net10.0-windows10.0.19041.0\ROROROblox.App.exe
```

- The title must read `RoRoRo [test data]`. If it does not, close it and stop.
- Wait about 60 seconds. RoRoRo reads Roblox's latest version 30 seconds after the window first shows.
- Record whether the Roblox line says Roblox has an update, and whether it shows an **Update Roblox** button. Take a screenshot.

If the line does not show after 2 minutes, use **Tools > Update Roblox** in step 5 instead, and record that the line did not show. That is a finding about the notice, not a reason to stop.

## Step 5: update through RoRoRo (questions 1 and 1b)

1. Note the clock time to the second.
2. Click **Update Roblox** on the Roblox line.
3. Do not click anything else until RoRoRo shows a result. Watch the sampler.
4. Record:
   - the time RoRoRo showed its result, and the words it showed (a screenshot);
   - every sampler line from the click to the result: which processes started, their parents, and when each exited;
   - whether a new `version-*` folder appeared, whether the old one was removed, and whether the handler command changed;
   - whether any Roblox window opened (a launcher window, a progress bar, the Roblox app);
   - what is still running 60 seconds after the result.
5. Run the step 1 commands again and record the installed version.

**Stop points:**
- If no installer process starts within 15 seconds of the click, stop. Record what RoRoRo showed and the RoRoRo log lines (step 7).
- If RoRoRo shows "took too long" (5 minutes), leave the installer running. Record what runs, then wait up to 10 more minutes for the installer to exit on its own, and record whether the version changed.
- If Roblox opens a window that asks for a click (a prompt, a sign-in, a game), do not click it. Take a screenshot, record it, then ask the owner.

## Step 6: two installers (question 2)

Roblox is current now, so this step shows how two installers behave on a current install, not on a real update. Say so in the findings.

1. Note the clock time.
2. Start the installer twice, about 2 seconds apart, from the current version folder. Read the folder from the handler command again first, because the update changed it:

   ```powershell
   $cmd = (Get-ItemProperty 'HKCU:\Software\Classes\roblox-player\shell\open\command').'(default)'
   $dir = Split-Path ($cmd -replace '^"([^"]+)".*$', '$1')
   $installer = Join-Path $dir 'RobloxPlayerInstaller.exe'
   Start-Process $installer; Start-Sleep 2; Start-Process $installer
   ```

3. Record from the sampler: both pids, whether the second one exited at once, how long each ran, and whether any window or error showed.
4. Within 30 seconds of the two starts, click **Tools > Update Roblox** in RoRoRo. Record the result it shows and its log lines. This tests the path that waits on an installer already running.

**Stop point:** if an installer is still running 10 minutes after the start, do not end it. Record it and ask the owner.

Then stop the sampler with Ctrl+C and quit the dev build from its tray icon.

## Step 7: collect RoRoRo's log

The dev build logs to `%TEMP%\rororo-spike-data\logs\`. Copy every line that contains `Roblox installer`, `Roblox update`, or `Handler version` into the findings. These lines carry versions and pids only, never a path. Check that before you paste.

## Step 8: write the findings

Write `docs/cart-runs/2027-01-01-roblox-update-action/spike-findings.md` with:

1. **Verdict for each question.** Example: "1: yes. The installer updated 0.7xx to 0.751 in 48 s and exited. Nothing was left running."
2. **Timeline:** the click time, each process start and exit, the folder and handler changes, and the result time.
3. **What RoRoRo showed** against what happened. Say whether the result it showed was right.
4. **What the code must change,** if anything: the file name, arguments, the 5-minute cap, the 2-second poll, the process name `RobloxPlayerInstaller`, or the "already current" logic.
5. **What was not answered:** questions 3 and 4, and anything a stop point cut short.

Before you commit, check the file for any path under the user folder. The pre-commit hook and CI fail on a local user path. Then commit and push to `cart/build-roblox-update-action`:

```powershell
git add docs/cart-runs/2027-01-01-roblox-update-action/spike-findings.md
git commit -m "docs(spike): record the Update Roblox installer spike"
git push
```

Do not merge PR #411. The owner decides that after reading the findings.
