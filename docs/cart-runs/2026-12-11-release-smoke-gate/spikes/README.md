# Spike files (run-list items 8 and 9)

Kept as the starting point for item 10. Nothing here runs from where it sits. Item 10 was built
from them the same day: `scripts/smoke/installed.ps1`, `.github/workflows/smoke-lane.yml` and
`scripts/smoke/sandbox-lane.ps1` are the tools; these files are the record of how the questions
were first asked.

`standin/` is item 11's spike as it ran on 2026-12-11: `StandIn.cs` (the stand-in client),
`inside.ps1` (what ran in the sandbox) and `run.ps1` (the host half). It held on the first run;
`scripts/smoke/rehearse.ps1` and `sandbox-lane.ps1 -Rehearsal` are the tools built from it.

- `runner/spike-runner-smoke.yml` is the throwaway workflow as it ran on the `spike/runner-smoke`
  branch (runs 48859565423 and 48861249472). It is outside `.github/workflows`, so GitHub does not
  see it.
- `sandbox/rororo-spike.wsb`, `run.ps1` and `walk.ps1` are the Windows Sandbox kit. The `.wsb`
  names two host folders: a kit folder (read-only in the sandbox as `C:\kit`) holding these two
  scripts, a copy of an installed PowerShell 7 as `pwsh\`, the sideload package, `signer.cer`
  (the public certificate read out of the package's own signature with
  `Get-AuthenticodeSignature`), an unpacked Store payload as `store-payload\`, and
  `repo\scripts\capture-ui.ps1`, `repo\scripts\smoke\`, `repo\docs\ui-routes.json`; and an
  empty results folder (writable as `C:\results`).

Start it with `wsb start --config <the file's text>` and then `wsb connect --id <id>`. Results and
what they mean: `../known-answers.md`.
