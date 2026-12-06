# Store screenshots — one folder per listing language

```
en/  fr/  de/  ru/  pt-BR/  pl/  es/  tr/  id/      10 files each
```

**Turkish and Indonesian (added 2026-12-06, localization wave 2) hold all ten.** `01` to `04` are harness
renders in the language (`RORORO_MARKETING_FRAMES=1 RORORO_MARKETING_CULTURES=tr,id`), `05` and `10` are
the English carry-overs, and `07-themes`, `08-theme-builder` and `09-plugins` are live captures from
2026-12-06: a build of main at `76ff94f`, streamer mode on, language switched through the picker, `07`
tiled with `-ThemePanel` over brand, midnight, magenta-heat and flatline.

**`06-history` in these two folders is a harness render too** (the `history` frame of
`MarketingFrameTests`, added 2026-12-06), not a live capture. The live capture taken the same day showed
what a real profile holds, and three things in it do not belong in a Store frame:

1. The newest row read "Following a friend" in English. A follow launch stores its label in the
   language the app was in when the launch happened (`Shell_History_FollowingAFriend`), so an old row
   keeps the old language.
2. Two leaderboard rows showed an eight-character id and one alias appeared twice. Those are accounts
   no longer saved: `SessionStatsPresenter.ResolveName` falls back to the id.
3. In Turkish the day-streak tile cut the last character of "169h 35m". The line has no trimming and a
   three-digit hour count overruns it; German would overrun at the same number.

The render uses made-up sessions for the same five made-up accounts as `01` to `04`, shows the page
without the shell's rail and title bar (as `04` does), and fits in all nine languages. The other seven
folders keep their live `06-history`; `screenshots-v136/<lang>/history.png` holds the render for each
of them if one is ever wanted.

Every folder is a complete upload set of ten, in carousel order. Since v1.36 (2026-11-03) the set is
built from two sources, and two frames carry over from English with an **`-en`** suffix.

| file | source | in the translated folders |
|---|---|---|
| `01-accounts` | test harness (`MarketingFrameTests`), fake accounts | rendered in that language |
| `02-account-panel` | test harness | rendered in that language |
| `03-account-health` | test harness | rendered in that language |
| `04-library` | test harness | rendered in that language |
| `06-history` in `tr/` and `id/` | test harness (`history` frame), made-up sessions | rendered in that language |
| `05-multi-instance-en` | the 2026-08 composite of eight Roblox windows | English: almost no RoRoRo chrome in frame |
| `06-history` … `09-plugins` | live app, streamer mode, `capture-store-screenshots.ps1` (`06` only in the seven older folders) | captured in that language |
| `10-compact-en` | the 2026-08 live capture | English: a strip of running clients |

**Why the harness for 01-04.** Store frames from the live app must be captured in streamer mode (real
account names never reach a shipped asset), and streamer mode masks exactly what v1.36 adds: Robux,
Plus, friends online and the note read as dots. `MarketingFrameTests` renders the real windows from the
real XAML with made-up accounts (NovaBuilds, PetGrinder07, AltThree, GardenKeeper, BloxRunner) and
composites them with `New-StoreFrame`'s exact math. Set `RORORO_MARKETING_FRAMES=1` and run the test to
regenerate; output lands in `../screenshots-v136/<lang>/` and `docs/videos/v136-shots/<lang>/`.

**Dropped in v1.36:** About and Diagnostics (a live Diagnostics frame says "Channel: Dev build").

**Uploading a listing:** take the whole folder. No cross-referencing. Captions in `listing-copy*.md`
follow file-number order.

## Regenerating

Requires the app running, **streamer mode ON** (the capture refuses otherwise — real
account names must never reach a shipped asset), and for `01`, live Roblox clients.

```powershell
pwsh -Command "& './scripts/sweep-languages.ps1' -Cultures @('en','fr','de','ru','pt-BR','pl','es','tr','id')"
```

Switches language through the app's own picker rather than restarting. A restart would
raise the leftover-processes dialog on every pass while clients are running — correct app
behaviour, fatal to an unattended sweep.

Filenames come out engine-shaped (`05-about--brand.png`); `capture-store-screenshots.ps1`
maps them to carousel names.

## What these are not

Not desktop captures. `PrintWindow` reads the window's own device context, so nothing
behind the app is ever in frame — that is why a working machine can produce shippable
assets. The navy is a composited canvas, not a wallpaper.
