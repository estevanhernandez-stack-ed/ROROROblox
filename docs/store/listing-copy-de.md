# Store listing — Deutsch (de)

> Paste-ready für Partner Center → Store listings → **Deutsch**. Refreshed 2026-11-05 for v1.36.0.0 (launcher-first short description; long description opens with the one-account story, three new bullets, Library in the tools-window bullet, account-facts privacy sentence; features merged/added to stay 20; v1.36 caption order with the two `-en` carry-over frames; what's-new; all matching the English sheet's ab48e6b edit; UI labels from this culture's catalog; translation verifier run pending). Refreshed 2026-10-26 for v1.35.0.0 (what's-new only; block drafted from whats-new-1.35.0.0.md, UI labels from this culture's catalog, translation verifier run pending). Refreshed 2026-10-23 for v1.34.0.0 (what's-new only; the Phase 2 listing audit found nothing else to change; block verified 6/6 by the translation verifier, UI labels from this culture's catalog). Refreshed 2026-10-07 for v1.33.0.0 (idle added to the alert-kind list in the long description, plus the repeat-interval and alert-sound controls — matching the English sheet's 1c84d28 edit; idle wording taken from this culture's shipped SettingsPage_AnAccountGoesIdle). Refreshed 2026-09-29 for v1.32.0.0 (phone-alert and alert fan-out entries merged into one; new Rejoin if it drops out entry; still 20; Rejoin bullet in the long description). Refreshed 2026-09-23 for v1.31.0.0 (feature entries for Known Roblox issues and per-account frame-rate caps, 18 → 20; privacy sentence; tools-window page list). Refreshed 2026-09-08 for v1.27.0.0 (what's-new + language claims). Drafted 2026-09-05 from
> `listing-copy.md`, refreshed for v1.26.0.0. Product nouns stay in English (RoRoRo, Squad
> Launch, Friend Follow, Pushover, ntfy); the interface is now localized to six languages, so
> the old English-only caveat is gone. Register: du (Gaming-Store-Norm).

## Short description (≤200 chars)

> **Refreshed 2026-12-06 (localization wave 2: Turkish and Indonesian).** Three edits, same in all seven sheets: the short description says 9 languages, the language bullet in the long description names Turkish and Indonesian, and the language feature entry names all nine inside 200 characters (it drops "screens and messages alike" to fit). **These lines are true only from the release that ships Turkish and Indonesian; do not write this sheet to the Store before it.**

> **Rewritten 2026-11-05 (v1.36.0.0): launcher first.** Translated from the English sheet's
> ab48e6b snippet: what one account gets leads, alts come second (v1.36 spec §7.7). "7" counts
> English; the old "6" counted only the translations. 191/200 chars.

```
Ein Ort, um Roblox unter Windows zu starten: deine Spiele, FPS-Limits, Alarme aufs Handy, Themes, in 9 Sprachen. Alts, wenn du willst: mehrere gespeicherte Konten nebeneinander, je ein Klick.
```

## Long description

> **Amended 2026-11-27 (v1.41.0.0):** the clause "the Roblox-side calls during launch" now says "the Roblox-side calls RoRoRo makes for you", matching the English sheet. Translated by hand, register as this sheet. Same day, on the verifier's read: the memory watchdog line says "bevor der RAM knapp wird" (it read as the client switching off), and the plugin line keeps "by name" as "namentlich". Rest of the block unchanged.

> **Refreshed 2026-12-14 (v1.45.0.0), owner-approved 2026-12-14:** one sentence added at the end of the privacy paragraph, matching the English sheet: for a plugin installed from a link, RoRoRo re-reads its manifest about once a day, sends nothing about you, and has a switch in Settings. Translated by hand from the English sentence, register and Settings name as this sheet's Status.io sentence.
>
> **Refreshed 2026-11-26 (v1.41.0.0):** one sentence added at the end of the privacy paragraph, matching the English sheet: RoRoRo reads Roblox's public status page, hosted by a third party (Status.io), sends nothing about you, and has a switch in Settings. Translated by hand from the English sentence, register as this sheet; the Settings name is this culture's shipped `Shell_Title_Settings`. Verifier run recorded in `submission-packet-1.41.0.0.md`. Rest of the block unchanged.

