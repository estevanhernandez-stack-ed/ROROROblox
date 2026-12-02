# What's new in this version — v1.42.0.0

> The listing console reads the fenced blocks below (`apps/rororo-live`, `ref` pointed at the commit
> that carries this file and `reviewer-letter-1.42.0.0.md`): the English block for the en listing, and
> each translated block for its own language listing.
>
> **PREPARED 2026-12-01 on `docs/release-1.42`, NOT SHIPPED.** Drafted from `git log
> v1.41.0.0..aae426e` and the 2026-11-30 and 12-01 entries in `docs/decisions.md`. The translations
> are hand-written from the English block; the listing verifier's result is recorded in
> `submission-packet-1.42.0.0.md` section 7.
>
> **Written for someone on the v1.41 Store install.** One version's delta, five bullets. The tray
> handoff fix leads because it is the one a clan user has felt: launches dying until every window is
> closed. The update-day fix and the notice follow, then the backoff and the status cadence.
>
> **The first bullet depends on Este's live pass of the adoption.** If it fails, the release stops; if
> it passes, nothing here changes.
>
> **What the bullets do not say.** No account is named. "Helper" stands for Roblox's windowless tray
> client in every language, since nobody in the clan knows the word "tray client". No interval is
> quoted for the backoff beyond the hourly cap. The record layout, the logs RoRoRo now reads and the
> Store-check logging are in the release notes only.
>
> Register follows each existing sheet: **vous** in French, **вы** in Russian, **du** in German,
> informal elsewhere. Product nouns stay English and undeclined: RoRoRo, Roblox, Microsoft Store.
> The quit and nothing-else paragraphs are v1.41's, unchanged in every language.

---

## English

```
v1.42.0.0

Launches that stay up after a game closes

• Fixed: after you closed one game, new launches could crash
  about three seconds in until you closed every Roblox window.
  RoRoRo now leaves alone the helper Roblox keeps in the
  background and follows the launch Roblox hands to it.
• Fixed: when Roblox updated while your games were running, a
  launch could open a game no account owned. RoRoRo now checks
  each installed Roblox version on its own.
• If a launch still crashes at start, a line at the top of the
  window says so and, when it can tell, names the accounts whose
  windows to close.
• When Roblox refuses an account, RoRoRo stops asking Roblox
  about it and checks back less and less often, up to once an
  hour. Signing the account in again ends the pause.
• Roblox's status page is now read every 15 to 20 minutes
  instead of every ten.

Quit RoRoRo before updating from the Store: right-click the tray
icon and choose Quit. An update that lands while RoRoRo is
running can fail to install.

Nothing else moved. Accounts, themes, plugins, history and every
other setting carry over untouched.
```

## Deutsch

```
v1.42.0.0

Starts bleiben stabil, wenn du ein Spiel schließt

• Behoben: Nachdem du ein Spiel geschlossen hattest, konnten neue
  Starts nach etwa drei Sekunden abstürzen, bis du jedes
  Roblox-Fenster geschlossen hattest. RoRoRo lässt den Helfer,
  den Roblox im Hintergrund behält, jetzt in Ruhe und folgt dem
  Start, den Roblox an ihn übergibt.
• Behoben: Wenn Roblox aktualisierte, während deine Spiele
  liefen, konnte ein Start ein Spiel öffnen, das keinem Konto
  gehörte. RoRoRo prüft jetzt jede installierte Roblox-Version
  einzeln.
• Stürzt ein Start trotzdem gleich ab, sagt das eine Zeile oben
  im Fenster und nennt, wenn möglich, die Konten, deren Fenster
  du schließen musst.
• Verweigert Roblox ein Konto, fragt RoRoRo bei Roblox nicht mehr
  danach und prüft immer seltener nach, höchstens einmal pro
  Stunde. Meldest du das Konto neu an, endet die Pause.
• Roblox' Statusseite wird jetzt alle 15 bis 20 Minuten gelesen
  statt alle zehn.

Beende RoRoRo, bevor du aus dem Store aktualisierst: Rechtsklick
auf das Symbol im Infobereich, dann „Beenden“. Ein Update, das
bei laufendem RoRoRo eintrifft, kann sich nicht installieren.

Sonst hat sich nichts geändert. Konten, Designs, Plugins,
Verlauf und alle anderen Einstellungen bleiben, wie sie sind.
```

