# Notes for certification — reviewer letter (v1.45.0.0)

> **PREPARED 2026-12-13, NOT SUBMITTED.** Item 14 (2026-12-14) put the approved RequestInstall
> sentence (design section 13) under "Now" and removed the placeholders. The plugin paragraph is the owner's
> approved text (design section 9, approved 2026-12-13), word for word, and it comes first. The
> paste-ready text is `reviewer-letter-1.45.0.0.paste.txt`, from the greeting to `support@626labs.dev`;
> the text below the `---` is the same words. **Partner Center only:** the Additional Testing
> Information page holds the v1.44.0.0 letter: select everything and replace it. The paste file is
> 5578 characters after the 2026-12-14 corrections below; the box takes 6,000.
>
> **Corrected 2026-12-14, after #363 merged (the owner's word: "Go with these").** Section 3 and the
> delta line were measured before items 13 and 14 added RequestInstall, so they said 1.45 adds no
> capability, RPC or contract change. They now name the RPC, its capability, the requested install's
> reads, and 16 new strings (by key: items 13 and 14 added `Plugin_Cap_RequestInstall` and
> `Plugin_Consent_RequestedBy`). The approved "Unchanged" paragraph gains the one exception for the
> manifest read a plugin's request makes. The step 3 re-measure below still runs on the stamped tree.
>
> **Moved to 1.46 (same word):** PR #360 (the Store build's link to the web plugin page), because
> it would make "no discovery surface" untrue; and the query-string install address fix, because
> 1.44 builds the address the same way, so it is not new in this release.
>
> **Before submitting (owed on the day, not done in this item):**
>
> 1. Read the live Store policy page (10.2.2) again. Check that the letter quotes nothing from it
>    that has changed.
> 2. Run a test build with a plugin installed from a link that has a newer release. Trace its network
>    traffic. Check that it shows one GET of `manifest.json` per plugin and nothing else from the
>    check.
> 3. Re-measure section 3 on the stamped tree against `v1.44.0.0` (the manifest, the `.proto`, both
>    `NativeMethods.txt`, the input-synthesis grep, the new-URL grep). This draft was measured on the
>    tree before the version stamp.
> 4. If the conflict below changes any words, re-count the paste file's characters (limit 6,000).
>
> **Conflict, settled 2026-12-14 (the exception sentence in "Unchanged" closes it; history below).** The owner chose the request order: a requested
> install now shows the consent sheet after reading `manifest.json` and before any download, so
> "nothing installs without the user's click" holds, and a decline leaves nothing on disk. **Still
> open:** the approved "Unchanged" paragraph says the app "never contacts an address the user did not
> paste", and a request still makes one GET of `manifest.json` at an address a plugin handed it, before
> the click (the sheet needs the manifest to list what the plugin asks for). PRIVACY.md's "never
> fetches a plugin you did not install" is true now (a manifest is not the plugin) but close. The
> approved words are unchanged; the owner decides whether that sentence needs "unless an installed
> plugin with the right asks" before submission.
>
> **Mismatch kept visible.** The approved paragraph says "about once a day". The code also reads when
> the user opens the Plugins window, if the last read is over 10 minutes old (and the switch is on).
> The approved words are unchanged; section 2 of the letter states the extra trigger. Ruled
> 2026-12-14: the code keeps the read, the paragraph stays as approved, and `docs/PRIVACY.md` now
> names the Plugins-window read in its hosts row and its update-check line.
>
> **Why section 1 names the damaged-file set-aside.** It is the one visible change among main's
> work that rides along since 1.44 (#357, plus #347 and the per-entry fixes). The test scripts and CI
> lanes are in the repo, not the package.

---

Hello reviewer,

WHAT CHANGED IN PLUGINS, AND WHAT DID NOT (POLICY 10.2.2)

One sentence in our earlier letters changes with this version, so we are
stating it first.

Before: the app never contacted a plugin's address after the user installed
it.

Now: for a plugin the user has already installed by pasting its link, the app
re-reads that plugin's manifest.json from the same link about once a day, and
shows "Plugin update" in its main window when the version there is newer.
That is the whole change. The manifest is a small JSON file; no code is
fetched. Nothing is downloaded beyond it and nothing is installed until the
user clicks Update, and the update shows the same consent sheet as an
install, before any file is replaced. A switch in Settings turns the daily
read off.

A plugin the user has installed and granted the right to can ask the app
to install another plugin by its link; the app then shows its own consent
sheet for that plugin, and nothing installs without the user's click.

Unchanged: the Store edition ships no plugin catalog and no discovery
surface. It never reads a curated list from a server. It contacts only
addresses the user pasted, with one exception: when a plugin the user
granted that right asks to install another plugin, the app reads that
plugin's manifest.json from the link it was given, so the consent sheet can
list what it asks for. Nothing else is fetched until the user clicks
Install. Plugins are separate programs the user chooses, verified against
the author's SHA-256 before extraction, run out-of-process, and limited to
the capabilities the user grants.

To see it: Plugins > paste a plugin's link > Install. The daily read needs a
newer release at that link to show anything; the manifest request is visible
in any network trace as a GET of manifest.json from the pasted address.

RoRoRo is a launcher that runs several Roblox clients side by side, each
signed in as a different account the user saved. This is v1.45.0.0.
Certification last saw v1.44.0.0, so this is one version's delta: the plugin
update notice and the install request above, two plugin fixes, and one
change to how the app treats a damaged data file. One new plugin
capability, described above, and no input sent to any window.

1. WHAT ELSE CHANGED

- NEW: the switch is in Settings, named "Check installed plugins for
  updates." It is on by default. The main window shows "Plugin update" only
  while a newer version is out. The Update button is on the plugin's row.
- FIX: a plugin that exits with code 0 right after starting is no longer
  shown as a crash. Its row says it closed itself and that another copy may
  be running. Banners with no Restart button now say where Launch is.
- NEW: when the app cannot read all of a file in its own data folder
  (favorites, private servers, history, session stats, streamer names,
  settings, plugin consent), it now renames that file to
  "<name>.corrupt-<time>" before it saves, and it keeps every row it could
  read. Before, the saved file replaced the damaged one. The app never
  reads or deletes the renamed copy.
- Release test scripts and CI were added. They are not in the package.

2. WHAT A CODE REVIEW WOULD FIND

The check is App/Plugins/PluginUpdateScheduler.cs. The first read comes 60
seconds after the main window is first shown, then about every 24 hours
while the app runs. It skips a plugin read in the last 23 hours, and reads
one plugin at a time. Opening the Plugins window also reads, if the last read
is over 10 minutes old. With the switch off, none of these read anything.
Each read is one GET of manifest.json, capped at 64 KB, with redirects only
to https. The address is never logged. It sends no account, cookie or
identifier.

The address is kept per plugin in consent.dat, encrypted with DPAPI.
plugin-updates.json keeps the time of the last read and the newest version
seen, with no address. A plugin installed before v1.45 has no address and is
not read. The Update click reads manifest.json once more, shows the consent
sheet, then downloads plugin.zip and its SHA-256, unpacks beside the old
files and swaps. If any step fails, the old version stays. A click-only
variant exists in the code and is off in this build.

3. NOTHING ELSE MOVED

Measured against the v1.44.0.0 tag on the 1.45 tree, not assumed:

  - plugin_contract.proto gains one RPC, RequestInstall, behind one new
    capability the user grants on the consent sheet. Package.appxmanifest
    and both NativeMethods.txt are unchanged.
  - Network: no new host. In every added line of shipped source there is no
    new web address. The new requests are the manifest.json read above and,
    for a plugin's install request, the reads a pasted-link install makes,
    at the link the plugin gave.
  - Input synthesis and native calls: in every added line of shipped source
    the count of SendInput, keybd_event, mouse_event, SetWindowsHookEx,
    SendMessage, PostMessage, WriteProcessMemory, OpenProcess, DllImport and
    LibraryImport is zero.
  - Registry: no added line of shipped source touches it.
  - Process starts and ends: one. An update stops the plugin the app itself
    started, then starts it again if it was running.
  - File writes: only in the app's own data folder and plugin folder.
  - Text: 16 new English strings and 3 reworded, each in the eight other
    languages.

The app still launches the official Roblox client unmodified and injects into
nothing. It is not affiliated with, endorsed by, or sponsored by Roblox
Corporation.

Thank you,
626 Labs LLC
support@626labs.dev