> **Rewritten 2026-11-05 (v1.36.0.0)**, same edits as the English sheet: the one-account story first,
> then the multi-account paragraph that used to open the listing; three bullets added (accounts at a
> glance, health badges, the Library); the tools-window bullet says Library; the privacy paragraph
> says where the account facts come from and where they are kept. 17 bullets, as English.

```
Ein Ort, um Roblox unter Windows zu starten.

Füge dein Roblox-Konto einmal über Robloxs eigene Login-Seite hinzu, und RoRoRo wird dein Launcher: jedes Spiel, das du spielst, in einer Bibliothek, ein Klick in ein Spiel oder auf einen gespeicherten privaten Server, ein FPS-Limit, das hält, und ein Alarm auf deinem Handy, wenn du aus dem Spiel fällst. Dein Konto zeigt Robux, Plus und Freunde online auf einen Blick und sagt dir, wenn es Aufmerksamkeit braucht.

Wenn du Alts willst, lässt RoRoRo mehrere Roblox-Clients gleichzeitig auf einem PC laufen — jeder angemeldet mit einem anderen gespeicherten Konto, das dir gehört. Starte jedes davon mit einem Klick: ins Standardspiel, auf einen gespeicherten privaten Server oder auf jeden eingefügten Spiellink.

Was du bekommst:
• Multi-Instanz mit einem Klick. RoRoRo hält den Roblox-Singleton-Mutex, sodass zusätzliche Clients sich öffnen, statt den ersten in den Vordergrund zu holen.
• Verschlüsselter Konten-Tresor (DPAPI). Gespeicherte Cookies werden mit der Windows-Datenschutz-API verschlüsselt und an dein Windows-Konto gebunden — eine auf einen anderen PC kopierte Tresordatei lässt sich nicht entschlüsseln. Konten zwischen deinen eigenen PCs bewegst du über einen bewussten, passphrasengeschützten Export.
• Live-Status für jedes Konto. Sieh, welches Konto in welchem Spiel ist, wer wie lange inaktiv ist, und setze FPS-Limits pro Konto, die halten.
• Jedes Konto auf einen Blick. Robux, Plus und Freunde online stehen unter jedem Konto, dazu eine Notiz von dir. Öffne ein Konto, um seine zuletzt gespielten Spiele, Favoriten und privaten Server zu sehen, und spiele jedes davon mit einem Klick.
• Weiß, wann ein Konto dich braucht. Sitzung abgelaufen, Verifizierung nötig, Von Roblox eingeschränkt: Jeder Fall hat sein eigenes Badge, und ein Klick startet die Lösung.
• Eine Bibliothek für jedes Spiel. Alles, was du gespielt, favorisiert oder als privaten Server gespeichert hast, als Raster oder Liste. Durchsuche sie, filtere sie, füge einen Spiellink ein und wähle, welches Konto spielt.
• Squad Launch + Friend Follow. Schicke alle ausgewählten Konten in denselben privaten Server, folge einem Freund in seinen, oder lande mit deinen Konten gemeinsam auf einem öffentlichen Server.
• RAM-Wächter + Recycle. RoRoRo lernt, was ein Roblox-Client auf deiner Maschine wirklich an RAM kostet, und warnt, bevor der RAM knapp wird. Ein Klick schließt einen schweren Client und bringt ihn zurück in denselben Server.
• Erneut beitreten, wenn es ausfällt. Schalte es je Konto ein, und ein Alt, dessen Roblox-Fenster noch offen ist, der aber aus dem Spiel gefallen ist (ein Kick wegen Inaktivität, ein fehlgeschlagener Beitritt), wird geschlossen und tritt von selbst erneut bei. Höchstens dreimal pro Stunde, nie dein Hauptkonto, und dein eigenes „Stoppen“ hat immer Vorrang.
• Ein Werkzeugfenster. Bibliothek, Einstellungen, Verlauf, Diagnose, Plugins, Bekannte Roblox-Probleme und Über sind Seiten eines Fensters neben deinen Konten — mit Tastenkürzeln überall; F1 zeigt die Liste.
• Themes. Vier eingebaute, darunter eines, das Bedeutung nie allein über Farbe transportiert, plus ein Editor für eigene Themes aus zehn Farben, teilbar als Datei.
• Optionale Alarme — Desktop, Discord oder Handy. Leite jeden Alarm an jede Kombination: Desktop-Benachrichtigungen, einen selbst erstellten Discord-Webhook oder dein Handy über Pushover oder ntfy. Verbindungsabbrüche, RAM-Warnungen, inaktive Konten, Recycle-Abschlüsse und ein „Alles gut“-Zeichen alle zwei Stunden, während deine Konten laufen. Wähle, wie oft jeder Alarm höchstens wiederholt wird und wie er klingt. Bei einer frischen Installation erscheinen Abbruch- und Bot-Prüfungs-Alarme als Desktop-Benachrichtigungen, und nichts wird irgendwohin gesendet, bevor du Discord oder dein Handy einrichtest.
• Infobereich mit statusfarbenem Symbol — der Multi-Instanz-Status auf einen Blick; Doppelklick startet dein Hauptkonto.
• Plugin-System. Optionale Plugins laufen als getrennte Prozesse und haben keine Berechtigungen, bis du sie einzeln und namentlich erteilst.
• Auto-Update über Velopack. Eine entfernte Konfiguration verfolgt die bekannte Roblox-Version und den Mutex-Namen, damit eine Umbenennung auf Roblox-Seite dich nicht lange ausbremst.
• Barrierefreiheit, gemessen. Jedes Steuerelement meldet seinen Namen an Hilfstechnologien, und der Kontrast wird in jedem Theme an gerenderten Pixeln geprüft.
• Spricht deine Sprache. Die gesamte App — jedes Menü, jede Einstellung, jeder Tooltip und jedes Fenster sowie die Meldungen, die RoRoRo während der Nutzung schreibt — ist auf Französisch, Deutsch, Russisch, Portugiesisch (Brasilien), Polnisch, Spanisch, Türkisch und Indonesisch übersetzt, je nach Windows-Sprache oder deiner Wahl in den Einstellungen. Der Wechsel wirkt sofort, und die Auswahl bietet nur vollständig übersetzte Sprachen an, damit du nie auf einem halb englischen Bildschirm landest.

Datenschutz und Sicherheit:
Dein Roblox-Passwort sieht RoRoRo nie. Die Anmeldung passiert vollständig auf Robloxs eigener Seite, eingebettet in einen Microsoft-Edge-WebView2-Rahmen — dasselbe HTML, dieselbe HTTPS-Verbindung wie in deinem Browser. RoRoRo erfasst nur das Sitzungscookie, das Roblox nach erfolgreicher Anmeldung setzt, und verschlüsselt es vor dem Schreiben auf die Festplatte. Kontodaten (Robux, Plus, Freunde online) werden mit der eigenen Sitzung des jeweiligen Kontos von Roblox gelesen und nur im selben verschlüsselten Tresor gespeichert. Keine Telemetrie. Keine Analyse. Nichts über dich verlässt deine Maschine außer den Roblox-Aufrufen, die RoRoRo für dich macht — denselben, die Roblox.com aus deinem Browser macht — und, nur wenn du sie selbst einrichtest, Alarmen an deinen eigenen Discord-Webhook oder den gewählten Push-Dienst (Pushover oder ntfy). RoRoRo lädt außerdem seine eigenen signierten Dateien aus seinen GitHub-Releases herunter — Updates, die Roblox-Kompatibilitätseinstellungen und die Liste bekannter Roblox-Probleme — und sendet dafür nichts über dich. Bei einer Store-Installation fragt RoRoRo außerdem über Windows den Microsoft Store, ob ein Update bereitsteht, und sendet dabei nichts Eigenes. RoRoRo prüft außerdem die öffentliche Statusseite von Roblox, die ein Drittanbieter (Status.io) für Roblox hostet, sendet dafür nichts über dich und hat in den Einstellungen einen Schalter, um das abzuschalten. Hast du ein Plugin über einen Link installiert, liest RoRoRo außerdem etwa einmal am Tag das Manifest dieses Plugins von dem Link, um zu sehen, ob eine neuere Version erschienen ist, sendet dafür nichts über dich und hat in den Einstellungen einen Schalter, um das abzuschalten.

Wichtig: Marken- und Zugehörigkeitshinweis.
„Roblox" und das Roblox-Logo sind Marken der Roblox Corporation. RoRoRo ist ein unabhängiges Drittanbieter-Werkzeug, nicht mit der Roblox Corporation verbunden, von ihr befürwortet oder gesponsert. Der Markenbegriff wird ausschließlich zur Beschreibung der Kompatibilität mit der Roblox-Plattform verwendet. RoRoRo startet den offiziellen Roblox-Client unverändert — keine Injektion, keine Hooks, keine Veränderung des Roblox-Prozesses; es hält lediglich vor dem Start einen benannten Windows-Mutex, damit weitere Client-Instanzen die Singleton-Prüfung als bereits vergeben sehen.

Ein Produkt von 626 Labs.
```

