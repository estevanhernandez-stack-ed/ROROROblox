# What's new in this version — v1.42.1.0

> The listing console reads the fenced blocks below (`apps/rororo-live`, `ref` pointed at the commit
> that carries this file and `reviewer-letter-1.42.1.0.md`): the English block for the en listing, and
> each translated block for its own language listing.
>
> **PREPARED 2026-12-03 on `docs/release-1.42.1`, NOT SHIPPED.** Drafted from `git log
> v1.42.0.0..21e2dd3` and the 2026-12-03 entries in `docs/decisions.md`. The translations are
> hand-written from the English block; the listing verifier's result is recorded in
> `submission-packet-1.42.1.0.md` section 7.
>
> **Written for someone on the v1.42.0 Store install.** One version's delta, three bullets. The first
> says what went wrong in the words a user would use: the check showed the wrong account's name. It
> does not say a launch signed in as another account, because that was never shown (decisions.md,
> 2026-12-03). The second is the cost of the fix, stated as what to do. The third is the new row state.
>
> **What the bullets do not say.** No account is named. "Helper" stands for Roblox's windowless tray
> client in every language, as in v1.42.0. The stored-identity mechanism, the parent-process read and
> the five-minute wait behind "Sign in again" are in the release notes only.
>
> Register follows each existing sheet: **vous** in French, **вы** in Russian, **du** in German,
> informal elsewhere. Product nouns stay English and undeclined: RoRoRo, Roblox, Microsoft Store.
> "Sign in again" is quoted as each culture's shipped label (`Shell_Health_SignInAgain`). The quit and
> nothing-else paragraphs are v1.42.0's, unchanged in every language.

---

## English

```
v1.42.1.0

Each account keeps its own name

• Fixed: after you closed or stopped one account's game and
  launched a different account, Roblox could run the new launch
  in the helper it keeps in the background. If Roblox then
  asked you to prove you're human, the check showed the wrong
  account's name. RoRoRo now holds that launch and tells you
  which account to launch first.
• What that means: after one account's game closes while others
  keep running, launch that same account next, or close every
  Roblox window first.
• An account Roblox keeps refusing now says "Sign in again", and
  launching it opens the sign-in instead of a join that can only
  fail.

Quit RoRoRo before updating from the Store: right-click the tray
icon and choose Quit. An update that lands while RoRoRo is
running can fail to install.

Nothing else moved. Accounts, themes, plugins, history and every
other setting carry over untouched.
```

## Deutsch

```
v1.42.1.0

Jedes Konto behält seinen eigenen Namen

• Behoben: Nachdem du das Spiel eines Kontos geschlossen oder
  gestoppt und ein anderes Konto gestartet hattest, konnte
  Roblox den neuen Start im Helfer ausführen, den es im
  Hintergrund behält. Verlangte Roblox dann den Nachweis, dass
  du ein Mensch bist, stand dort der Name des falschen Kontos.
  RoRoRo hält diesen Start jetzt an und sagt dir, welches Konto
  du zuerst starten musst.
• Das heißt: Schließt sich das Spiel eines Kontos, während
  andere weiterlaufen, starte als Nächstes dasselbe Konto oder
  schließ zuerst alle Roblox-Fenster.
• Ein Konto, das Roblox immer wieder verweigert, zeigt jetzt
  „Neu anmelden“, und ein Start öffnet die Anmeldung statt eines
  Beitritts, der nur scheitern kann.

Beende RoRoRo, bevor du aus dem Store aktualisierst: Rechtsklick
auf das Symbol im Infobereich, dann „Beenden“. Ein Update, das
bei laufendem RoRoRo eintrifft, kann sich nicht installieren.

Sonst hat sich nichts geändert. Konten, Designs, Plugins,
Verlauf und alle anderen Einstellungen bleiben, wie sie sind.
```

## Français

```
v1.42.1.0

Chaque compte garde son propre nom

• Corrigé : après avoir fermé ou arrêté le jeu d'un compte puis
  lancé un autre compte, Roblox pouvait exécuter le nouveau
  lancement dans l'assistant qu'il garde en arrière-plan. Si
  Roblox vous demandait alors de prouver que vous êtes humain,
  la vérification affichait le nom du mauvais compte. RoRoRo
  suspend désormais ce lancement et vous indique quel compte
  lancer d'abord.
• En pratique : quand le jeu d'un compte se ferme alors que
  d'autres tournent encore, lancez ensuite ce même compte, ou
  fermez d'abord toutes les fenêtres Roblox.
• Un compte que Roblox refuse sans cesse affiche maintenant
  « Se reconnecter », et le lancer ouvre la connexion au lieu
  d'une tentative vouée à l'échec.

Quittez RoRoRo avant de mettre à jour depuis le Store : clic
droit sur l'icône de la zone de notification, puis « Quitter ».
Une mise à jour qui arrive pendant que RoRoRo tourne peut
échouer à s'installer.

Rien d'autre n'a changé. Comptes, thèmes, plugins, historique et
tous les autres réglages sont conservés tels quels.
```

