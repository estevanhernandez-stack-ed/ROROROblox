# Hosted privacy page: RoRoRo 1.45.0.0

For the hub repo (`626Labs-LLC/626Labs-LLC.github.io`, `privacy.html`, the section under
`<h3 id="privacy-rororo">`). Source: `docs/PRIVACY.md` on `main` at `7e3fbfa6`
(`git diff v1.44.0.0 -- docs/PRIVACY.md`: two new file rows, the plugin link added to the
`consent.dat` row, the plugin-publisher host row rewritten, two new bullets under Plugins, and one
sentence on the `roblox-rororo:` link registration).

**The live section is current through 1.44.** Read on 2026-12-14: it carries the client-log
paragraph ("why it did not land" once) and hub issue #359 is closed. It says nothing about a plugin
update check (`manifest` 0 times) or about a damaged store file being set aside (the two `corrupt`
hits are the `accounts.dat` copies from 1.39).

## 1. Where data lives: add to the end of the paragraph

After the paragraph's last sentence (it ends "never presses, clicks or types in the Roblox
window."), add:

```html
Since 1.45, when RoRoRo cannot read all of one of its other files (<code>favorites.json</code>, <code>private-servers.json</code>, <code>session-history.json</code>, <code>session-stats.json</code>, <code>streamer-identities.dat</code>, <code>settings.json</code> or <code>consent.dat</code>), it keeps every row it could read and renames the file to <code>&lt;name&gt;.corrupt-&lt;time&gt;</code> before it saves, instead of saving over it. The copy holds whatever that file held (for <code>private-servers.json</code>, private-server links), and <code>consent.dat</code>'s copy stays encrypted. RoRoRo never reads or deletes these copies; delete them yourself. Also since 1.45, <code>consent.dat</code> keeps, encrypted, the link each plugin was installed from, and a plain <code>plugin-updates.json</code> keeps when each plugin was last checked and the newest version seen, with no link.
```

## 2. What touches the network: insert after the plugin-marketplace sentence

After "the Microsoft Store build has no plugin marketplace." and before "Three more connections
exist only if you set them up", add:

```html
Since 1.45, on both builds, for each plugin you installed from a link, RoRoRo re-reads that plugin's <code>manifest.json</code> from the same link about once a day while it runs (the first read 60 seconds after the main window is first shown), and also when you open the Plugins window if the last read is more than 10 minutes old, to see whether a newer version is out. It reads that small JSON file and nothing else, sends no account, no cookie and no identifier beyond the address any web request carries, and never logs the link. One switch in Settings, <strong>Check installed plugins for updates</strong>, turns it off. Nothing is downloaded or installed until you click Update and answer the consent sheet. A plugin you granted the right to can also ask RoRoRo to install another plugin by its link: RoRoRo then reads that plugin's <code>manifest.json</code> so its own consent sheet can list what it asks for, and fetches nothing else until you click Install.
```

## Unchanged

**What is collected**, **Third parties** and **Removal**. 1.45 adds no host of its own and no third
party: the reads go to the address a plugin was installed from, which the existing sentence on
plugins already places under that publisher's policy.

## Deploy check

After the hub merges:

```bash
curl -s https://626labs.dev/privacy.html | grep -o 'Check installed plugins for updates' | wc -l
```

Expect **1**. Not `grep -c`, which counts lines, and the paragraph is one line.

## If the owner changes the privacy page before publishing

If `docs/PRIVACY.md` changes before the 1.45 Store submission is published, this passage is
rewritten from the changed section before the hub issue is acted on.