## Français

```
v1.42.0.0

Des lancements qui tiennent après la fermeture d'un jeu

• Corrigé : après la fermeture d'un jeu, les nouveaux lancements
  pouvaient planter au bout de trois secondes environ, jusqu'à
  ce que vous fermiez toutes les fenêtres Roblox. RoRoRo laisse
  désormais tranquille l'assistant que Roblox garde en
  arrière-plan et suit le lancement que Roblox lui confie.
• Corrigé : quand Roblox se mettait à jour pendant vos parties,
  un lancement pouvait ouvrir un jeu rattaché à aucun compte.
  RoRoRo vérifie maintenant chaque version de Roblox installée
  séparément.
• Si un lancement plante quand même au démarrage, une ligne en
  haut de la fenêtre le signale et, quand c'est possible, nomme
  les comptes dont il faut fermer les fenêtres.
• Quand Roblox refuse un compte, RoRoRo cesse d'interroger
  Roblox à son sujet et revérifie de moins en moins souvent,
  jusqu'à une fois par heure. Reconnecter le compte met fin à la
  pause.
• La page d'état de Roblox est maintenant lue toutes les 15 à 20
  minutes au lieu de toutes les dix.

Quittez RoRoRo avant de mettre à jour depuis le Store : clic
droit sur l'icône de la zone de notification, puis « Quitter ».
Une mise à jour qui arrive pendant que RoRoRo tourne peut
échouer à s'installer.

Rien d'autre n'a changé. Comptes, thèmes, plugins, historique et
tous les autres réglages sont conservés tels quels.
```

## Русский

```
v1.42.0.0

Запуски не падают после закрытия игры

• Исправлено: после закрытия одной игры новые запуски могли
  падать примерно через три секунды, пока вы не закрывали все
  окна Roblox. Теперь RoRoRo не трогает помощника, которого
  Roblox держит в фоне, и следит за запуском, который Roblox
  ему передаёт.
• Исправлено: если Roblox обновлялся, пока шли ваши игры, запуск
  мог открыть игру, не привязанную ни к одному аккаунту. Теперь
  RoRoRo проверяет каждую установленную версию Roblox отдельно.
• Если запуск всё же падает при старте, об этом говорит строка
  вверху окна и, когда может, называет аккаунты, чьи окна нужно
  закрыть.
• Когда Roblox отказывает аккаунту, RoRoRo перестаёт
  спрашивать о нём Roblox и проверяет всё реже, не чаще раза в
  час. Повторный вход в аккаунт снимает паузу.
• Страница статуса Roblox теперь читается каждые 15–20 минут
  вместо каждых десяти.

Выйдите из RoRoRo перед обновлением из Store: щёлкните правой
кнопкой по значку в трее и выберите «Выйти». Обновление,
пришедшее при работающем RoRoRo, может не установиться.

Больше ничего не изменилось. Аккаунты, темы, плагины, история и
все остальные настройки остаются как были.
```

## Português (Brasil)