## Русский

```
v1.42.1.0

У каждого аккаунта остаётся своё имя

• Исправлено: если вы закрывали или останавливали игру одного
  аккаунта и запускали другой, Roblox мог выполнить новый
  запуск в помощнике, которого держит в фоне. Если затем Roblox
  просил подтвердить, что вы человек, проверка показывала имя
  не того аккаунта. Теперь RoRoRo останавливает такой запуск и
  говорит, какой аккаунт запустить первым.
• На практике: когда игра одного аккаунта закрывается, а другие
  продолжают работать, запустите следующим тот же аккаунт или
  сначала закройте все окна Roblox.
• Аккаунт, которому Roblox раз за разом отказывает, теперь
  показывает «Войти заново», и запуск открывает вход вместо
  попытки, которая может только провалиться.

Выйдите из RoRoRo перед обновлением из Store: щёлкните правой
кнопкой по значку в трее и выберите «Выйти». Обновление,
пришедшее при работающем RoRoRo, может не установиться.

Больше ничего не изменилось. Аккаунты, темы, плагины, история и
все остальные настройки остаются как были.
```

## Português (Brasil)

```
v1.42.1.0

Cada conta mantém o próprio nome

• Corrigido: depois de fechar ou parar o jogo de uma conta e
  iniciar outra conta, o Roblox podia rodar o novo início no
  ajudante que ele mantém em segundo plano. Se o Roblox então
  pedisse para provar que você é humano, a verificação mostrava
  o nome da conta errada. Agora o RoRoRo suspende esse início e
  diz qual conta iniciar primeiro.
• Na prática: quando o jogo de uma conta fecha e as outras
  continuam abertas, inicie essa mesma conta em seguida ou
  feche antes todas as janelas do Roblox.
• Uma conta que o Roblox recusa repetidamente agora mostra
  “Entrar de novo”, e iniciá-la abre o login em vez de uma
  entrada que só pode falhar.

Saia do RoRoRo antes de atualizar pela Store: clique com o
botão direito no ícone da bandeja e escolha “Sair”. Uma
atualização que chega com o RoRoRo aberto pode falhar ao
instalar.

Nada mais mudou. Contas, temas, plugins, histórico e todas as
outras configurações continuam como estavam.
```

## Polski

```
v1.42.1.0

Każde konto zachowuje swoją nazwę

• Naprawiono: po zamknięciu lub zatrzymaniu gry jednego konta i
  uruchomieniu innego Roblox mógł wykonać nowe uruchomienie w
  pomocniku, którego trzyma w tle. Jeśli Roblox prosił wtedy o
  potwierdzenie, że jesteś człowiekiem, weryfikacja pokazywała
  nazwę niewłaściwego konta. RoRoRo wstrzymuje teraz takie
  uruchomienie i mówi, które konto uruchomić najpierw.
• W praktyce: gdy gra jednego konta się zamknie, a inne dalej
  działają, uruchom następnie to samo konto albo najpierw
  zamknij wszystkie okna Roblox.
• Konto, któremu Roblox wciąż odmawia, pokazuje teraz „Zaloguj
  się ponownie”, a jego uruchomienie otwiera logowanie zamiast
  dołączania, które może się tylko nie udać.

Zakończ RoRoRo przed aktualizacją ze Store: kliknij prawym
przyciskiem ikonę w zasobniku i wybierz „Zakończ”. Aktualizacja,
która nadejdzie przy uruchomionym RoRoRo, może się nie
zainstalować.

Nic więcej się nie zmieniło. Konta, motywy, pluginy, historia i
wszystkie inne ustawienia zostają bez zmian.
```

## Español

```
v1.42.1.0

Cada cuenta conserva su propio nombre

• Corregido: tras cerrar o detener el juego de una cuenta e
  iniciar otra, Roblox podía ejecutar el nuevo inicio en el
  ayudante que mantiene en segundo plano. Si Roblox te pedía
  entonces demostrar que eres humano, la verificación mostraba
  el nombre de la cuenta equivocada. Ahora RoRoRo detiene ese
  inicio y te dice qué cuenta iniciar primero.
• En la práctica: cuando el juego de una cuenta se cierra y las
  demás siguen abiertas, inicia después esa misma cuenta o
  cierra antes todas las ventanas de Roblox.
• Una cuenta que Roblox rechaza una y otra vez ahora muestra
  «Inicia sesión de nuevo», e iniciarla abre el inicio de sesión
  en lugar de una entrada que solo puede fallar.

Sal de RoRoRo antes de actualizar desde la Store: haz clic
derecho en el icono de la bandeja y elige «Salir». Una
actualización que llega con RoRoRo abierto puede fallar al
instalarse.

Nada más cambió. Cuentas, temas, plugins, historial y todos los
demás ajustes se mantienen intactos.
```
