# What's new in this version — v1.47.0.0

> The listing console reads the fenced blocks below (`apps/rororo-live`, `ref` pointed at the commit
> that carries this file and `reviewer-letter-1.47.0.0.md`): the English block for the en listing, and
> each translated block for its own language listing.
>
> **PREPARED 2026-12-27 on `docs/1.47-whats-new`, NOT SHIPPED.** Drafted from `git log
> v1.46.0.0..main` (PRs #393 to #398). The owner asked for these notes on 2026-12-27 and has not
> read the blocks; the Store commit waits for his word. The translations are hand-written from the
> English block. Nobody who speaks these languages natively has read them.
>
> **Written for someone on the v1.46 Store install.** One version's delta, six bullets: the
> one-window warning, the batch asked once, automatic launches held, Recycle asking, and the two
> streamer fixes (#359 names on screen, #358 repeated aliases). Left out as too small for the Store
> page: the lock banner no longer showing when a compatible tool shares the lock, the reworded lock
> notices (#398), the startup launch refused in that state, and the cursor fence (#260, a test). The
> release notes carry them.
>
> **No UI label is quoted.** The warning's actions are described, not named. "Multi-Instance" keeps
> its name in every language (the owner's ruling); "Recycle" is shipped untranslated in every culture
> (`MainWindow_Recycle`). "Multi-instance lock" follows each culture's `OneWindow_Reason_RobloxHoldsLock`,
> "auto-rejoin" each culture's `SettingsPage_AutoRejoinPausesForAnAccount`, and "streamer mode" each
> culture's `Tray_StreamerMode`.
>
> Register follows each existing sheet: **vous** in French, **вы** in Russian, **du** in German,
> informal elsewhere. Product nouns stay English and undeclined: RoRoRo, Roblox, Microsoft Store.
> The quit and nothing-else paragraphs are v1.46's, unchanged in every language, copied by script.

---

## English

```
v1.47.0.0

RoRoRo now tells you when only one Roblox window can open

• New: when Multi-Instance is off, or Roblox is holding the
  multi-instance lock, a launch shows a warning that says why.
  From there RoRoRo can close Roblox for you, check again,
  turn Multi-Instance back on, or launch anyway.
• New: launching several accounts asks once. Launching anyway
  opens one account and tells you how many were left out.
• Changed: while only one window can open, auto-rejoin waits
  and tries again later, and a plugin's launch is refused. The
  account's row says why.
• Changed: in that state, Recycle asks before it stops
  anything.
• Fixed: turning on streamer mode now hides account names
  that were already on screen.
• Fixed: two accounts could get the same streamer alias. A
  repeated alias now takes a number.

Quit RoRoRo before updating from the Store: right-click the tray
icon and choose Quit. An update that lands while RoRoRo is
running can fail to install.

Nothing else moved. Accounts, themes, plugins, history and every
other setting carry over untouched.
```

## Deutsch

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

## Français

```
v1.47.0.0

RoRoRo vous dit maintenant quand une seule fenêtre Roblox peut s'ouvrir

• Nouveau : quand Multi-Instance est désactivé, ou que Roblox
  détient le verrou multi-instance, un lancement affiche un
  avertissement qui dit pourquoi. De là, RoRoRo peut fermer
  Roblox pour vous, vérifier à nouveau, réactiver
  Multi-Instance ou lancer quand même.
• Nouveau : lancer plusieurs comptes ne demande qu'une fois.
  Lancer quand même ouvre un compte et vous dit combien ont
  été laissés de côté.
• Modifié : tant qu'une seule fenêtre peut s'ouvrir, la
  reconnexion automatique attend et réessaie plus tard, et le
  lancement par un plugin est refusé. La ligne du compte dit
  pourquoi.
• Modifié : dans cet état, Recycle demande avant d'arrêter
  quoi que ce soit.
• Corrigé : activer le mode streamer masque maintenant les
  noms de comptes déjà affichés.
• Corrigé : deux comptes pouvaient recevoir le même alias de
  streamer. Un alias répété prend maintenant un numéro.

Quittez RoRoRo avant de mettre à jour depuis le Store : clic
droit sur l'icône de la zone de notification, puis « Quitter ».
Une mise à jour qui arrive pendant que RoRoRo tourne peut
échouer à s'installer.

Rien d'autre n'a changé. Comptes, thèmes, plugins, historique et
tous les autres réglages sont conservés tels quels.
```

## Русский

```
v1.47.0.0

RoRoRo теперь сообщает, когда может открыться только одно окно Roblox

• Новое: если Multi-Instance выключен или Roblox держит
  блокировку multi-instance, при запуске появляется
  предупреждение с причиной. Оттуда RoRoRo может закрыть
  Roblox за вас, проверить снова, снова включить
  Multi-Instance или всё равно запустить.
• Новое: при запуске нескольких аккаунтов вопрос задаётся
  один раз. Если всё равно запустить, откроется один аккаунт,
  и RoRoRo скажет, сколько пропущено.
• Изменено: пока может открыться только одно окно,
  автоперезаход ждёт и пробует позже, а запуск от плагина
  отклоняется. Строка аккаунта объясняет почему.
• Изменено: в этом состоянии Recycle спрашивает, прежде чем
  что-либо остановить.
• Исправлено: при включении режима стримера теперь скрываются
  и имена аккаунтов, которые уже были на экране.
• Исправлено: два аккаунта могли получить один и тот же
  псевдоним стримера. Повторный псевдоним теперь получает
  номер.

Выйдите из RoRoRo перед обновлением из Store: щёлкните правой
кнопкой по значку в трее и выберите «Выйти». Обновление,
пришедшее при работающем RoRoRo, может не установиться.

Больше ничего не изменилось. Аккаунты, темы, плагины, история и
все остальные настройки остаются как были.
```

## Português (Brasil)

```
v1.47.0.0

O RoRoRo agora avisa quando só uma janela do Roblox pode abrir

• Novo: quando o Multi-Instance está desligado, ou o Roblox
  está com o bloqueio de multi-instance, uma inicialização
  mostra um aviso que diz o motivo. Dali, o RoRoRo pode fechar
  o Roblox para você, verificar de novo, religar o
  Multi-Instance ou iniciar mesmo assim.
• Novo: iniciar várias contas pergunta só uma vez. Iniciar
  mesmo assim abre uma conta e diz quantas ficaram de fora.
• Mudou: enquanto só uma janela pode abrir, a reentrada
  automática espera e tenta de novo depois, e a inicialização
  por um plugin é recusada. A linha da conta diz o motivo.
• Mudou: nesse estado, o Recycle pergunta antes de parar
  qualquer coisa.
• Corrigido: ligar o modo streamer agora esconde também os
  nomes de contas que já estavam na tela.
• Corrigido: duas contas podiam receber o mesmo apelido de
  streamer. Um apelido repetido agora ganha um número.

Saia do RoRoRo antes de atualizar pela Store: clique com o
botão direito no ícone da bandeja e escolha “Sair”. Uma
atualização que chega com o RoRoRo aberto pode falhar ao
instalar.

Nada mais mudou. Contas, temas, plugins, histórico e todas as
outras configurações continuam como estavam.
```

## Polski

```
v1.47.0.0

RoRoRo mówi teraz, kiedy może otworzyć się tylko jedno okno Roblox

• Nowość: gdy Multi-Instance jest wyłączone albo Roblox
  trzyma blokadę multi-instance, uruchomienie pokazuje
  ostrzeżenie z powodem. Stamtąd RoRoRo może zamknąć Roblox
  za ciebie, sprawdzić ponownie, z powrotem włączyć
  Multi-Instance albo uruchomić mimo to.
• Nowość: uruchamianie kilku kont pyta tylko raz.
  Uruchomienie mimo to otwiera jedno konto i mówi, ile
  pominięto.
• Zmiana: dopóki może otworzyć się tylko jedno okno,
  automatyczne ponowne dołączanie czeka i próbuje później,
  a uruchomienie przez plugin jest odrzucane. Wiersz konta
  mówi dlaczego.
• Zmiana: w tym stanie Recycle pyta, zanim cokolwiek
  zatrzyma.
• Poprawka: włączenie trybu streamera ukrywa teraz także
  nazwy kont, które były już na ekranie.
• Poprawka: dwa konta mogły dostać ten sam alias streamera.
  Powtórzony alias dostaje teraz numer.

Zakończ RoRoRo przed aktualizacją ze Store: kliknij prawym
przyciskiem ikonę w zasobniku i wybierz „Zakończ”. Aktualizacja,
która nadejdzie przy uruchomionym RoRoRo, może się nie
zainstalować.

Nic więcej się nie zmieniło. Konta, motywy, pluginy, historia i
wszystkie inne ustawienia zostają bez zmian.
```

## Español

```
v1.47.0.0

RoRoRo ahora te avisa cuando solo se puede abrir una ventana de Roblox

• Nuevo: cuando Multi-Instance está desactivado, o Roblox
  tiene el bloqueo de multi-instance, un inicio muestra un
  aviso que dice por qué. Desde ahí, RoRoRo puede cerrar
  Roblox por ti, volver a comprobar, reactivar Multi-Instance
  o iniciar de todos modos.
• Nuevo: iniciar varias cuentas pregunta una sola vez.
  Iniciar de todos modos abre una cuenta y te dice cuántas se
  quedaron fuera.
• Cambio: mientras solo se pueda abrir una ventana, el
  reingreso automático espera y lo vuelve a intentar más
  tarde, y el inicio desde un plugin se rechaza. La fila de
  la cuenta dice por qué.
• Cambio: en ese estado, Recycle pregunta antes de detener
  nada.
• Corregido: activar el modo streamer ahora oculta también
  los nombres de cuentas que ya estaban en pantalla.
• Corregido: dos cuentas podían recibir el mismo alias de
  streamer. Un alias repetido ahora lleva un número.

Sal de RoRoRo antes de actualizar desde la Store: haz clic
derecho en el icono de la bandeja y elige «Salir». Una
actualización que llega con RoRoRo abierto puede fallar al
instalarse.

Nada más cambió. Cuentas, temas, plugins, historial y todos los
demás ajustes se mantienen intactos.
```

## Türkçe

```
v1.47.0.0

RoRoRo artık yalnızca bir Roblox penceresi açılabildiğinde sana söylüyor

• Yeni: Multi-Instance kapalıyken ya da Multi-Instance kilidi
  Roblox'tayken, bir başlatma nedenini söyleyen bir uyarı
  gösteriyor. Oradan RoRoRo Roblox'u senin için kapatabilir,
  yeniden kontrol edebilir, Multi-Instance'ı yeniden açabilir
  ya da yine de başlatabilir.
• Yeni: birkaç hesabı başlatmak yalnızca bir kez soruyor.
  Yine de başlatırsan bir hesap açılıyor ve kaç hesabın
  dışarıda kaldığı söyleniyor.
• Değişti: yalnızca bir pencere açılabildiği sürece otomatik
  yeniden katılma bekliyor ve daha sonra yeniden deniyor, bir
  eklentinin başlatması ise reddediliyor. Hesabın satırı
  nedenini söylüyor.
• Değişti: bu durumda Recycle bir şeyi durdurmadan önce
  soruyor.
• Düzeltme: yayıncı modunu açmak artık ekranda zaten olan
  hesap adlarını da gizliyor.
• Düzeltme: iki hesap aynı yayıncı takma adını alabiliyordu.
  Tekrarlanan bir takma ad artık bir numara alıyor.

Store'dan güncellemeden önce RoRoRo'dan çık: tepsi simgesine
sağ tıkla ve Çıkış'ı seç. RoRoRo çalışırken gelen bir güncelleme
yüklenemeyebilir.

Başka bir şey değişmedi. Hesaplar, temalar, eklentiler, geçmiş
ve diğer tüm ayarlar olduğu gibi kalır.
```

## Bahasa Indonesia

```
v1.47.0.0

RoRoRo kini memberi tahu saat hanya satu jendela Roblox yang bisa terbuka

• Baru: saat Multi-Instance mati, atau Roblox memegang kunci
  multi-instance, peluncuran menampilkan peringatan beserta
  alasannya. Dari situ RoRoRo bisa menutup Roblox untukmu,
  memeriksa lagi, menyalakan lagi Multi-Instance, atau tetap
  meluncurkan.
• Baru: meluncurkan beberapa akun hanya bertanya sekali.
  Tetap meluncurkan membuka satu akun dan memberi tahu berapa
  yang dilewati.
• Berubah: selama hanya satu jendela yang bisa terbuka,
  gabung ulang otomatis menunggu dan mencoba lagi nanti, dan
  peluncuran oleh plugin ditolak. Baris akun itu menyebutkan
  alasannya.
• Berubah: dalam keadaan itu, Recycle bertanya sebelum
  menghentikan apa pun.
• Perbaikan: menyalakan mode streamer kini juga
  menyembunyikan nama akun yang sudah tampil di layar.
• Perbaikan: dua akun bisa mendapat alias streamer yang sama.
  Alias yang berulang kini diberi nomor.

Keluar dari RoRoRo sebelum memperbarui dari Store: klik kanan
ikon baki sistem dan pilih Keluar. Pembaruan yang masuk saat
RoRoRo sedang berjalan bisa gagal terinstal.

Tidak ada yang lain berubah. Akun, tema, plugin, riwayat, dan
semua pengaturan lain tetap seperti semula.
```
