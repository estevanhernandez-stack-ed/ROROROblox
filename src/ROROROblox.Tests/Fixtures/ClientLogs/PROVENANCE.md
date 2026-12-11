# Client-log fixtures

Marker lines cut from six real Roblox client logs (client 0.750, 2026-12-08 to 12-10) on 2026-12-10,
before Roblox rotated them out. The evidence they stand for, the outcome of each session and the method
are in `docs/cart-runs/2026-12-10-say-why-not-landed/known-answers.md`; the same six files sit in that
run folder's `fixtures/`.

Only lines that are a marker or a known false friend were kept, in their original order. Every address is
`10.0.0.1`, every `userid:` is `1000000001`, every GUID is `00000000-0000-4000-8000-000000000001`, every
pointer is `0x0`, every callback id is `cb`, and URL query strings are removed. Place and universe ids are
public. No line carries a ticket, a token, a cookie or an account name; a scan for the eight saved
accounts' names and ids found none.

| File | The session | Known outcome |
|---|---|---|
| `a-check-mid-session-then-278.log` | 2026-12-09, nine joins, then a refused teleport | Human check drawn 2.2 s after the refusal; dropped with 278 4 min 53 s later; the window stayed open 3 h 9 min |
| `b-follow-refused-check-not-drawn.log` | 2026-12-08, a Follow | `play-with-user` refused; the check page loaded and was never drawn; closed after 2 min 45 s |
| `c-lost-connection-no-check.log` | 2026-12-09, eleven joins | Lost connection to the game server; no refusal, no check |
| `clean-three-joins.log` | 2026-12-09 | Three joins and a normal close |
| `refused-sign-in.log` | 2026-12-09 | The 1.43.1 case: 403 at ticket redeem. `RefusedSignIn` owns it; the client-log parser must say nothing |
| `tray-client-403s.log` | 2026-12-09, a windowless tray client | Ordinary 403s and 404s on other paths; nothing happened |

The redeem line of `refused-sign-in.log` was added on 2026-12-10, sanitized the same way: the first cut
dropped every line containing "ticket", which took the one line that makes the log a refused sign-in.

These files are evidence. A change to one is a change to what the tests prove; cut a new fixture from a
new real session instead, and add it here with its outcome.
