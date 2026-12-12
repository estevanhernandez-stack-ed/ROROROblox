# Run Brief: release-smoke-gate

## Ask
"Well, we need to make sure that when we do the fully automated releases that there is fully automated smoke testing. I think we have the tools available to do that, and if we don't, we can build them."

"yes, do it next, spec it through Cart"

## Source
- **Kind:** the owner's requirement after 1.44.0.0 shipped with its built binary never started; planned from repo reality
- **Location:** `evidence.md` and `design.md` in this folder; the owner's rulings are at the foot of this page. Reshapes `docs/roadmap.md` > Now 4 (the rehearsal lane) and is pulled ahead of Now 2 and 3 on the owner's word, 2026-12-11. Dashboard decision `xrL28nlhGp0jjMDT2Kxx`.

## Intent
No RoRoRo package reaches the Store commit until a script has started those exact bytes, walked the app and watched it exit cleanly, and a release run that cannot do that stops and says so instead of shipping on the unit suite alone.

## Done when
- One command takes a built package and answers pass, fail or could-not-run, with a report that names the package's SHA-256.
- Pass means: the manifest matches the stamp, the app started on a test folder, the version it logged is the stamp, the log holds no error and no unlisted warning, every routed surface opened and closed in English, the other eight languages each showed their own words, the app exited cleanly on an outside close, and the owner's real data folder, registry values and Roblox folders did not change.
- Every check has been watched failing on bits broken for the purpose.
- The real packages have been installed and started on a machine that has never had RoRoRo, x64 and arm64, without the owner's PC being free.
- A release's new surface can be shown in the running app without a real Roblox event, with no test-only code in the shipped binary, or the owner has ruled on the fallback.
- One command answers whether a published version is live on the Store catalog for both architectures, on GitHub Latest and on the update feed.
- The release playbook has the phase, and it says what an unattended run does when the smoke cannot run.

## Out of scope
- Anything against roblox.com, a real Roblox client or a real account. The smoke launches no account, ever.
- The owner's real `accounts.dat`, and any run while his RoRoRo is up on this PC: one RoRoRo at a time, and the script never closes his.
- Rehearsing a Store update landing over a running install, the Velopack N-1 to N update before publish, and the "does a dev-signed N+1 install over Store N" question: Roadmap Now 4 keeps them.
- Themes, pixel comparison against mocks, and Store screenshots: the capture harness already does these and the gate does not need them.
- A testers call. The owner's call, unchanged.
- Changes to the store-listing-console beyond one refusal (item 13, held for his word).

## Inferred
Each line is something the owner did not say.
- The gate runs the bytes inside the `.msix`, unpacked, not `dist/staging`. (from: `build-msix.ps1` deletes and rebuilds `dist/staging` on every build, so after a release it holds the sideload payload only; `evidence.md`)
- Three answers, not two: pass, fail (the bits are bad), could-not-run (the machine was busy or the lane is missing). Only pass opens the Store commit. (from: his rule, "a release run that cannot complete the smoke stops before the Store commit")
- Seeded accounts run with the network cut, so a made-up cookie is never sent to Roblox. The online pass runs on an empty profile. (from: "no automation against roblox.com"; the facts and presence lanes carry cookies; ruling 2)
- UI driving is `capture-ui.ps1` and its route file, extended. Not the dev connector's UI tools: those drive Ur Task's windows only. (from: `evidence.md`, read from the sibling repo's source)
- Warnings are held by an allow-list in the repo, each entry dated with its reason; an unlisted warning fails the run. The list is seeded from a measured run, not from memory. (from: the "validate a log field before citing it" rule)
- The new-surface rehearsal uses a stand-in client and fixture logs on the isolated machine, with no seam in the product. A gated override in the product is the fallback and needs the owner's ruling. (from: scope item 2's "cannot be reached in a shipped build"; ruling 5)
- Until an arm64 lane exists, the report says "arm64 package: not started" in those words and the submission packet repeats it. (from: this PC is AMD64; his rule against calling a run fully autonomous without naming what was never started)
- A waiver is the owner's word only, recorded in the packet in his words. (from: the 1.41 update-day ruling, same shape)
- Reports and evidence frames live under `dist/smoke/`, which is ignored by git. (from: the rule that captures stay out of the public repo)

## Rulings from the owner, 2026-12-11
His words are quoted; the reading after each is mine.
1. **When this PC is busy.** "that's when you can wait for the user or wait for the publishing stuff to say, hey, we didn't get to do this ... I don't know if there's a way to alert the user. This way they can clear up space." Reading: a busy PC is not a reason to build around him. The run alerts him, waits, and tries again; if it ends without the smoke, the release report says so. There is a way to alert: a session can send a phone notification. The two spikes still run, because the isolated lane is the only place a package can be installed or arm64 started, but the gate no longer depends on it.
2. **Seeded pass with the network cut.** "Yes."
3. **Refuse the local run while any Roblox client is up.** "No, I don't think so. I think if I start you on the path, I know what's going to happen." Reading: the smoke runs beside his Roblox clients. It still cannot run beside his RoRoRo (one instance at a time), and that is the busy case in ruling 1. What the smoke does instead of refusing: it records every Roblox client before and after, answers a startup dialog with "Continue" and nothing else, and fails the run if a windowed client ended, or a windowless one ended while a game was open.
4. **arm64 named as "not started" until an arm lane exists.** "Yes."
5. **A test-data-only override in the product as a fallback.** "No. Decide after the spike."
6. **How Store packages reach a runner.** Decided after the spike. Ruled that evening: 7 below.

## Rulings from the owner, 2026-12-11, evening
Asked after the lanes were built and merged. His words are quoted; the reading after each is mine.
7. **Do the packages the runner lane built become the release packages?** "1 yes." Reading: the Store packages a release submits, x64 and arm64, are the files `smoke-lane.yml` built on the release commit, because those are the bytes the lane started, installed and gated. They are fetched with their reports and checked by hash; a Store package is not built again on his PC. This answers question 6, and it ends ruling 4: an arm lane exists, so arm64 is no longer let through as not started.
8. **Do the lanes join the release rule?** "2 Explain this one to me." After the explanation, and a recommendation to require all three, "I'm okay with your recommendations." Reading: a release needs the runner lane's report for each Store package, the Sandbox lane's report for the signed sideload file, and a rehearsal when the release adds a surface that shows only after a Roblox event; a release that adds none says so. `smoke-gate.ps1 -Release` is that rule as a command, and it is what stands before the Store commit. What the recommendation did not say and the build chose: the gate is told which rehearsals a release must show (`-Rehearsal`), or told in a sentence that it ran none (`-NoRehearsal`), and saying nothing fails; the playbook's command runs every rehearsal file in the repo, since each is a surface a release should still show.

## Mode
attended. Specced first and stopped at the brief and list for the owner's review; he ruled on the six questions the same morning (2026-12-11).
