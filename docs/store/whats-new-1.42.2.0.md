# What's new in this version — v1.42.2.0

> The listing console reads the fenced blocks below (`apps/rororo-live`, `ref` pointed at the commit
> that carries this file and `reviewer-letter-1.42.2.0.md`): the English block for the en listing, and
> each translated block for its own language listing.
>
> **PREPARED 2026-12-05 on `docs/release-1.42.2`, NOT SHIPPED.** Drafted from `git diff
> v1.42.1.0..4a97b66` and the three 2026-12-03 tray entries in `docs/decisions.md` (timer restart,
> measured swap, 1.42.2 design). The translations are hand-written from the English block; the
> listing verifier's result is recorded in `submission-packet-1.42.2.0.md` section 7.
>
> **Written for someone on the v1.42.1 Store install.** One version's delta, three bullets. The first
> is the hold 1.42.1 added, now replaced: it is "Changed", not "Fixed", because the hold was the fix
> and did what it said. The second is the one thing 1.42.1 got wrong in use: Roblox restarts its own
> helper on a timer, and every launch after that was held. The third says the hold is still there as
> the fallback.
>
> **What the bullets do not say.** No account is named. "Helper" stands for Roblox's windowless tray
> client in every language, as in v1.42.0 and v1.42.1. "About four seconds" is measured: a launch
> that got a fresh helper was adopted about 10 s after the click, against about 6 s for one that did
> not (RoRoRo's log, six launches, 2026-12-03 to 2026-12-05). That two launches into a helper take
> turns is in the release notes only.
>
> Register follows each existing sheet: **vous** in French, **вы** in Russian, **du** in German,
> informal elsewhere. Product nouns stay English and undeclined: RoRoRo, Roblox, Microsoft Store. The
> helper, hold and launch words are v1.42.1's in every language. The quit and nothing-else paragraphs
> are v1.42.1's, lifted by script and unchanged in every language. No UI label is quoted in the new
> bullets.

---

## English

```
v1.42.2.0

Any account can launch next

• Changed: 1.42.1 held a launch when the helper Roblox keeps in
  the background carried another account's name, and you had to
  launch that account first or close every Roblox window.
  RoRoRo now starts a fresh helper for the account you picked,
  and the launch goes through. It takes about four seconds
  longer.
• Fixed: Roblox restarts its helper on its own from time to
  time. After that, 1.42.1 held every launch until you closed
  every Roblox window. Those launches go through now.
• If RoRoRo cannot set up the fresh helper, it still holds the
  launch and says so at the top of the window.

Quit RoRoRo before updating from the Store: right-click the tray
icon and choose Quit. An update that lands while RoRoRo is
running can fail to install.

Nothing else moved. Accounts, themes, plugins, history and every
other setting carry over untouched.
```

## Deutsch

```
v1.42.2.0

Jedes Konto kann als Nächstes starten

• Geändert: 1.42.1 hielt einen Start an, wenn der Helfer, den
  Roblox im Hintergrund behält, den Namen eines anderen Kontos
  trug, und du musstest zuerst jenes Konto starten oder alle
  Roblox-Fenster schließen. RoRoRo startet jetzt einen neuen
  Helfer für das Konto, das du gewählt hast, und der Start
  läuft durch. Das dauert etwa vier Sekunden länger.
• Behoben: Roblox startet seinen Helfer von Zeit zu Zeit von
  selbst neu. Danach hielt 1.42.1 jeden Start an, bis du alle
  Roblox-Fenster geschlossen hattest. Diese Starts laufen jetzt
  durch.
• Kann RoRoRo den neuen Helfer nicht einrichten, hält es den
  Start weiterhin an und sagt das oben im Fenster.

Beende RoRoRo, bevor du aus dem Store aktualisierst: Rechtsklick
auf das Symbol im Infobereich, dann „Beenden“. Ein Update, das
bei laufendem RoRoRo eintrifft, kann sich nicht installieren.

Sonst hat sich nichts geändert. Konten, Designs, Plugins,
Verlauf und alle anderen Einstellungen bleiben, wie sie sind.
```

## Français

```
v1.42.2.0

N'importe quel compte peut être lancé ensuite

• Modifié : la 1.42.1 suspendait un lancement quand l'assistant
  que Roblox garde en arrière-plan portait le nom d'un autre
  compte, et vous deviez d'abord lancer ce compte ou fermer
  toutes les fenêtres Roblox. RoRoRo démarre désormais un
  nouvel assistant pour le compte choisi, et le lancement
  aboutit. Cela prend environ quatre secondes de plus.
• Corrigé : Roblox redémarre son assistant de lui-même de temps
  en temps. Après cela, la 1.42.1 suspendait chaque lancement
  jusqu'à la fermeture de toutes les fenêtres Roblox. Ces
  lancements aboutissent maintenant.
• Si RoRoRo ne peut pas mettre en place le nouvel assistant, il
  suspend toujours le lancement et l'indique en haut de la
  fenêtre.

Quittez RoRoRo avant de mettre à jour depuis le Store : clic
droit sur l'icône de la zone de notification, puis « Quitter ».
Une mise à jour qui arrive pendant que RoRoRo tourne peut
échouer à s'installer.

Rien d'autre n'a changé. Comptes, thèmes, plugins, historique et
tous les autres réglages sont conservés tels quels.
```

## Русский

```
v1.42.2.0

Следующим можно запустить любой аккаунт

• Изменено: в 1.42.1 запуск останавливался, если помощник,
  которого Roblox держит в фоне, хранил имя другого аккаунта, и
  вам приходилось сначала запускать тот аккаунт или закрывать
  все окна Roblox. Теперь RoRoRo запускает нового помощника для
  выбранного аккаунта, и запуск проходит. Это занимает примерно
  на четыре секунды больше.
• Исправлено: время от времени Roblox сам перезапускает своего
  помощника. После этого в 1.42.1 останавливался каждый запуск,
  пока вы не закрывали все окна Roblox. Теперь такие запуски
  проходят.
• Если RoRoRo не удаётся подготовить нового помощника, он
  по-прежнему останавливает запуск и сообщает об этом вверху
  окна.

Выйдите из RoRoRo перед обновлением из Store: щёлкните правой
кнопкой по значку в трее и выберите «Выйти». Обновление,
пришедшее при работающем RoRoRo, может не установиться.

Больше ничего не изменилось. Аккаунты, темы, плагины, история и
все остальные настройки остаются как были.
```

## Português (Brasil)

```
v1.42.2.0

Qualquer conta pode ser iniciada em seguida

• Alterado: a 1.42.1 suspendia um início quando o ajudante que
  o Roblox mantém em segundo plano trazia o nome de outra
  conta, e você precisava iniciar aquela conta primeiro ou
  fechar todas as janelas do Roblox. Agora o RoRoRo abre um
  ajudante novo para a conta que você escolheu, e o início
  segue em frente. Leva cerca de quatro segundos a mais.
• Corrigido: de tempos em tempos o Roblox reinicia o ajudante
  sozinho. Depois disso, a 1.42.1 suspendia todo início até
  você fechar todas as janelas do Roblox. Agora esses inícios
  seguem em frente.
• Se o RoRoRo não conseguir preparar o ajudante novo, ele ainda
  suspende o início e avisa no topo da janela.

Saia do RoRoRo antes de atualizar pela Store: clique com o
botão direito no ícone da bandeja e escolha “Sair”. Uma
atualização que chega com o RoRoRo aberto pode falhar ao
instalar.

Nada mais mudou. Contas, temas, plugins, histórico e todas as
outras configurações continuam como estavam.
```

## Polski

```
v1.42.2.0

Każde konto można uruchomić jako następne

• Zmieniono: wersja 1.42.1 wstrzymywała uruchomienie, gdy
  pomocnik, którego Roblox trzyma w tle, nosił nazwę innego
  konta, i trzeba było najpierw uruchomić tamto konto albo
  zamknąć wszystkie okna Roblox. RoRoRo uruchamia teraz nowego
  pomocnika dla wybranego konta i uruchomienie dochodzi do
  skutku. Trwa to około czterech sekund dłużej.
• Naprawiono: Roblox co jakiś czas sam uruchamia swojego
  pomocnika ponownie. Potem wersja 1.42.1 wstrzymywała każde
  uruchomienie aż do zamknięcia wszystkich okien Roblox. Teraz
  te uruchomienia dochodzą do skutku.
• Jeśli RoRoRo nie może przygotować nowego pomocnika, nadal
  wstrzymuje uruchomienie i informuje o tym u góry okna.

Zakończ RoRoRo przed aktualizacją ze Store: kliknij prawym
przyciskiem ikonę w zasobniku i wybierz „Zakończ”. Aktualizacja,
która nadejdzie przy uruchomionym RoRoRo, może się nie
zainstalować.

Nic więcej się nie zmieniło. Konta, motywy, pluginy, historia i
wszystkie inne ustawienia zostają bez zmian.
```

## Español

```
v1.42.2.0

Cualquier cuenta puede iniciarse a continuación

• Cambiado: la 1.42.1 detenía un inicio cuando el ayudante que
  Roblox mantiene en segundo plano llevaba el nombre de otra
  cuenta, y tenías que iniciar antes esa cuenta o cerrar todas
  las ventanas de Roblox. Ahora RoRoRo abre un ayudante nuevo
  para la cuenta que elegiste, y el inicio sigue adelante.
  Tarda unos cuatro segundos más.
• Corregido: Roblox reinicia su ayudante por sí solo de vez en
  cuando. Después, la 1.42.1 detenía todos los inicios hasta
  que cerrabas todas las ventanas de Roblox. Ahora esos inicios
  siguen adelante.
• Si RoRoRo no puede preparar el ayudante nuevo, sigue
  deteniendo el inicio y lo indica en la parte superior de la
  ventana.

Sal de RoRoRo antes de actualizar desde la Store: haz clic
derecho en el icono de la bandeja y elige «Salir». Una
actualización que llega con RoRoRo abierto puede fallar al
instalarse.

Nada más cambió. Cuentas, temas, plugins, historial y todos los
demás ajustes se mantienen intactos.
```
