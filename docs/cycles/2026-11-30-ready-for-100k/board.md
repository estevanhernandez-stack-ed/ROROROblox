# Ready for 100k board

Written 2026-11-30 on `main` at `c5d1838` (v1.41.0.0 shipped to both channels 2026-11-29). The
question: what would hurt when RoRoRo runs on 100,000 machines instead of about 10,000. Nothing was
built or run for this board. The sources are a read of the code as it is now and the release records.
Paths are under `src/` unless they say otherwise.

**Confidence.** *Confirmed*: read in the code or the records. *Inferred*: the path is confirmed, and
one link rests on reasoning nobody has measured. *Open*: a question the row cannot answer from here.
RoRoRo collects no telemetry, so **no row knows how many copies are running at once.** Every load
figure below is a formula, not a measurement.

## The verdict

The product does not need new features to reach 100k. What it needs is work on how it is run, in
three places:

1. **The fleet should stop polling a third party directly.** Every visible window reads Status.io
   every ten minutes, and there is no agreement with Status.io behind that.
2. **There should be a rehearsed response for the day Roblox breaks.** The tools for it exist, but
   nobody has practised using them, and a Store fix now takes about a day and a half to reach users.
3. **Users should have an easy way to reach us.** With no telemetry, reviews, Discord and GitHub
   issues are the only signal, and the last of these has no structure today.

The owner ruled on 2026-11-30 that row 1 leads.

## Probes, 2026-11-30 (results win over row 1 below where they differ)

**Probe 1: Status.io's terms and limits. Inconclusive on paper, but the response itself changes the
picture.**

- **The docs.** The only page describing the endpoint is
  `kb.status.io/developers/public-status-api/`: "Because robots care about your status too!" and "a
  simple GET request to query the current status." It states no auth requirement, no rate limit, no
  caching guidance and no polling interval.
  - `developer.status.io` renders client-side and could not be read.
  - Apiary only says the documentation "has moved".
  - Four guessed terms URLs returned 404.
  - Nothing found authorises fleet polling, and nothing prohibits it.
- **The endpoint is behind a CDN cache (measured).** Two GETs with `User-Agent: RORORO/1.41.0.0`,
  about ten seconds apart, both came back `200`, `X-Cache: Hit from cloudfront`, with `Age: 70` and then
  `Age: 80`. The response headers also identify AWS API Gateway (`x-amz-apigw-id`). No `Cache-Control`,
  rate-limit or `Retry-After` header was sent.
  - So the fleet's requests are answered from CloudFront edges, and the origin sees roughly one request
    per edge per cache lifetime, not N/600 per second.
  - **That cuts the load risk a long way.** What is left is a block policy (a WAF rule on the
    User-Agent or on volume), which is invisible from outside, plus the cost to Status.io of CDN
    egress, which is small for a body of about 44 KB or less.
  - The cache lifetime is not known: `Age` was over 60 s, so it is at least that.

**Probe 2: does a pre-release leave `releases/latest` and Velopack alone? Yes, from the docs and the
repo's own history. Not yet tested by creating one.**

- **GitHub.** `GET /repos/.../releases/latest` returns `v1.41.0.0` today, while the repo holds five
  pre-releases (v1.9.0.0, v1.9.1.0, v1.10.0.0, v1.11.0.0, v1.17.0.0). The three feed URLs in the app
  (`RobloxCompatChecker`, `KnownIssuesFeed`, the plugin catalog in `App.xaml.cs`) all resolve through
  `releases/latest/download/`, which follows the same rule.
- **Velopack 0.0.1298.** Its XML doc for `GitBase.Prerelease` says: "If false, the latest stable
  release will be downloaded." RoRoRo constructs it with `prerelease:false`.
- **Left to test as part of the build:** creating the `feeds` pre-release and re-checking `latest`, all
  three feed URLs, and an update check from a Velopack install, all in the same run.

**What the probes change.** Row 1 drops from "must-do" to "should-do":

- **B (jitter, `Retry-After`, a 15-minute interval) is now enough for the load.** CloudFront absorbs
  the volume.
- **A (the mirror) is now about something else:** independence from a block nobody can see coming,
  and taking a third party out of PRIVACY.md.

That is a smaller reason than the one row 1 was written on. **The owner ruled on 2026-11-30: B alone
in 1.42.** A is not scheduled; it comes back only if Status.io objects, starts rate-limiting, or the
fleet grows past what CloudFront absorbs.

## Rows

