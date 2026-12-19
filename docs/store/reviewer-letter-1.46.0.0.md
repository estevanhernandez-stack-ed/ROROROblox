# Notes for certification — reviewer letter (v1.46.0.0)

> **PREPARED 2026-12-18, NOT SUBMITTED.** Drafted from `git diff v1.45.0.0..HEAD` on the release
> branch before the stamp. The paste-ready text is `reviewer-letter-1.46.0.0.paste.txt`, from the
> greeting to `support@626labs.dev`; the text below the `---` is the same words. **Partner Center
> only:** the Additional Testing Information page holds the v1.45.0.0 letter: select everything and
> replace it. The box takes 6,000 characters.
>
> **The 10.2.2 posture did not move.** 1.45's letter told certification the app re-reads an installed
> plugin's manifest about once a day. 1.46 changes nothing about what is fetched; it moves the
> pasted-link install's consent sheet before the download and refuses links with a query or fragment.
> So this letter leads with the plugin contract's three new calls, because a reviewer reading the
> `.proto` would find them, and keeps the rest short.
>
> **Before submitting (owed on the day):**
>
> 1. Re-measure section 3 on the stamped tree against `v1.45.0.0` (the manifest, the `.proto`, both
>    `NativeMethods.txt`, the input-synthesis grep, the new-URL grep, registry, process calls).
> 2. Re-count the paste file's characters if any words change (limit 6,000).
>
> No network trace is owed: 1.46 adds no network request. The log copies are local files.

---

Hello reviewer,

RoRoRo is a launcher that runs several Roblox clients side by side, each
signed in as a different account the user saved. This is v1.46.0.0.
Certification last saw v1.45.0.0, so this is one version's delta. No new
host, no new network request, no new manifest capability, and no input sent
to any window.

PLUGINS (POLICY 10.2.2): WHAT CHANGED

Our 1.45 letter still describes plugins correctly. Three things in this
version touch them, and none adds a fetch:

- A plugin installed by pasting its link now shows the consent sheet after
  reading the plugin's manifest.json and before any download. Before, the
  sheet came after the download. A cancel now leaves nothing past the
  manifest.
- A pasted link that contains "?" or "#" is refused with a message before
  anything is read.
- The plugin contract gains three calls. A plugin can read the app's UI
  language (and follow changes to it), as it can already read the theme;
  this needs no grant. A plugin the user grants the new capability "See which
  plugins you have installed" can read each installed plugin's id and
  version, and nothing else about them. The grant is its own line on the
  consent sheet.

Unchanged: the Store edition ships no plugin catalog and no discovery
surface. Plugins are separate programs the user chooses, verified against
the author's SHA-256 before extraction, run out-of-process, and limited to
the capabilities the user grants.

1. WHAT ELSE CHANGED

- CHANGED: when an account drops out of a game or Roblox stops it at a
  human check, the app now shows a Windows desktop notification even if the
  user never set up alerts. Before, such an alert went nowhere until a
  destination was chosen. A choice the user already made is kept. Nothing is
  sent off the PC unless the user sets up Discord or a phone push service,
  as before.
- NEW: the app already reads Roblox's own client log, read-only, to say why
  a launch did not land. When Roblox refuses a join in a way the app has no
  sample of, the app now copies that line and 20 lines on each side into
  "client-log-samples" in its own data folder, with cookie and sign-in
  ticket values removed. At most 10 copies, none kept past 30 days. Nothing
  is sent anywhere, and Roblox's log is never changed.
- CHANGED: a refused private-server join counts as a human check only when
  Roblox's log marks it as one.
- FIX: every save of the app's own files retries its final move for about
  a second when another program holds the file.
- FIX: the support bundle the user can save now removes a cookie value by
  its shape as well as by its name.
- FIX: one badge colour on an expired account row, for contrast.

2. HOW TO SEE IT

Plugins > paste a plugin's link > Install: the consent sheet shows before
the download. Settings > Alerts: a new install's status line reads "Desktop
only." The log copies need a real refusal from Roblox and cannot be
triggered on demand.

3. NOTHING ELSE MOVED

Measured against the v1.45.0.0 tag on the 1.46 tree, not assumed:

  - plugin_contract.proto gains three RPCs (GetUiLanguage,
    SubscribeUiLanguageChanged, GetInstalledPlugins) and one capability.
    Package.appxmanifest and both NativeMethods.txt are unchanged.
  - Network: no new host. In every added line of shipped source there is no
    web address.
  - Input synthesis and native calls: in every added line of shipped source
    the count of SendInput, keybd_event, mouse_event, SetWindowsHookEx,
    SendMessage, PostMessage, WriteProcessMemory, OpenProcess, DllImport and
    LibraryImport is zero.
  - Registry: no added line of shipped source touches it.
  - Process starts and ends: none added.
  - File writes: only in the app's own data folder.
  - Text: 2 new English strings, each in the eight other languages.

The app still launches the official Roblox client unmodified and injects into
nothing. It is not affiliated with, endorsed by, or sponsored by Roblox
Corporation.

Thank you,
626 Labs LLC
support@626labs.dev