## Product features (20 entries, ≤200 chars each)

> **2026-11-05 (v1.36.0.0):** still 20/20, as English. The two frame-rate entries merge into Live
> status, freeing a slot for accounts at a glance; join-by-link folds into the new Library entry; the
> tools-window entry says Library.

```
Multi-Instanz-Launcher für Roblox auf Windows, mit einem Klick
DPAPI-verschlüsselter Konten-Tresor mit passphrasengeschütztem Export
Live-Status je Konto — aktuelles Spiel, Inaktivitätszeit und FPS-Limits, die halten, je Client angehoben, gesenkt oder ganz aufgehoben
Jedes Konto auf einen Blick — Robux, Plus, Freunde online und deine Notiz, mit einem Badge zur Ein-Klick-Lösung, wenn eine Sitzung abläuft oder eine Verifizierung braucht
RAM-Wächter, der die echten Kosten jedes Clients lernt, plus Ein-Klick-Recycle zurück in denselben Server
Squad Launch und Friend Follow — derselbe private Server, oder gemeinsam auf einen öffentlichen
Eine Bibliothek für jedes Spiel, das du spielst — Raster oder Liste, Suche und Filter, jeden roblox.com-Link einfügen und wählen, welches Konto spielt
Ein Werkzeugfenster für Bibliothek, Einstellungen, Verlauf und mehr, mit Tastenkürzeln überall
Vier eingebaute Themes plus ein Editor für eigene
Optionale Discord-Alarme an einen selbst erstellten Webhook
Infobereich mit statusfarbenem Symbol und Doppelklick-Start des Hauptkontos
Plugin-System mit Zustimmung je Berechtigung und Isolation in eigenen Prozessen
Auto-Update, das weiterläuft, wenn Roblox sich darunter ändert
Start mit Windows, wenn du willst — ein Schalter, und Windows' eigene Autostart-Liste behält die Kontrolle
Discord Join startet RoRoRo auch geschlossen — und fragt immer, bevor irgendetwas startet
Handy-Alarme über Pushover oder ntfy, dazu Desktop und Discord-Kanäle in jeder Kombination, je Alarm — ein Alt fliegt raus und dein Handy vibriert
Lebenszeichen — alle zwei Stunden ein „Alles gut“, solange deine Konten laufen, also heißt Stille: etwas stimmt nicht
In neun Sprachen — die ganze App: Englisch, Französisch, Deutsch, Russisch, Portugiesisch (Brasilien), Polnisch, Spanisch, Türkisch, Indonesisch. Sofortiger Wechsel, gemäß Windows oder deiner Wahl
Bekannte Roblox-Probleme — Probleme auf Roblox-Seite, was zu tun ist und welche RoRoRo-Funktion hilft, aktuell gehalten ohne App-Update
Erneut beitreten, wenn es ausfällt — ein Alt, der gekickt wurde oder außerhalb des Spiels hängt, wird geschlossen und tritt von selbst erneut bei, nie dein Hauptkonto
```