| # | Row | Confidence | Size |
|---|---|---|---|
| 1 | Move the Status.io read off the fleet | Confirmed (the load), Open (Status.io's tolerance) | M |
| 2 | Plan for the day Roblox breaks | Confirmed | S docs + the owed runs |
| 3 | A support route that grows with the user count | Confirmed | S |
| 4 | Install funnel: wait for variant B | Confirmed | none until 2027-02-20 |
| 5 | Make the Store update probe readable in the log | Confirmed | XS |

---

### 1. Move the Status.io read off the fleet (lead)

**What happens today (confirmed).** `Core/Feeds/RobloxStatusApi.cs` sends an anonymous GET to
`https://api.status.io/1.0/status/59db90dbcdeb2f04dadcf16d`, Roblox's public page hosted by Status.io.
The User-Agent is `RORORO/<version>`. `App/Feeds/FeedSchedule.cs` sets the timing:
`StatusInterval` is 10 min, `SettleAfterShown` 30 s, `StatusRefusedInterval` 60 min after a 403 or 429,
and `StatusTrust` 30 min. A read happens only while the window is visible, never in the tray, and the
switch in Settings turns it off. `RobloxFeeds` is the only caller.

**The load (a formula).** N windows visible at once ÷ 600 s = requests per second to Status.io, all
day, carrying one User-Agent that is easy to spot. At 10,000 visible windows that is about 17 req/s,
or roughly 1.4 million requests a day. Visibility cuts N a lot, but the share of installs with the
window open is not known, and by design cannot be measured.

**Why this matters (inferred).** A 403 or 429 is already handled: the status line hides and the
retry backs off to an hour. So the risk is not a crash. Two things are at stake:

- **The status line goes dark for everyone.** If Status.io blocks `RORORO/`, the line disappears on
  every machine at once, and that block is likely to come exactly when an outage drives traffic up.
- **The relationship with Status.io.** RoRoRo would be the noisy anonymous client on a service it has
  no agreement with, and that is out of keeping with its "documented public endpoints only" stance.

**Open:** Status.io's published API terms and rate limits have not been read. Read them before
building, because they may settle the choice between the options below.

**Options**

| | Option | For | Against |
|---|---|---|---|
| A | **A signed mirror on GitHub.** A scheduled Action reads Status.io once per run, reduces the answer to ids and integers (the same fields `RobloxStatusApi` keeps), stamps the time it read, signs the result with the compat key, and uploads `roblox-status.json` + `.sig`. The app reads the mirror instead. | Status.io sees one reader instead of the fleet. It reuses the signing, key pinning and validation the compat and known-issues feeds already have. Status.io drops out of PRIVACY.md's host list. | Actions cron runs no more often than every 5 minutes and is often late, so the status gets 5 to 15 minutes staler. GitHub becomes a single point of failure for one more feed. A 100k fleet now pulls from GitHub every 10 minutes (see the open questions). |
| B | **Make the direct read gentler.** Jitter each client's ten-minute phase, honour `Retry-After`, and widen the interval to 15 to 20 minutes. | Small change, no new infrastructure. | Status.io still serves the whole fleet; this only smooths the load and cuts it by a constant. |
| C | **An endpoint hosted by 626 Labs** (for example a Cloudflare Worker with caching). | Fresh data, and the cadence is ours to control. | A new host for PRIVACY.md and the reviewer letter, plus infrastructure to run and pay for, and a new trust root unless it also signs. |

**Superseded 2026-11-30 by the probes and the owner's ruling: B alone in 1.42.** The original
recommendation is kept below as history.

**Recommendation (original): A, with B's jitter added.** It is the only option that removes the third party's
fleet load rather than reducing it, and nearly everything it needs already exists in `compat.yml`
and `tools/CompatSigner`.

**What A must get right (each one becomes a test or a probe):**

1. **It must not break `releases/latest`.** `roblox-compat.json` and `known-issues.json` resolve
   through `releases/latest/download/`, and Velopack's `GithubSource(prerelease:false)` reads releases
   too. The mirror has to live where neither can see it. The likely home is a fixed **pre-release**
   tag such as `feeds`, read with `releases/download/feeds/roblox-status.json`. *Probe before
   building:* confirm that a pre-release changes neither `releases/latest` nor what Velopack reports as
   available. A non-pre-release tag would become "latest" and take the mutex feed down with it.
2. **A replayed or stale answer must be refused.** The signed body carries the time it was read, and
   the app throws away anything older than `StatusTrust`, 30 minutes. A correctly signed answer from
   last week's outage must not light the line today.
3. **A dead mirror must fail closed.** If the Action stops, the line goes quiet, the same as a failed
   read does today. There is no fallback to Status.io; a silent fallback would bring back the fleet
   load at the worst possible moment.
4. **The Action must not churn the release.** It should replace the two assets, not pile up new ones,
   and it should skip the upload when nothing has changed, so the release history stays readable.
5. **The fences still apply.** The client for the mirror takes the anonymous handler
   (`UseCookies=false`, `AllowAutoRedirect=false`; GitHub's download redirect needs a decision, so see
   how the compat client handles it) and gets a row in
   `AnonymousClients_PrimaryHandler_HasUseCookiesFalseAndNoRedirects`. Bodies are read through
   `FeedBody` with a cap. The launch-path fence (`NoFeedInLaunchPathFenceTests`) is unchanged.
6. **PRIVACY.md and the reviewer letter change in the same PR.** Status.io comes out of the network
   table, and the mirror goes into the GitHub row.

**Open questions for A**

- **GitHub's limits for the release-asset CDN** at about 100k × 6 reads an hour are not documented
  anywhere I have read. That is the same unknown the compat feed already carries at every startup,
  just more often. Don't assume it is fine: find GitHub's stated limits or measure.
- **The Actions schedule.** Scheduled workflows are skipped on repositories with no activity for 60
  days and run late under load. For a feed whose freshness matters, a delay of 5 to 15 minutes is
  probably acceptable, but the owner should agree to that.
- **Cadence.** If the mirror updates every 10 minutes, there is no point in clients reading it every
  10 minutes from a random phase. 15 minutes with jitter is probably right.

---

### 2. Plan for the day Roblox breaks

**What exists (confirmed).** The signed compat feed (mutex name and the known-good version), the
known-issues list (read every 4 hours), the update notice and hold from v1.41, and `compat.yml` for a
push with no new binary. The Store certification trend is 19, 23, 25, 0.6, 26.4 and 32.4 hours, so
**a code fix is not a first response any more. The feeds are.**

**What is missing:**

- **The update-day runs owed from v1.41** (checklist item 15, recorded in
  `docs/store/smoke-2026-11-26-roblox-feeds.md`). Runs 2 and 3 need Roblox's next client day, and
  run 1 can be done any day. Until they are done, the notice and the hold have not been seen on a real
  update.
- **A one-page incident playbook**, `docs/store/incident-playbook.md`, covering:
  - how to tell the cases apart: a mutex rename, a bad client, an endpoint change, an account-side
    challenge (see the memory on the join challenge loop);
  - the first 30 minutes: a known-issues entry and the `compat` run, a Discord post, a pinned GitHub
    issue;
  - when a binary fix is warranted, and the sideload path that ships it to the clan the same day while
    the Store certifies.
- **A drill**: a deliberate known-issues push on a quiet day, timed from merge to the moment the
  entry shows in a running app. Nobody has measured that delay.

---

### 3. A support route that grows with the user count

**What exists (confirmed).**

- The Diagnostics page has Open log folder, Open data folder, and **Save support bundle (.zip)**.
- `docs/support/how-to-grab-your-logs.md`.
- The About page links to GitHub issues.
- There is **no `.github/ISSUE_TEMPLATE/`.** An issue opened from About arrives as a blank form.

**The rows:**

- **Issue templates:** "Something broke" (version, Store or direct download, Windows version, what
  happened, the bundle attached) and "Idea". Each says plainly that it is public and that nothing with
  a cookie in it should be pasted. The bundle's contents need to be checked against that promise first.
  `dpapi-cookie-blast-radius` is the agent for that.
- **An FAQ** in the repo, linked from About and the Store listing, built from the questions that
  actually come up: SmartScreen on the direct download, Roblox already running before RoRoRo (the
  mutex), the join challenge loop, a Store install and a dev build side by side, alts landing in a
  different Pet Sim world. Answers in the brand voice.
- **A review routine.** Reply to Store reviews at a set time each week. Replies are final once sent
  (see the memory on review replies), so wording is settled with the owner first.

Telemetry stays off. That is a brand promise and is not reopened here.

---

### 4. Install funnel: wait for variant B

**Confirmed:** 58% of people who press Get in the Store never end up with it installed, and the
reason is still unexplained (see the store funnel reference). Variant B is running as a Partner Center
experiment from 2026-11-22 to 2027-02-20, and no listing images change until it ends.

**Row:** read the experiment when it ends, and decide whether to keep the winner. Until then, nothing
in this cycle touches the listing.

---

### 5. Make the Store update probe readable in the log

**Confirmed (2026-11-29).** `App/Updates/UpdateAvailability.cs` re-checks the Store every 6 hours but
logs only failures. The 1.40 session on Dunder would have probed at about 07:44, after 1.41 went live
in the catalog at 05:56. Nothing in the log can say whether it found the update, and the owner updated
through the Store by hand. The button has never been seen working.

**Row:** one Info line when a probe finds an update (versions only), and one Debug line when it finds
none. Ship this in 1.42 so the 1.42 to 1.43 transition can be read from a log, and ask the owner to
look at the button when 1.42 publishes.

## Suggested order

1. Row 1's two probes: Status.io's terms, and confirming that a pre-release leaves `latest` and
   Velopack untouched. If either fails, the design changes before anything is built.
2. Row 5 (XS) and row 1 as option B (jitter, `Retry-After`, a 15-minute interval), built together
   for 1.42.
3. Row 3's templates and FAQ. These are docs-only and can merge at any time.
4. Row 2's playbook now, and its runs on Roblox's next client day.
5. Row 4 on 2027-02-20.
