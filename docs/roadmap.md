# RoRoRo roadmap

Drafted 2026-12-10 on `main` at `c197512` (v1.43.1.0 live on both channels the same day). A forward
plan, not a record: [feature-ledger.md](feature-ledger.md) says what shipped,
[features.md](features.md) says what exists, [decisions.md](decisions.md) says why. This file says
what comes next and in what order. **The owner ratified the Now list the same evening: all five,
in this order.** Each is a dashboard task named "Roadmap Now N".

Sizes: **S** is a day or less, **M** is one item of a release cycle, **L** is its own cycle.

## The verdict

**RoRoRo does not need more surface to grow. It needs launches that explain themselves, a plan for
the day Roblox breaks, a way to rehearse a release before users do, and one feature a release that
matches the picture on the listing.**

The numbers behind that, read 2026-12-10 from the Store analytics API (a lower proxy than Partner
Center's own counter, good for pace and trend):

| Question | Answer | A month ago (2026-11-10) |
| --- | --- | --- |
| Store installs, lifetime | 10,390 through 12-09 | 6,501 |
| Pace | 141 a day over 14 days | 146 a day |
| Daily users | 487 a day, 60 of them new | 359 a day, 56 new |
| Ratings | 40, average 4.55 (thirty-one 5-star, two 1-star) | 20, average 4.40 |
| Funnel, 30 days | 2,517 listing views, 43% press Get, 59% of those install | 1,955 views, 54%, 58% |
| Devices reporting a crash or hang | about 20 a day, 389 hung and 169 crashed in 30 days, nearly all with no name and no stack | about 17 a day |
| Reviews with text and no reply | 7 | 4 |

Three readings:

1. **Acquisition runs without help.** The pace has held between 115 and 147 a day for seven weeks,
   and 97% of tracked clicks are Store traffic. Nothing below is aimed at finding strangers.
2. **The rating ask is probably working.** v1.37 added it on 2026-11-11. The 6,501 installs before
   it produced 20 ratings (0.31%); the 3,889 since produced 20 more (0.51%), and the average rose.
   That fits the ask and does not prove it. Either way the two 1-star reviews ("hacked my account",
   "stole my robux") are now 2 of 40 instead of 2 of 20.
3. **Retention and reliability are where users are lost.** 10,390 installs hold 487 daily users,
   and the spread by market has not moved in a month. Active user-days in 30 days per acquisition
   in 90: Thailand 5.9, the Philippines 5.9, India 5.8, the US 3.7, against Poland 1.1, the UK 1.1,
   Brazil 1.0 and Germany 0.9. Two of those four have a localized UI and one speaks English, so
   language alone does not explain it. The newest review with a complaint, written on 1.42.2:
   "when I try to launch 2 accounts it just only opens 1 roblox instance." Which of the known
   causes that was is not known, and the app did not tell the user either.

Outside the Store, a short web read found nothing new since the November survey: Roblox Account
Manager ships multi-instance disabled by default, MultiBloxy's README says Roblox is blocking it,
Bloxstrap's multi-instance lives on in a fork, and a newer Python tool's release notes say Roblox
"broke multi-instancing again." The whole field breaks when Roblox changes something. RoRoRo's
answer to that is the signed feed, and it has never been drilled. That is the argument for the
second Now item.

## Now

The next release or two. Ordered.

### 1. Say why an account did not land (M)

**Shipped in 1.44.0.0, 2026-12-11.** Still owed: the first real occurrence read against the build (run list item 11 in `docs/cart-runs/2026-12-10-say-why-not-landed/`).

**What.** When a launch does not end in a game, or a game ends, the row says which thing happened:
Roblox's human check came up, the join was refused, the sign-in was refused (shipped in 1.43.1),
the session expired, or the client was dropped and with which of Roblox's own codes. The same
reason rides the phone alert. The response half already exists: since v1.36 an account can carry
the follow mark, a marked account never joins directly, Launch All counts the marked ones in its
banner, and the user clears the mark. What is missing is the recognition, so the mark is set by
hand today, after the user has worked out for themselves what happened. Once the app can name the
state, it can offer the mark.

**Why.** Three tasks circled one gap (captcha-marked accounts, expired against re-verify, the Ur
Reset plugin idea), and the cluster note on the first has said since August that they should be
scoped together. What changed is the method. Those tasks waited on an unproven guess, that a 403 on
the API means the check shown in the client. 1.43.1 stopped guessing: it reads one line of Roblox's
own client log and acts only on that. A `challengeDisplayed` watch with a row mark and a phone
alert was proposed on 2026-12-04 for 1.43 and not built. PS99 Ops has been reading the disconnect
codes by hand since October (277, 278 for an idle disconnect, 267 for a kick, 542 for the age
gate), and nothing in `src/` recognises any of them: today they all read as "dropped out".

**First move.** A known-answer table before any code: for each outcome, the log line that marks it,
checked against launches whose outcome is known. A field nobody validated built the 1.42.1 hold on a
false premise. No staged refusals or challenged launches without the owner's word.

**A line the design must hold.** Ur Task's decisions of 2026-12-03 say that relaunching through a
human check got an account locked, and that the check clears in the phone app (read from their
titles, not in full; read them before the spec). So this item names the state, says where it
clears, and cools the launch off. It never relaunches into a check.

**Carries.** What is left of two older dashboard tasks, "Captcha-marked accounts" and "Distinguish
session expired vs needs-2FA-reverify". Both read as not started and both mostly shipped in v1.36
(the follow mark, and the Needs verification badge set from a measured challenge on the ticket
request); the part neither reached is the check shown inside the client. Limited accounts are still
left out of Launch All and counted in its banner. The Ur Reset plugin stays Later, for disconnects
only. Route the design through Vibe Cartographer.

### 2. Be ready for the day Roblox breaks, and reachable when it does (S, mostly documents)

> **The documents were written 2026-12-11** (branch `docs/ready-for-roblox-day`): two issue forms
> under `.github/ISSUE_TEMPLATE/`, [support/faq.md](support/faq.md),
> [store/incident-playbook.md](store/incident-playbook.md) and
> [store/campaign-ids.md](store/campaign-ids.md). **One line below changed on the way:** the "something
> broke" form does not ask for the support bundle. A source read the same day found the bundle
> holds account names, Roblox user ids and the Windows user name (no cookie path was found), so a
> public issue takes the version, the channel and the snapshot's text, and the bundle goes by email
> to support@626labs.dev. **Still open:** the FAQ's links from About and the Store listing (a
> release and a listing write), the drill (the owner's word), the Discord route (the bot's
> credential detector is still not verified), campaign ids on the hub, the plugin READMEs and the
> clan posts (other repos, and the owner's posts), and the seven review replies.

**What.** Pieces from the ready-for-100k board that are still not in the tree, plus two small ones
the cross-project sweep turned up:

- **Issue templates.** There is no `.github/ISSUE_TEMPLATE/`; an issue opened from About is a blank
  form. Two templates: something broke (version, channel, Windows version, the support bundle), and
  an idea. Both say the issue is public and nothing with a cookie belongs in it.
- **An FAQ**, linked from About and the listing. First entries from what people actually write:
  launched two and got one, SmartScreen on the direct download, "Error Code: 403", the human check
  ([support/roblox-human-check.md](support/roblox-human-check.md) exists already), Roblox running
  before RoRoRo.
- **An incident playbook** (`docs/store/incident-playbook.md`): how to tell a mutex rename from a
  bad client from an endpoint change from an account-side check, the first 30 minutes (known-issues
  entry, the `compat` run, a Discord post, a pinned issue), and when a binary fix is warranted.
- **A drill.** One known-issues push on a quiet day, timed from merge to the moment it shows in a
  running app. Nobody has measured that delay. Store certification took about 32, 34, 26 and 11
  hours on 1.41, 1.42, 1.43 and 1.43.1, so the feeds are the first response and a binary is the
  second.
- **A support route for people with no GitHub account.** The hub's Discord support bot already maps
  a RoRoRo thread, and nothing in the app links to it. Before any link ships: confirm the bot's
  credential detector catches a pasted cookie. Not verified by the sweep.
- **A campaign id on every Store link** RoRoRo controls (plugin READMEs, clan posts, the hub). Today
  only the README's two links carry one, so nothing can say where installs start.

**Why.** Daily users are up 36% in a month and the only signals are reviews, Discord and unstructured
issues. Seven reviews with text have no reply; replies are the owner's click and cannot be edited
after Send, so the wording gets settled first.

**Also here.** The three update-day runs owed since 1.41 still wait on Roblox's next client day.

### 3. Plugins tell you when they have an update (M)

**What.** A notice outside the Plugins window when an installed plugin has a newer version, and an
update that stops the running copy, replaces it, starts it and keeps consent. Also the two defects
seen live on 2026-11-26: a plugin that exits with code 0 inside a second is told apart from a crash,
and a banner that retires its Restart button says where Launch is.

**Why.** The owner asked for it on 2026-11-26 after needing an install link to update Ur Task
(issue #303). The update state already exists for direct downloads and sits behind
`MarketplaceEnabled`, so the Store build shows nothing; the owner's own Store install sat on an old
Ur Score for that reason in October.

**Open, and it gates the design.** Whether an update check fits what Store policy 10.2.2 was
certified against. The candidate that needs no catalog: remember the URL pasted at install, re-read
that manifest on a schedule, and offer the same consented install again. The owner's call, and
possibly Microsoft's.

### 4. A rehearsal lane, so "owed live" stops growing (S to M)

> **Reshaped 2026-12-11.** The owner pulled a release smoke gate ahead of Now 2 and 3 the day
> 1.44 shipped with its built binary never started ("when we do the fully automated releases ...
> there is fully automated smoke testing"). Built on `spec/release-smoke-gate`:
> `scripts/smoke-release.ps1` starts each built x64 package on a test data folder, in two passes,
> the second on a made-up profile from `tools/SmokeSeed` with the network cut;
> `scripts/smoke-gate.ps1` stands before the Store commit; `scripts/verify-published.ps1` stands
> before GitHub Latest; the release playbook has the phase (4b). The isolated lane was built the
> same day, both ways: `.github/workflows/smoke-lane.yml` builds and installs the Store package on
> x64 and arm64 runners, and `scripts/smoke/sandbox-lane.ps1` installs the signed sideload package
> in Windows Sandbox. It joined the release rule on the owner's ruling the same evening: the
> runner-built Store packages are the ones a release ships, and `smoke-gate.ps1 -Release` asks
> for every lane (playbook Phases 3c and 4b; no release has run under it yet). A release's new surface is
> rehearsed there too: `sandbox-lane.ps1 -Rehearsal` showed 1.44's human-check row on the shipped
> package with a stand-in client, the same day. The Velopack Setup has a lane too since that
> evening (`scripts/smoke/setup-lane.ps1`, run before GitHub Latest); what no lane starts is one
> Setup-installed version updating to the next. The nine languages joined the smoke the same day. **One line below is wrong:** the dev connector's UI tools drive Ur Task's
> windows, not RoRoRo's. RoRoRo's UI driver is `scripts/capture-ui.ps1` with `docs/ui-routes.json`,
> and walks on a test data folder now exist, inside the smoke. Run folder:
> `docs/cart-runs/2026-12-11-release-smoke-gate/`.

**What.** Every release since 1.41 has shipped with a list of things seen only in tests: the
update-day runs, the Store update button, a Store update landing with games open, the sign-in
balloon, the first reset on a Store install. The list grows because there is nowhere to rehearse.
Four pieces, each already working in a sibling project:

- **A Windows Sandbox kit** (from RBX15, 2026-11-03): a scripted session with the dev cert trusted
  only inside it, and an evidence report. The October note that ruled Sandbox out was written on a
  Windows 11 Home machine; Dunder runs Pro. Whether a Roblox client runs inside Sandbox is not
  known, so the first use is what needs no client: the clean-profile first run in pt-BR and pl that
  the November board asked for and nobody has done.
- **One question worth an hour.** The rule "the sideload build cannot be installed where the Store
  build is" came from installing 1.33 over 1.33. RBX15 updated a Store-signed 4.1 to a dev-signed
  5.0 of the same identity in place. If a dev-signed N+1 installs over Store N, the Store update
  path can be rehearsed with games open before certification. Untested here; try it in Sandbox or
  on a second PC, never over the live vault.
- **Scripted UI walks on a test data folder** (from K0ii Score and Ur Task). `RORORO_DATA_DIR` and
  the dev connector's UI tools exist; no walk scripts do. The second reset button, the latch and
  the balloon are the first three walks.
- **A testers call.** The 626 Labs testers program has nine calls and none for RoRoRo. It scoped
  itself to apps under about 10,000 installs, so the omission may be deliberate. The owner's call.

**Why.** A bug seen live is fixed only when the same live run passes, and each December release
shipped part of its work without one.

### 5. Measure what RoRoRo costs while idle, then cut it (S to measure, M to fix)

> **Measured 2026-12-11, and nothing to cut.** RoRoRo idles at about 1% of one core with zero,
> one or two Roblox clients (0.59% on an empty profile, 0.86% with one client, 0.94% with two),
> and minimising saves nothing. The one lead for the hangs from the code read, a title write to
> a frozen client's window with no time limit, was tested and is wrong: the write returns in
> under 10 ms on a window that has stopped answering. No fix is proposed. Not measured: eight
> clients (the second launch drew a human check and launching stopped), a slow PC, and
> RoRoRo's own UI thread during a session. What the hang count is made of is still not known.
> Record: [investigations/2026-12-11-idle-cost.md](investigations/2026-12-11-idle-cost.md).

**What.** The measurements the 2026-11-16 board left open, on one PC with zero, one and eight
clients: the per-client title and caption writes every 1.5 seconds whether or not anything changed,
the full process snapshot every 5 seconds, input sampled at 10 Hz with no accounts, and presence
polling every saved account every 25 seconds whether or not it is running. Those cadences are as
the board read them; re-read the code before measuring. Then fix what the numbers name.

**Why.** Hangs are the largest failure count in the Store data (389 devices in 30 days against 169
crashes) and Microsoft names almost none of them. The one written lead is a review: "a blank
windows with this open makes my pc freeze and stutter." Whether idle cost is behind the hangs or
the weak markets is not known, which is why the measurement comes before any fix.

## Next

One to three releases out. Each is ready to be scoped; none is started.

### 6. Arrange my windows (M)

One action that lays the running clients out on a monitor: a grid for N, sized to the work area. The
May competitive matrix marked window tiling as a real gap, nothing in the tree does it, and the
product's own picture (the eight-client wall in the trailer and the listing) is a layout the user
has to build by hand today. Placing a window is not input and not injection; it is the same class
of call as the title and caption tint RoRoRo already sets on a client's window. It still goes in
the reviewer letter by name.

### 7. Find a server (M)

Pick a public server by how many people are in it and join with any account. The launch half
exists since v1.14 (`LaunchTarget.GameJob`); nothing calls a server-list endpoint. Run EndpointProbe
first: cursor-only paging, the sort key, the 429 behaviour, whether it needs a cookie, and whether
the endpoint is a documented public one. Two honest caveats belong in the UI: Pet Sim 99 re-routes
an alt to its own world after the join, and a full server queues. Came from the owner's kid and
from the competitive matrix independently.

### 8. An Update Roblox action, and a compat ceiling that can fire (M)

The rest of the Roblox update driver task: an action on the update notice that runs Roblox's own
installer once, waits for parity, and replays the launch; and a refusal to start a multi-instance
launch while stale. RoRoRo Mac shipped the driver and has two lessons logged: a strict-equality
gate dead-ended when Roblox's version endpoint ran ahead of what the installer would install, so
gate only when numerically behind and offer "Launch anyway"; and a 180-second wait was too slow.
The spike is still open: whether `RobloxPlayerLauncher.exe` self-updates with no URL, and whether
the Windows installer holds a single-instance lock.

With it: `knownGoodVersionMax` is 0.729.24 from July against an installed 0.748 in November, and
the drift check cannot fire anyway, because `RobloxCompatChecker` still parses the installed version
with `Version.TryParse`, which rejects Roblox's comma spelling. Fixing the parse alone puts a warning
on every install. Fix the parse and move the ceiling in one change and let the `compat` run own it,
or remove the banner and say the known-issues feed is the mechanism.

2027-01-02: built on branch `cart/build-roblox-update-action`, not released, spike pending.

### 9. Alert when a number stops, not only when it crosses (M)

The alert router fires on a breach, a recovery, an idle account and an uptime mark. Nothing fires
when a metric stops arriving or stops moving, so a dead reporter, a held number and a quiet one look
the same. Ur Task hit the field version on 2026-11-29: the keep-alive ran while coins sat frozen
for 20 minutes. The router, the mute and the quiet period already exist; this is one new kind.

### 10. Plugin host debts (S each)

- A plugin's sound ignores Silent (#230, in progress): expose the preference to plugins.
- Plugin integration tests rot when the host surface changes (#302): trigger the plugin's
  host-integration job from this repo, so a host change that breaks Ur Task is red the same day
  instead of a month later.
- The startup sweep ends `ur-mcp` servers that an agent started (logged 2026-12-04): spare plugin
  processes whose parent is not RoRoRo, and log image names.
- A polite stop. The host ends a plugin by killing its process tree. A stop RPC would serve that
  and a host-brokered "stop all plugin input" switch: the host observes one hotkey and tells
  consented plugins to stop, which stays inside the macro wall. Speculative; Ur Task may already
  hold half of it.
- Host window geometry for docking (#67).

## Later

Named so they are not lost. Not scheduled.

- **Read the listing experiment** when variant B ends on 2027-02-20, then the image work that waits
  behind it: recapture screenshot 8, widen the console's screenshot writes, settle the screenshot
  order, the tr and id Store frames, and the tr and id product names. No listing image changes
  before that date.
- **Hints in place**: one-time, per-surface hints for plugins, phone alerts and Follow, the way the
  Mod Launcher and K0ii Score do it. Waits on what the pt-BR and pl walk finds.
- **Install the Store update from the button.** Only the probe exists; the in-place install through
  the Store API was proposed on 2026-11-17 and not built. Waits on seeing the button at all.
- **Phone alerts for Roblox outages**, off the status feed. Logged as the first follow-up to 1.41.
- **Ur Reset** (plugin): relaunch an account that was disconnected. Never one that is on a check.
- **A batch re-auth queue**: one pass through every expired account instead of one row at a time.
  Never a silent refresh.
- **A resident light mode** (L): hold the mutex from a startup task with the window summoned on
  demand. `DisabledByUser` is final and the user owns the switch.
- **Adopt an already-running Roblox** as a sideload plugin. Never in the Store binary.
- **Game map mapping** (plugin lane, from the owner's kid). Talk to him before scoping; the line
  between layout knowledge and reading live game state needs checking against Roblox's terms first.
- **Reach outside the Store**: a narrated walkthrough and a vertical cut on the pipeline RBX15
  built (off-Store video is untouched by the listing freeze), an arm64 direct download the way
  Sanduhr ships one (demand unknown), and the next UI language picked from the market table.
- **From the old README list:** a per-account encryption envelope, per-account WebView2 profiles, a
  winget community manifest for the direct download, and a guarded single cookie paste-import (the
  highest review-risk shape of anything here).
- **Small rows from November's and December's decisions**, each logged and none built: a retry when
  a store save's rename is denied, and a retry instead of the corrupt dialog on a vault I/O
  failure; the false stale-tray warning for a pid RoRoRo itself just ended; no record of the last
  memory warning for a read after a crash; the Launch-multiple dot has no per-account accessible
  name; no size cap on the update probe's body; landing verification for a plugin's server-targeted
  launch.
- **Stability rows still open from the 2026-11-16 board** (not re-checked for this draft): two
  accounts cross-wired in a batch, plugins hearing `AccountLaunched` twice on a relaunch, the
  unguarded `Dispatcher.Invoke` sites, #221 and #260.

## Owed live checks

Not features. Each is one observation that closes a claim a release already made. Item 4 is the
structural answer; these are the current list.

- **The Store update button.** Never seen working. The probe has logged "no update waiting" on
  every check through 2026-12-09; the first Store-build session after 1.43.1 went live is the
  first one that can log a find.
- **From 1.43.1:** the sign-in balloon, and the first reset on a Store install, a direct download
  and a second PC. No staged refusal without the owner's word.
- **From 1.43:** a Store update landing with games open on the fixed build, and Clear strays with
  games open.
- **From 1.41:** the update-day runs, on Roblox's next client day.

## Lines that do not move

No "Roblox" in the product name. No "safe", "undetectable" or ban-proof claim. No telemetry. No
automation against roblox.com. The Store binary never synthesizes input or injects into the client;
power arrives as a consented plugin or not at all. No FastFlag editing, no client mods, no silent
cookie refresh, no version pinning.

## Housekeeping the sweep turned up

For the next backlog grooming, not for a release:

- **"AI connector" task** reads as not started; the sibling repo `rororo-ur-mcp` is at v0.4.1
  (2026-10-23). Verify and close.
- **The Store readout printed one row per market instead of the sum** (US 244 active user-days
  where the total is 3,668), because the API now answers two rows a market. Fixed on this branch.
- **"Localization wave 2" task** is In Progress; Turkish and Indonesian shipped in 1.43.
- **"Rest test readout" task** (high) was due after 2026-12-06 17:00 CST. State not known from here.
- **Issue #52** (version and channel in Diagnostics) looks done: the page reports the install
  channel. Verify and close.
- **The translation verifier still flags a localized UI name as an error** (its rule that UI names
  stay English predates wave 1), and re-judges everything on any commit. Every release pays for
  it. The fix belongs in the verifier's repo: a per-app rubric switch and delta-only runs.
- **README's Roadmap section** still carries the v1.2 list. Point it at this file.
- **Three docs PRs are open:** #327 (2026-12-05), #308 (the ready-for-100k board, 2026-11-30) and
  #214 (2026-09-12).

## How this was built

Sources: the Store analytics readout (`scripts/store-analytics/store_analytics.py`, run
2026-12-10), the open issues and dashboard tasks, the three boards
(`cycles/2026-11-10-growth-and-quality`, `cycles/2026-11-16-quality-and-stability`, and
ready-for-100k on PR #308), `competitive/2026-05-28-parity-and-outdo-plan.md`, a cross-project
decision sweep, and a short web read of the field. Claims about the tree were checked against the
tree on the day; claims marked "not re-checked" were not.

Limits of the cross-project sweep. The dashboard's keyword search reaches back about a week, so
depth came from per-project pulls of 40 decisions each: complete for RoRoRo Mac, the listing
console, K0ii Score and Ur AFK; partial for RBX15, PS99 Ops, SnapSnip, Right Click PNG and PAIR; a
few days only for Sanduhr on Windows, the hub, the Mod Launcher and Ur Task. RoRoRo's own 635
decisions were all pulled. The onboarding, arm64 and plugin-stop rows above rest on decision titles
and were not read in full. No vibe-iterate radar ran: the repo has no `.vibe-iterate/` config yet.

Revisit when a Now item ships, when the listing experiment ends, and on any Roblox change that
breaks multi-instance.