## What's new in this version (v1.47.0.0, ≤1500 chars)

> **Synced 2026-12-27** from `whats-new-1.47.0.0.md`. The console and the export read this sheet, not the per-version file, so the two are synced by script at every release.

```
v1.47.0.0

RoRoRo sagt dir jetzt, wenn sich nur ein Roblox-Fenster öffnen kann

• Neu: Ist Multi-Instance aus oder hält Roblox die
  Multi-Instance-Sperre, zeigt ein Start eine Warnung mit dem
  Grund. Von dort aus kann RoRoRo Roblox für dich schließen,
  erneut prüfen, Multi-Instance wieder einschalten oder
  trotzdem starten.
• Neu: Startest du mehrere Konten, fragt RoRoRo nur einmal.
  Startest du trotzdem, öffnet sich ein Konto, und RoRoRo sagt
  dir, wie viele ausgelassen wurden.
• Geändert: Solange sich nur ein Fenster öffnen kann, wartet
  der automatische Neubeitritt und versucht es später erneut,
  und der Start durch ein Plugin wird abgelehnt. Die Zeile des
  Kontos sagt, warum.
• Geändert: In diesem Zustand fragt Recycle, bevor es etwas
  beendet.
• Behoben: Schaltest du den Streamer-Modus ein, werden jetzt
  auch Kontonamen verborgen, die schon zu sehen waren.
• Behoben: Zwei Konten konnten denselben Streamer-Alias
  bekommen. Ein wiederholter Alias bekommt jetzt eine Zahl.

Beende RoRoRo, bevor du aus dem Store aktualisierst: Rechtsklick
auf das Symbol im Infobereich, dann „Beenden“. Ein Update, das
bei laufendem RoRoRo eintrifft, kann sich nicht installieren.

Sonst hat sich nichts geändert. Konten, Designs, Plugins,
Verlauf und alle anderen Einstellungen bleiben, wie sie sind.
```

