# Hosted privacy page: RoRoRo 1.42.0.0

For the hub repo (`626Labs-LLC/626Labs-LLC.github.io`, `privacy.html`, the section under
`<h3 id="privacy-rororo">`). Source: `docs/PRIVACY.md` on `main` at `aae426e`
(`git diff v1.41.0.0..aae426e -- docs/PRIVACY.md`, one row: the `api.status.io` cadence).

**Apply #327 (1.41) first.** Checked against the live hosted section on 2026-12-01: it carries nothing
from 1.41 yet (`Status.io` appears 0 times), and hub issue #327 is open. 1.42 changes one clause of the
passage #327 inserts, so the two land together.

## 1. What touches the network: one clause of 1.41's passage

In the passage from `hub-privacy-1.41.0.0.md` section 1, replace

```html
whether Roblox reports a problem: first 30 seconds after the window is shown, then about every ten minutes.
```

with

```html
whether Roblox reports a problem: first 30 seconds after the window is shown, then every 15 to 20 minutes (about every ten minutes in 1.41), each copy of RoRoRo at its own moment. If Status.io asks RoRoRo to wait, it waits, for up to six hours.
```

## Unchanged

**What is collected**, **Where data lives**, **Third parties** and **Removal**. 1.42 writes no new
file, adds no host and no third party. The pause for a refused account means fewer Roblox requests, not
new ones, and `docs/PRIVACY.md` does not describe presence cadence, so the hosted page needs nothing for
it either.

## Deploy check

After the hub merges and Pages deploys:

```sh
curl -s https://626labs.dev/privacy.html | grep -o 'every 15 to 20 minutes' | wc -l
```

Expect **1**. Before the change it is 0. `grep -o ... | wc -l`, not `grep -c`, which counts lines.

## Which URL the Store reads

The Store listing's privacy URL is the repo page,
`https://estevanhernandez-stack-ed.github.io/ROROROblox/privacy/`, which renders `docs/PRIVACY.md` from
`main` and already says 15 to 20 minutes. This handoff does not gate the Store submission.
