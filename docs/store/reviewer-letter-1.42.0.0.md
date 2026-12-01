# Notes for certification — reviewer letter (v1.42.0.0)

> **PREPARED 2026-12-01 on `docs/release-1.42`, NOT SHIPPED.** The paste-ready text is
> `reviewer-letter-1.42.0.0.paste.txt`, from the greeting to `support@626labs.dev`. **Partner Center
> only:** `submit_write.py` never sends `notesForCertification`. The box is on the product-level
> **Additional Testing Information** page and holds the v1.41.0.0 letter: select everything and replace
> it.
>
> **Section 3 was measured on `aae426e` against `v1.41.0.0` on 2026-12-01**
> (`submission-packet-1.42.0.0.md` section 7 has the commands). Re-run them on the tagged commit; if
> the tag is `aae426e` plus the version stamp, only the manifest's Version attribute should move.
>
> **Why this letter names native imports when v1.41's said zero.** 1.42 adds five `DllImport` lines in
> `Core/Diagnostics/TrayHandoff.cs` (`OpenFileMapping`, `MapViewOfFile`, `UnmapViewOfFile`,
> `CloseHandle`, `IsWindow`). They are read-only, but the grep the letter has always quoted counts
> `DllImport`, so the letter says what they are instead of claiming zero. The two registry reads
> (`OpenSubKey` on the `roblox-player` handler) match the registry grep for the first time too; there
> is still no write (`NoRegistryWriteOutsideTheGuardedClasses` holds).
>
> **Section 4 claims what the live pass shows.** It describes the relaunch a reviewer can do. It
> claims no live run. If Este's pass succeeds before the tag, that stays true without an edit.

---

Hello reviewer,

RoRoRo is a launcher that runs several Roblox clients side by side, each signed
in as a different account the user saved. This is v1.42.0.0. Certification
last saw v1.41.0.0, so this is one version's delta: bug fixes to how the app
treats a background Roblox process, fewer requests for an account Roblox is
refusing, and a slower read of Roblox's status page. No new host, no new
capability.

1. WHAT CHANGED

- FIXED: when a Roblox game window closes, the official Roblox client starts a
  windowless background process and records it, then hands the next launch to
  it. The app used to end that process as an idle leftover, which made every
  later launch crash at start until all Roblox windows were closed. The app now
  reads Roblox's record (read only) and leaves the recorded process running
  while other Roblox clients run. When a launch is handed to it, the app treats
  the resulting game window as that account's. The app still ends idle
  background processes the record does not name, as it did before.
- FIXED: with two Roblox versions installed side by side (Roblox updated while
  games ran), each version is now judged against its own record.
- NEW: if a launch crashes at start and Roblox's own client log names the cause,
  the existing notice line in the main window says so and tells the user which
  Roblox windows to close. The app never blocks a launch because of it.
- CHANGED: when Roblox answers 401 or 403 for an account, the app pauses its
  background presence and account-facts requests for that account, retrying at
  5, 10, 20 and 40 minutes, then hourly. The first answer, a new sign-in, or a
  user action (at most once a minute) ends or overrides the pause.
- CHANGED: the read of Roblox's public status page (api.status.io, added in
  1.41) moves from about every ten minutes to every 15 to 20 minutes with
  random spacing, and honours a Retry-After header for up to six hours.
- CHANGED: on Store installs, an answered Store update check is written to the
  app's local log with the package versions. Nothing is sent anywhere.

2. WHAT A CODE REVIEW WOULD FIND

Five new native imports, all read-only inspection of the user's own Roblox
client: kernel32 OpenFileMapping, MapViewOfFile, UnmapViewOfFile and
CloseHandle, used with FILE_MAP_READ to read 12 bytes of the named section
the Roblox client creates (Local\<client exe path>.shm), and user32 IsWindow,
to check that the window handle in that record still exists. The app never
writes to the section, injects into nothing, and sends no input.

Two new registry READS, no writes: the roblox-player URI handler's command
(HKCU\Software\Classes, then HKCR), to learn which installed Roblox version
the next launch will use.

One new file read: after a launch exits within seconds, the app reads Roblox's
own client log files created during that process's life (in the user's Roblox
logs folder, size-capped, shared read) for the single-instance crash line.

Ending processes: unchanged in kind. The app already ended idle windowless
Roblox processes it found, before a launch and on a periodic sweep; it now
ends fewer of them.

3. NOTHING ELSE MOVED

Measured against the v1.41.0.0 tag on 2026-12-01, not assumed:

  - Package.appxmanifest: no change but the Version attribute. No new
    capability.
  - plugin_contract.proto and both NativeMethods.txt: unchanged. No capability,
    consent prompt or RPC.
  - Network: no new host and no new address in added lines of shipped source.
  - Input synthesis: in every added line of shipped source the count of
    SendInput, keybd_event, mouse_event, SetWindowsHookEx, SendMessage,
    PostMessage, WriteProcessMemory and OpenProcess is zero. The only
    DllImport lines are the five read-only imports named above.
  - Registry: no new write. The two reads are named above.
  - Text: two new notice strings in English and the six translated languages.

The app still launches the official Roblox client unmodified and injects into
nothing. It is not affiliated with, endorsed by, or sponsored by Roblox
Corporation.

4. HOW TO SEE IT

The fixes show only with Roblox running: sign in two saved accounts, launch
both, close one game window, then launch it again. The relaunch opens and its
window is titled with the account name. The status-page and refusal changes
have no visible surface while Roblox and the account are healthy.

Thank you,
626 Labs LLC
support@626labs.dev