## Copyright (single line)

```
© 2026 626 Labs LLC. Alle Rechte vorbehalten. „Roblox" ist eine Marke der Roblox Corporation. RoRoRo ist nicht mit der Roblox Corporation verbunden, von ihr befürwortet oder gesponsert.
```

## Trademark info

```
„Roblox" und das Roblox-Logo sind Marken der Roblox Corporation. RORORO ist ein unabhängiges Drittanbieter-Werkzeug, nicht mit der Roblox Corporation verbunden, von ihr befürwortet oder gesponsert. Der Markenbegriff wird ausschließlich zur Beschreibung der Kompatibilität mit der Roblox-Plattform verwendet. RORORO startet den offiziellen Roblox-Client unverändert.
```

## Screenshot captions (one per image, in file-number order)

Partner Center takes one caption per screenshot. These are in the order the files sort:
`01-accounts.png`, `02-account-panel.png`, `03-account-health.png`, `04-library.png`, `05-multi-instance-en.png`, `06-history.png`, `07-themes.png`, `08-theme-builder.png`, `09-plugins.png`, `10-compact-en.png` (v1.36 order, 2026-11-05; `05` and `10` carry over from English, hence `-en`; see `screenshots/README.md`).

```
Jedes Konto auf einen Blick: Robux, Plus, Freunde online, deine Notiz und das Spiel, in dem es gerade ist.
Öffne ein Konto, und seine Spiele sind direkt da: zuletzt gespielte, Favoriten und private Server, ein Klick zum Spielen.
Braucht ein Konto dich, sagt es das. Sitzung abgelaufen, Verifizierung nötig, von Roblox eingeschränkt, jeweils mit einer Lösung per Klick.
Jedes Spiel, das du gespielt, favorisiert oder gespeichert hast, in einer Bibliothek. Suche, filtere und wähle, welches Konto spielt.
Acht Roblox-Clients, acht Konten, ein PC. Jeder Fenstertitel trägt das Konto, das darin angemeldet ist — du weißt immer, welches welches ist.
Jeder Start wird aufgezeichnet, du siehst also, welches Konto was gespielt hat und wie lange.
Vier eingebaute Themes. Flatline transportiert überhaupt keine Bedeutung über Farbe, sodass bei Farbenblindheit, schlechtem Panel oder direkter Sonne nichts verloren geht.
Baue ein Theme aus zehn Farben, und es erscheint in der Auswahl. Es ist eine JSON-Datei, du kannst sie also weitergeben.
Plugins laufen als eigene Prozesse und fragen vorher. Du erteilst jede Berechtigung namentlich und kannst sie später widerrufen.
Der Kompaktmodus zeigt nur, was läuft. Hefte ihn in eine Ecke des Bildschirms und spiel weiter.
```

## Keywords (max 7, 40 chars each, 21 words total — one per box)

```
roblox
multi-instanz
multi-account
launcher
kontoverwaltung
zweitaccounts
multibox
```
