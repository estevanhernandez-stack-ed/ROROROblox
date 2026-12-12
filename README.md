<div align="center">

<img src="docs/images/hero.png" alt="RORORO" width="220" />

# RORORO

_Multi-launcher for Windows — run multiple Roblox clients on Windows, signed in as different saved accounts._

[![Latest release](https://img.shields.io/github/v/release/estevanhernandez-stack-ed/ROROROblox?color=17d4fa&label=release&style=flat-square)](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases)
[![Stars](https://img.shields.io/github/stars/estevanhernandez-stack-ed/ROROROblox?color=f22f89&style=flat-square)](https://github.com/estevanhernandez-stack-ed/ROROROblox/stargazers)
[![License: MIT](https://img.shields.io/badge/license-MIT-17d4fa?style=flat-square)](#license)
[![Platform: Windows 11 · 10](https://img.shields.io/badge/platform-Windows%2011%20·%2010-f22f89?style=flat-square)](https://www.microsoft.com/windows/windows-11)
[![Stack: .NET 10 LTS](https://img.shields.io/badge/.NET-10%20LTS-17d4fa?style=flat-square)](https://dotnet.microsoft.com/)

**Windows 11** · **Windows 10 22H2** · **.NET 10 LTS** · **WPF**

</div>

> **"Roblox" is a trademark of Roblox Corporation.** RORORO is not affiliated with, endorsed by, or sponsored by Roblox Corporation. We use the term to describe compatibility — this app launches the official Roblox client unmodified. A 626 Labs product.

---

## The plugin family

RoRoRo is a launcher with an ecosystem. Plugins are separately distributed Windows apps on a gRPC contract — each one declares its capabilities up front, shows you a consent sheet before it gets any of them, and installs SHA-256-verified. Five are live:

| Plugin | What it does | Version |
|---|---|---|
| [**RoRoRo Ur Task**](https://github.com/estevanhernandez-stack-ed/rororo-ur-task) | Per-window-aware macro recording. Record once, play on any alt — round-robin assignments, keep-alive, window-relative mouse macros, an action bridge for sibling plugins. | ![latest release](https://img.shields.io/github/v/release/estevanhernandez-stack-ed/rororo-ur-task?color=17d4fa&label=&style=flat-square) |
| [**RoRoRo Ur OCR**](https://github.com/estevanhernandez-stack-ed/Ur-OCR) | Watches screen regions for text or color triggers and fires keybinds when they match. Pairs with Ur Task for perception-to-action. | ![latest release](https://img.shields.io/github/v/release/estevanhernandez-stack-ed/Ur-OCR?color=17d4fa&label=&style=flat-square) |
| [**RoRoRo Ur AFK**](https://github.com/estevanhernandez-stack-ed/rororo-ur-afk) | Keeps idle accounts alive — focuses each and taps space before the ~20-minute idle timeout. One toggle, one key ever sent. | ![latest release](https://img.shields.io/github/v/release/estevanhernandez-stack-ed/rororo-ur-afk?color=17d4fa&label=&style=flat-square) |
| [**RoRoRo Ur Score**](https://github.com/estevanhernandez-stack-ed/Ur-Score) | A scoreboard for your accounts. Reads Pet Sim 99 clan battles and your own profiles, keeps every reading in a score book on your PC, and hands the stats you pick to RoRoRo's alerts. | ![latest release](https://img.shields.io/github/v/release/estevanhernandez-stack-ed/Ur-Score?color=17d4fa&label=&style=flat-square) |
| [**RoRoRo Ur MCP**](https://github.com/estevanhernandez-stack-ed/rororo-ur-mcp) | Drive RoRoRo from Claude. An MCP server that lists and launches accounts, follows the main, watches presence, stops clients, and runs Ur Task macros, behind the same consent sheet as any plugin. | ![latest release](https://img.shields.io/github/v/release/estevanhernandez-stack-ed/rororo-ur-mcp?color=17d4fa&label=&style=flat-square) |

**Browse and install from the [plugin marketplace →](https://626labs.dev/rororo-plugins.html)** — live versions, install links, and what each plugin does, refreshed automatically whenever one ships. Direct-download builds (v1.9+) also carry the marketplace inside the app: **Plugins → Available**.

Building your own? Start at [`docs/plugins/AUTHOR_GUIDE.md`](docs/plugins/AUTHOR_GUIDE.md). The contract is `ROROROblox.PluginContract` on NuGet — bundle it, implement the gRPC client, ship a `manifest.json` + `manifest.sha256` + `plugin.zip` GitHub release.

---

## What's new in v1.43 and v1.42

The Store edition and the direct download are both on **v1.43.1.0** (2026-12-10). The [Releases page](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases) carries the notes for every version.

**In 1.43.1: a reset for Roblox's "Error Code: 403" at sign-in.** Roblox's client sometimes refuses its own sign-in on a PC: every account gets "Error Code: 403", and restarting Windows does not clear it. RoRoRo now says so on the line at the top of the window, and one button, "Reset Roblox's sign-in", sets Roblox's saved sign-in file aside and launches your account again. Games you have open stay open. A setting, off until you turn it on, runs that reset by itself when no game is open. RoRoRo renames that file and never reads it.

**In 1.43: Turkish and Indonesian, and two launch fixes.** RoRoRo speaks nine languages now, the whole app, following Windows or your pick. Relaunching an account after its own game closed could show Roblox's human check under another account's name; every launch Roblox hands to its background helper now gets a fresh helper first, about four seconds slower. A Store update that landed while games were running could leave new launches crashing until you closed those games, and that is fixed too. Quit RoRoRo before updating from the Store all the same.

**In 1.42.2: launch any account next.** 1.42.1 held a launch when the helper Roblox keeps in the background carried another account's name. RoRoRo now starts a fresh helper for the account you picked, and the launch goes through, about four seconds later than usual. If RoRoRo cannot set up the fresh helper, it still holds the launch and the line at the top of the window says so. 1.42.2 still let an account straight into the helper its own game had left; 1.43 gives that launch a fresh one too.

**In 1.42.1: Roblox's human check no longer comes up under another account's name.** After you closed or stopped one account's game and launched a different account, Roblox could run the new launch in a helper it keeps in the background, and its "prove you're human" check then showed the wrong account's name. 1.42.1 held that launch until the right account went first; 1.42.2 gives it a fresh helper instead. An account Roblox keeps refusing now says "Sign in again", and Launch opens the sign-in.

**Launches stay up after you close a game.** New launches could crash about three seconds in until you closed every Roblox window. RoRoRo was ending a helper Roblox keeps in the background; it now leaves that helper alone and follows the launch Roblox hands to it.

**Roblox updating while you play** no longer leaves a launch without an account row owning it. RoRoRo checks each installed Roblox version on its own.

**If a launch still crashes at start,** the line at the top of the window says so, and names the accounts whose windows to close when it can tell.

**Easier on accounts Roblox is refusing.** RoRoRo stops asking Roblox about a refused account and checks back at growing gaps, up to once an hour. Signing it in again, launching it or opening its panel checks sooner. Roblox's status page is read every 15 to 20 minutes instead of every ten.

---

## In v1.41

Shipped 2026-11-29.

**RoRoRo tells you when Roblox has an update waiting,** before you launch. The next launch installs it, Launch multiple holds your other accounts until it is done, and the notice clears by itself.

**When Roblox reports a problem** with its website, games, avatars or joining games, one line says so and links to Roblox's status page. When nothing is wrong, nothing shows.

**Your saved games show how many people are playing right now** and when each game last changed.

**Fixed:** Launch multiple could hold your other accounts behind "Roblox is updating" when Roblox was already up to date. One switch in Settings turns the status line and the player counts off.

---

## In v1.40

Shipped 2026-11-18.

**An Update available button.** On a Store install, RoRoRo asks the Microsoft Store (through Windows) whether an update is waiting, after it starts and every six hours, and the button opens RoRoRo's Store page. It tells you about the next update, not the one that brings it. On the direct download it reads Quit to update once an update is downloaded: quit RoRoRo and open it again.

**Damaged files no longer stop RoRoRo from starting.** A damaged saved-games, private-servers, history or stats file is read around, and a damaged accounts file is restored from its backup and is never read as empty. Start Fresh checks again first and only sets the file aside, never deletes it.

**Quitting is quicker,** and another program asking RoRoRo to close now works during startup too.

**An alert when an alt with an expired sign-in drops out,** a failed launch that shows on its row, and an About page whose shortcut list and dates follow your language.

---

## In v1.39

Shipped 2026-11-16.

**Your saved accounts have a backup.** RoRoRo keeps the previous good copy of the accounts file beside it, encrypted the same way, and repairs itself from it if the file is ever damaged, by a power cut for example. Removing an account removes it from the backup too.

**A normal quit no longer reads as a crash.** Shutting down your PC with Roblox open could bring up "RoRoRo closed unexpectedly" on the next start. It no longer does.

**Rows that stay true.** Launching an account that's already running no longer makes its row say it stopped, and a sign-in that expires in the middle of a game no longer leaves the row stuck on "In game".

**Closing RoRoRo from outside works.** Task Manager's End task and `taskkill` now quit it. The X, Alt+F4 and the taskbar's Close still send it to the tray.

**No memory warning with nothing running.** The tray's warning needs at least one Roblox client open.

**Since v1.36.** v1.38 made a failed launch say why, in your language, and added a line on the start after a crash that points you to Diagnostics. v1.37 checks before every launch that this PC has a Roblox it can start, and names the fix when it doesn't (usually Roblox came from the Microsoft Store: install it from roblox.com/download as well, and both can stay). It also tells you when the account you're adding is already saved, adds frame-rate caps at 75, 100 and 180, and, on Store installs, asks once for a rating. v1.36 was the account library cycle: Robux, Plus, friends online and your own note on every account, a panel with each account's recent games and saved servers, badges that say why an account can't launch, and Games becoming the Library.

Plugins stay unpackaged-only: the Store edition can't ship downloadable-code surfaces (Store policy 10.2.2), so Store users get the same catalog through the [web marketplace](https://626labs.dev/rororo-plugins.html) instead.

---

## Install

### Microsoft Store *(recommended)*

[**Install RoRoRo on the Microsoft Store →**](https://apps.microsoft.com/detail/9NMJCS390KWB?cid=github-readme)

Signed by Microsoft, bypasses SmartScreen entirely, auto-updates through the Store. Best path for most people: one click and you're in. From a terminal, `winget install 9NMJCS390KWB` installs the same Store build.

**Quit RoRoRo before updating from the Store.** Right-click the tray icon and choose Quit, then let the Store update. An update that lands while RoRoRo is running can fail to install.

### GitHub Releases *(clan-direct fallback)*

If you'd rather skip the Store account flow, or want to install on a PC without Store access:

1. Download the latest `RORORO-win-Setup.exe` from [Releases](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases).
2. Double-click it. SmartScreen will warn (the installer is unsigned) — click **More info** → **Run anyway**. (One-time per machine.)
3. RORORO installs to your user profile and lands in the Start Menu. It checks this Releases page for a newer version once a day; if you find yourself behind, download and run the latest `Setup.exe` again (no second SmartScreen prompt on later versions).

**On Windows 10?** Either path works. **The Store edition supports Windows 10 22H2** — its package floor is `10.0.19045`, and the "Store needs Windows 11" line that used to sit here was wrong from v1.9 onward, when the floor dropped. `Setup.exe` runs there too.

Run Windows Update first either way: a Windows 10 that's behind can't start modern .NET apps and RoRoRo won't launch — that's the #1 thing to check if it doesn't open. If Roblox login asks for Microsoft's WebView2, the app hands you the free installer; one click, then try again. Multi-instance uses the exact same code on both. Windows 10 left Microsoft's support lifecycle in October 2025, so plan the Windows 11 upgrade when you can.

> Prefer MSIX? A signed `RORORO-Sideload-x64-<version>.msix` plus `dev-cert.cer` can be attached to a release on request — same app, slightly more setup (import the cert once into Trusted People, then double-click the MSIX). There's also a `RORORO-win-Portable.zip` on each release if you'd rather not install anything at all.

## What it does

- **Several Roblox clients on one PC, one click each.** RoRoRo holds the name Roblox uses to stay single-instance, then launches each saved account into its own client. The official client, unmodified: nothing is injected and nothing is patched.
- **An account manager, even for one account.** Robux, Plus, friends online and your own note on every row, with a badge and a one-click fix when a session expires or Roblox wants a check.
- **One Library for every game you play.** Grid or list, search and filters, paste any roblox.com link, and choose which account plays.
- **Squad Launch and Friend Follow.** Put every account in the same private server, or follow one into a public server.
- **Frame-rate caps per account** that stick, and a memory watchdog that learns what each client really costs, with one-click Recycle back into the same server.
- **Rejoin if it drops out.** An alt that's kicked or stuck outside the game is closed and joined again on its own. Never your main.
- **Alerts where you'll see them.** Desktop, a Discord webhook you create, or your phone through Pushover or ntfy, in any mix per alert.
- **Says what went wrong.** A failed launch names the cause and the next step. After a crash, the next start tells you and offers a support bundle you can choose to send.
- **Known Roblox issues**, kept current without an app update: what is broken on Roblox's side, what to do, and the RoRoRo feature that helps.
- **Session history and stats**, local only.
- **Four built-in themes** plus a build-your-own editor, and streamer mode that disguises names and avatars.
- **Nine languages**: English, French, German, Russian, Portuguese (Brazil), Polish, Spanish, Turkish and Indonesian. The whole app, switching instantly.
- **A DPAPI-encrypted account vault** tied to your Windows user, with passphrase-protected export when you want to move it.
- **A plugin system** with per-capability consent and out-of-process isolation.
- **A signed compat feed.** A signed `roblox-compat.json` on the latest release carries the current singleton name, so a Roblox-side rename is a config push, not a rebuild.
- **No telemetry, and nothing to set up by hand.** No DevTools, no registry edits. RoRoRo talks to Roblox, to GitHub for updates and its signed feeds, to Status.io (a third party that hosts Roblox's public status page, asked with no cookie and nothing about you, and off with one switch in Settings), and to the alert services you connect yourself.

## How to use

1. Click RORORO in the system tray to open the main window.
2. Click **+ Add Account**, log in with the Roblox account you want to save. The login happens entirely inside Roblox's own page — your password never touches our process.
3. Repeat for each alt.
4. Right-click the tray icon → toggle **Multi-Instance: ON**.
5. Click **Launch As** next to any saved account. Repeat for any other account to spawn another client.

With no default game set, Launch As opens the account at Roblox home. Set a default game or private server in the Library (the Library button in the main window, Ctrl+G) and every Launch As lands there.

## What gets stored on your PC

| Where | What |
|---|---|
| `%LOCALAPPDATA%\ROROROblox\accounts.dat` | Your saved Roblox cookies. **DPAPI-encrypted** (Windows-issued; tied to your Windows user). The file itself cannot be moved between PCs; the passphrase-protected export is how you move accounts. |
| `%LOCALAPPDATA%\ROROROblox\accounts.dat.bak` | The previous good copy of `accounts.dat`, one save behind it, so a write cut short by a power loss cannot lose your accounts. **DPAPI-encrypted** the same way. Removing an account rewrites it. |
| `%LOCALAPPDATA%\ROROROblox\accounts.dat.corrupt-<time>`, `accounts.dat.bak.corrupt-<time>` | Set aside, never deleted, when your saved accounts cannot be read and you choose Start fresh. **DPAPI-encrypted** the same way. RoRoRo does not read them again; delete them once you no longer want them. |
| `%LOCALAPPDATA%\ROROROblox\settings.json` | UI preferences: theme, window placement, memory thresholds, toggles. Plain text (no secrets). |
| `%LOCALAPPDATA%\ROROROblox\webview2-data\` | Embedded-browser profiles. Every Add Account gets a fresh folder and older ones are swept, so a login never inherits the previous account's cookie. |
| `%LOCALAPPDATA%\ROROROblox\consent.dat` | Per-plugin consent records (capabilities granted, autostart toggle). **DPAPI-encrypted**, same secrecy contract as `accounts.dat`. Empty until you install your first plugin. |
| `%LOCALAPPDATA%\ROROROblox\plugins\<plugin-id>\` | Installed plugin files (the EXE + `manifest.json` from each plugin you installed). Plain files — plugins are not encrypted, but each plugin's behavior is gated by your `consent.dat` capability grants. |
| `%LOCALAPPDATA%\ROROROblox\discord.dat` | Discord presence and alert settings, including webhook URLs. **DPAPI-encrypted.** |
| `%LOCALAPPDATA%\ROROROblox\notify.dat` | Phone-alert settings: the push service you picked, your Pushover user key and application token, your ntfy topic and server. **DPAPI-encrypted.** |
| `%LOCALAPPDATA%\ROROROblox\favorites.json`, `private-servers.json` | Your games library and saved private servers. Plain text. |
| `%LOCALAPPDATA%\ROROROblox\session-history.json`, `session-stats.json` | Launch history (last 100 rows) and the stats rollup. Plain text, local only, no telemetry. |
| `%LOCALAPPDATA%\ROROROblox\last-exit.json` | How the previous session ended (a normal quit, Windows shutting down, or a crash) and when; after a crash, the error's type and message. It is what the crash notice reads. Plain text, never sent anywhere. |
| `%LOCALAPPDATA%\ROROROblox\known-issues.cache.json` + `.sig`, `known-issues-dismissed.json` | The last verified copy of the known Roblox issues list, and the notices you closed. Plain text, nothing about you. |
| `%LOCALAPPDATA%\ROROROblox\last-known-mutex.txt`, `.welcome-shown`, `last-update-check.txt` | The last verified singleton name, a marker that the welcome tour ran, and the time of the last update check. Plain text. |
| `%LOCALAPPDATA%\ROROROblox\rating-ask.json` | Microsoft Store installs only: up to three dates and your answer to the one-time rating request. Plain text, never sent anywhere. |
| `%LOCALAPPDATA%\ROROROblox\themes\` | Your custom theme files. Plain text. |
| `%LOCALAPPDATA%\ROROROblox\streamer-identities.dat` | Streamer-mode fake names for friends. Plain text; holds no secrets despite the extension. |
| `%LOCALAPPDATA%\ROROROblox\logs\` | Daily log files. Cookies and webhook URLs are never written to them. |

On a Microsoft Store install on a PC that never had a direct download, Windows keeps the same files inside the app's package folder under `%LOCALAPPDATA%\Packages\` instead, and uninstalling removes them. Everywhere else the folder above is used and an uninstall leaves it behind. [`docs/PRIVACY.md`](docs/PRIVACY.md) has the full table and how to tell which case you are in.

## What about my Roblox password?

Short version: **RORORO never sees it.**

Long version: when you click *Add Account*, RORORO opens an embedded Microsoft Edge WebView2 control pointed at `https://www.roblox.com/login`. The login page is Roblox's own — same HTML, same form, same HTTPS connection your browser would make. Your keystrokes go from the embedded browser straight to Roblox's servers. RORORO is the window frame, not the form handler.

What we **do** capture, after Roblox confirms a successful login, is the `.ROBLOSECURITY` session cookie that Roblox sets in your browser. That cookie is what we hand back to Roblox during *Launch As* to start a session as you. Before we write it to disk, we run it through Windows' [Data Protection API](https://learn.microsoft.com/en-us/dotnet/standard/security/how-to-use-data-protection) — encryption tied to your specific Windows user account on your specific machine. The encrypted file (`accounts.dat`) is unreadable on any other PC, by any other Windows user, or even by you if Windows ever loses its DPAPI master key (e.g., after a from-scratch reinstall).

We never log the cookie value. We never send the cookie to anyone other than Roblox. It is decrypted in memory only while RoRoRo acts as that account: starting a launch, or reading that account's own facts (Robux, Plus, friends online) from Roblox. On disk it stays encrypted.

**No cookie is ever written to disk in plaintext, and RoRoRo sends a cookie to Roblox and nowhere else.** The one other way a cookie leaves this PC is the passphrase-protected export, and only when you run it. Everything else RoRoRo talks to (GitHub for updates and its signed feeds, Status.io for Roblox's public status page, and the alert services you connect yourself) is listed host by host in the [privacy policy](docs/PRIVACY.md).

## Tech stack

- **.NET 10 LTS** + **C# 14**
- **WPF** + **WPF-UI** (Fluent-style controls)
- **Hardcodet.NotifyIcon.Wpf** (system tray)
- **Microsoft.Web.WebView2** (login capture)
- **Microsoft.Windows.CsWin32** (typed P/Invokes for the singleton-mutex hold)
- **System.Security.Cryptography.ProtectedData** (DPAPI envelope on saved cookies)
- **Velopack** (installer, delta packages, and the daily update check via GitHub Releases)
- **xUnit** (unit + integration tests)

## Provenance

The named-mutex defeat technique originated with **MultiBloxy** by [Zgoly](https://github.com/Zgoly/MultiBloxy). RORORO is **not a fork** — it's a clean reimplementation in C# with substantially expanded scope (account management, structured launch flow, error handling, distribution). The reference binary `MultiBloxy.exe` is in this repo for verification; details + hash + caveats in [`PROVENANCE.txt`](PROVENANCE.txt).

## Roblox-side caveats

- Roblox / Hyperion has stated that multi-instancing "may be considered malicious behavior." Risk of a ban appears low because we don't inject into or modify the Roblox client — we only hold a Windows mutex name before launch. But it is non-zero. Don't run this on accounts you can't afford to lose.
- The auth-ticket endpoint contract is what we depend on. If Roblox changes it, multi-instance launches will start failing. The [auth-ticket-flow-validator agent](.claude/agents/auth-ticket-flow-validator.md) is the tool for checking it.

## Building from source

See [`CONTRIBUTING.md`](CONTRIBUTING.md) for the dev setup, spike re-run, and MSIX packaging walkthroughs. Short version:

```powershell
# Day-to-day (always name the .slnx)
dotnet build ROROROblox.slnx -c Release
dotnet test ROROROblox.slnx -c Release --no-build
dotnet run --project src/ROROROblox.App

# Regenerate Store-bound logo assets (Direction C iso voxel stack)
powershell -ExecutionPolicy Bypass -File scripts/generate-store-assets.ps1
powershell -ExecutionPolicy Bypass -File scripts/generate-tray-icons.ps1

# Build sideload MSIX (needs dev-cert.pfx from scripts/generate-dev-cert.ps1)
powershell -ExecutionPolicy Bypass -File scripts/build-msix.ps1 -Sideload -CertPath dev-cert.pfx -CertPassword '...'
```

## Documentation

- **Privacy policy:** [`docs/PRIVACY.md`](docs/PRIVACY.md)
- **Questions people ask:** [`docs/support/faq.md`](docs/support/faq.md) — only one window opened, Roblox already running, SmartScreen, "Error Code: 403", and how to report something. Issues are public: no cookies, and no support bundle on an issue (email it to support@626labs.dev).
- **Roblox keeps asking an account to prove it's human:** [`docs/support/roblox-human-check.md`](docs/support/roblox-human-check.md) — stop launching that account, pass the check on your phone, and wait if the phone asks again too.
- **Architecture:** [`docs/architecture.md`](docs/architecture.md) · **Feature registry:** [`docs/features.md`](docs/features.md) · **Decisions:** [`docs/decisions.md`](docs/decisions.md) · **Release history:** [`docs/feature-ledger.md`](docs/feature-ledger.md)
- **Canonical design spec (banner-corrected, never rewritten):** [`docs/superpowers/specs/2026-05-03-rororoblox-design.md`](docs/superpowers/specs/2026-05-03-rororoblox-design.md)
- **Cycle process notes:** [`process-notes.md`](process-notes.md)
- **Security audit:** [`docs/security-audit-2026-05-04.md`](docs/security-audit-2026-05-04.md)
- **Microsoft Store submission:** [`docs/store/submission-checklist.md`](docs/store/submission-checklist.md) — pre/post-flight procedure, listing copy, age rating, screenshots
- **Plugin author guide (v1.4+):** [`docs/plugins/AUTHOR_GUIDE.md`](docs/plugins/AUTHOR_GUIDE.md) — contract surface, capability vocabulary, manifest format, gRPC client connection example
- **Repo conventions for AI agents:** [`CLAUDE.md`](CLAUDE.md)

## Roadmap

The forward plan, as Now / Next / Later with the reasons, lives in [`docs/roadmap.md`](docs/roadmap.md) (2026-12-10). The lists below are the early history.

**Shipped**
- [x] Multi-instance via singleton-mutex hold
- [x] DPAPI-encrypted account vault
- [x] Per-account *Launch As* via documented authentication-ticket flow
- [x] System tray with state-coloured ring
- [x] Velopack installer + daily update check via GitHub Releases
- [x] Remote `roblox-compat.json` config (mutex name + known-good Roblox versions)
- [x] Sideload MSIX with self-signed cert
- [x] Squad Launch + Friend Follow surfaces
- [x] Join-by-link entry per saved account (with optional **Save to my library** toggle, v1.3.x — saves the pasted game or private server to your library for next time)
- [x] Microsoft Store listing ([live](https://apps.microsoft.com/detail/9NMJCS390KWB?cid=github-readme)), also reachable as `winget install 9NMJCS390KWB`
- [x] Plugin host — named-pipe gRPC, consent sheets, SHA-verified installs (v1.4)
- [x] Plugin marketplace — in-app (direct builds, v1.9) + [on the web](https://626labs.dev/rororo-plugins.html)

**Up next**
- [x] **Signed roblox-compat feed.** Every tagged release since PR #77 attaches `roblox-compat.json.sig`; the client verifies the raw bytes against a pinned ECDSA P-256 key before trusting the feed (shipped v1.14.1.0+). Still unconfirmed from a log: a running client reporting a successful verified fetch.
- [x] **Arm64 build target.** Native arm64 Store MSIX and a `windows-11-arm` CI lane since v1.12; every submission ships both architectures.
- [x] **About-box version.** The csproj `<Version>` and the manifest `<Identity Version>` are patched together by `scripts/finalize-store-build.ps1`, so About and the Store agree.
- [ ] **Add Account WebView2 white-screen affordance.** Sometimes the embedded login page renders blank on first load and the user has to refresh; add a visible reload hint. See [`docs/store/next-revision-followups.md`](docs/store/next-revision-followups.md) §1.
- [ ] **Games / Settings tab — make scrollability obvious.** Content can extend past the default window viewport with no scrollbar affordance. See [`docs/store/next-revision-followups.md`](docs/store/next-revision-followups.md) §2.
- [x] **Session "expired" vs "needs Roblox 2FA re-verify" — distinguish them.** Shipped in v1.36 as the **Needs verification** badge, set only when Roblox answers a launch with a measured challenge. The original ask, kept for history: Today using Friends / Squad Launch / presence-fetching endpoints can surprise-trigger Roblox's anti-fraud re-auth flow within minutes of saving an account; we incorrectly mark the cookie as expired and force a full re-login, when Roblox just wanted a 2FA re-confirm. Add a `NeedsReverification` state distinct from `SessionExpired`, lazy-validate (skip startup pass), better re-auth-flow messaging. See [`docs/store/next-revision-followups.md`](docs/store/next-revision-followups.md) §4.
- [ ] Per-cookie encryption envelope (today: whole-blob; v1.2: per-account)
- [ ] Per-account WebView2 profile isolation (today: a fresh per-capture profile folder, swept afterwards)
- [ ] Crash report opt-in (today: local logs, and since v1.38 a notice after a crash that points to a support bundle you send yourself)
- [ ] Winget community manifest for the direct-download build (the Store build already installs through winget's `msstore` source)
- [ ] Auto-detect when Roblox renames the singleton mutex; warn with current `roblox-compat.json` version

## Why "RORORO"?

The name is a stutter spelling of **Roblox** — *RO RO RO blox* — visualizing what the app does: spawn three (or more) Roblox clients side by side. The icon mirrors the wordmark: three voxel blocks stacked, cyan-bright on top, magenta in the middle, cyan at the base. The tagline "Multi-launcher for Windows" leans into the same beat.

The brand DNA is 626 Labs — neon cyan + magenta on deep navy, geometric type, builder-to-builder voice. *Imagine Something Else* is the umbrella; **Multi-launcher for Windows** is the product.

> "Roblox" and the Roblox logo are trademarks of Roblox Corporation. RORORO is an independent third-party tool, not affiliated with, endorsed by, or sponsored by Roblox Corporation. The trademarked term is used solely to describe compatibility with the Roblox platform.

## License

Source code is **MIT-licensed** © 626 Labs LLC. Do whatever you want with it.

The reference binary (`MultiBloxy.exe`) is governed by Zgoly's original license — see [`PROVENANCE.txt`](PROVENANCE.txt).

---

<div align="center">

<sub>A <strong>626 Labs</strong> product · <em>Multi-launcher for Windows</em></sub>

</div>