```
v1.42.0.0

Inícios que não caem depois que um jogo fecha

• Corrigido: depois de fechar um jogo, novos inícios podiam cair
  uns três segundos depois de abrir, até você fechar todas as
  janelas do Roblox. Agora o RoRoRo deixa em paz o ajudante que
  o Roblox mantém em segundo plano e acompanha o início que o
  Roblox passa para ele.
• Corrigido: quando o Roblox atualizava com seus jogos abertos,
  um início podia abrir um jogo sem nenhuma conta dona. Agora o
  RoRoRo verifica cada versão instalada do Roblox separadamente.
• Se um início ainda cair ao abrir, uma linha no topo da janela
  avisa e, quando dá, diz de quais contas fechar as janelas.
• Quando o Roblox recusa uma conta, o RoRoRo para de perguntar
  ao Roblox sobre ela e confere cada vez menos, até uma vez por
  hora. Entrar na conta de novo encerra a pausa.
• A página de status do Roblox agora é lida a cada 15 a 20
  minutos, em vez de a cada dez.

Saia do RoRoRo antes de atualizar pela Store: clique com o
botão direito no ícone da bandeja e escolha “Sair”. Uma
atualização que chega com o RoRoRo aberto pode falhar ao
instalar.

Nada mais mudou. Contas, temas, plugins, histórico e todas as
outras configurações continuam como estavam.
```

## Polski

```
v1.42.0.0

Uruchomienia, które nie padają po zamknięciu gry

• Naprawiono: po zamknięciu jednej gry nowe uruchomienia mogły
  padać po około trzech sekundach, aż do zamknięcia wszystkich
  okien Roblox. RoRoRo zostawia teraz w spokoju pomocnika,
  którego Roblox trzyma w tle, i śledzi uruchomienie, które
  Roblox mu przekazuje.
• Naprawiono: gdy Roblox aktualizował się w trakcie twoich gier,
  uruchomienie mogło otworzyć grę bez przypisanego konta. RoRoRo
  sprawdza teraz każdą zainstalowaną wersję Roblox osobno.
• Jeśli uruchomienie i tak padnie na starcie, mówi o tym linia u
  góry okna i, gdy się da, wymienia konta, których okna trzeba
  zamknąć.
• Gdy Roblox odmawia kontu, RoRoRo przestaje pytać o nie Roblox
  i sprawdza coraz rzadziej, maksymalnie raz na godzinę. Ponowne
  zalogowanie konta kończy przerwę.
• Strona statusu Roblox jest teraz odczytywana co 15–20 minut
  zamiast co dziesięć.

Zakończ RoRoRo przed aktualizacją ze Store: kliknij prawym
przyciskiem ikonę w zasobniku i wybierz „Zakończ”. Aktualizacja,
która nadejdzie przy uruchomionym RoRoRo, może się nie
zainstalować.

Nic więcej się nie zmieniło. Konta, motywy, pluginy, historia i
wszystkie inne ustawienia zostają bez zmian.
```

## Español

```
v1.42.0.0

Inicios que aguantan después de cerrar un juego

• Corregido: tras cerrar un juego, los nuevos inicios podían
  fallar a los tres segundos más o menos, hasta que cerrabas
  todas las ventanas de Roblox. Ahora RoRoRo deja en paz al
  ayudante que Roblox mantiene en segundo plano y sigue el
  inicio que Roblox le pasa.
• Corregido: cuando Roblox se actualizaba con tus juegos
  abiertos, un inicio podía abrir un juego sin cuenta asignada.
  Ahora RoRoRo revisa cada versión instalada de Roblox por
  separado.
• Si un inicio aún falla al arrancar, una línea arriba de la
  ventana lo dice y, cuando puede, nombra las cuentas cuyas
  ventanas hay que cerrar.
• Cuando Roblox rechaza una cuenta, RoRoRo deja de preguntarle
  a Roblox por ella y vuelve a mirar cada vez menos, hasta una
  vez por hora. Volver a iniciar sesión en la cuenta termina la
  pausa.
• La página de estado de Roblox ahora se lee cada 15 a 20
  minutos en lugar de cada diez.

Sal de RoRoRo antes de actualizar desde la Store: haz clic
derecho en el icono de la bandeja y elige «Salir». Una
actualización que llega con RoRoRo abierto puede fallar al
instalarse.

Nada más cambió. Cuentas, temas, plugins, historial y todos los
demás ajustes se mantienen intactos.
```
