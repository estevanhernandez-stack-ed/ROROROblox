# What's new in this version — v1.43.1.0

> The listing console reads the fenced blocks below (`apps/rororo-live`, `ref` pointed at the commit
> that carries this file and `reviewer-letter-1.43.1.0.md`): the English block for the en listing, and
> each translated block for its own language listing.
>
> **PREPARED 2026-12-09 on `chore/release-1.43.1`, NOT SHIPPED.** Drafted from `git diff
> v1.43.0.0..8691536` (PR #339) and the 2026-12-09 entries in `docs/decisions.md`. The translations
> are hand-written from the English block; the listing verifier's result is recorded in
> `submission-packet-1.43.1.0.md` section 7 (run at `221ecdd`: ten flags, all its rule 3 on the
> tray's Quit label and on the error's name, all overruled; nothing on the three new bullets).
> Nobody who speaks these languages natively has read them.
>
> **Written for someone on the v1.43.0 Store install.** One version's delta, three bullets: the
> refused sign-in is recognised and one button resets it, the setting that runs the reset by itself,
> and the notification that points at the button.
>
> **What the bullets do not say.** They do not say the reset clears the error: it has cleared it on
> one PC (release notes, known issues), so the first bullet says what the button does and stops. They
> do not name the file. "Sometimes" is three sightings on one PC (2026-12-02, 12-07, 12-09). "Games
> you have open stay open" is the first click; the reset that closes every Roblox window is the
> fallback and is in the release notes, not here.
>
> **The error is named as the app names it.** English quotes Roblox's own dialog, "Error Code: 403".
> The eight translations use the words of the app's own line in that language (Fehler 403, erreur
> 403, ошибка 403 and so on), not a guess at Roblox's translated dialog, which was not read.
>
> Register follows each existing sheet: **vous** in French, **вы** in Russian, **du** in German,
> informal elsewhere. Product nouns stay English and undeclined: RoRoRo, Roblox, Microsoft Store.
> Sign-in, saved sign-in, reset and launch are each language's words from the shipped strings
> (`RobloxLine_SignInRefused`, `SettingsPage_AutoResetRobloxSignIn`). The quit and nothing-else
> paragraphs are v1.43's, unchanged in every language. No UI label is quoted.

---

## English

```
v1.43.1.0

A reset for Roblox's "Error Code: 403" at sign-in

• New: Roblox's own client sometimes refuses the sign-in for
  every account on a PC ("Error Code: 403"). RoRoRo now says so
  at the top of its window, and one button resets Roblox's saved
  sign-in and launches again. Games you have open stay open.
• New: a setting, off until you turn it on, runs that reset by
  itself when no game is open.
• New: when RoRoRo is behind another window, a notification by
  the tray says where the button is.

Quit RoRoRo before updating from the Store: right-click the tray
icon and choose Quit. An update that lands while RoRoRo is
running can fail to install.

Nothing else moved. Accounts, themes, plugins, history and every
other setting carry over untouched.
```

## Deutsch

```
v1.43.1.0

Zurücksetzen bei Roblox-Fehler 403 bei der Anmeldung

• Neu: Manchmal lehnt der Roblox-Client selbst die Anmeldung für
  jedes Konto auf einem PC ab (Fehler 403). RoRoRo sagt das
  jetzt oben in seinem Fenster, und eine Schaltfläche setzt die
  gespeicherte Roblox-Anmeldung zurück und startet erneut.
  Offene Spiele bleiben offen.
• Neu: Eine Einstellung, die aus ist, bis du sie einschaltest,
  führt dieses Zurücksetzen von selbst aus, wenn kein Spiel
  offen ist.
• Neu: Liegt RoRoRo hinter einem anderen Fenster, zeigt eine
  Benachrichtigung am Infobereich, wo die Schaltfläche ist.

Beende RoRoRo, bevor du aus dem Store aktualisierst: Rechtsklick
auf das Symbol im Infobereich, dann „Beenden“. Ein Update, das
bei laufendem RoRoRo eintrifft, kann sich nicht installieren.

Sonst hat sich nichts geändert. Konten, Designs, Plugins,
Verlauf und alle anderen Einstellungen bleiben, wie sie sind.
```

## Français

```
v1.43.1.0

Une réinitialisation pour l'erreur 403 de Roblox à la connexion

• Nouveau : le client de Roblox refuse parfois lui-même la
  connexion pour tous les comptes d'un PC (erreur 403). RoRoRo
  le dit désormais en haut de sa fenêtre, et un bouton
  réinitialise la connexion enregistrée de Roblox puis relance.
  Les jeux que vous avez ouverts restent ouverts.
• Nouveau : un réglage, désactivé tant que vous ne l'activez
  pas, lance cette réinitialisation tout seul quand aucun jeu
  n'est ouvert.
• Nouveau : quand RoRoRo est derrière une autre fenêtre, une
  notification près de la zone de notification indique où se
  trouve le bouton.

Quittez RoRoRo avant de mettre à jour depuis le Store : clic
droit sur l'icône de la zone de notification, puis « Quitter ».
Une mise à jour qui arrive pendant que RoRoRo tourne peut
échouer à s'installer.

Rien d'autre n'a changé. Comptes, thèmes, plugins, historique et
tous les autres réglages sont conservés tels quels.
```

## Русский

```
v1.43.1.0

Сброс при ошибке 403 Roblox при входе

• Новое: иногда клиент Roblox сам отклоняет вход для всех
  аккаунтов на ПК (ошибка 403). Теперь RoRoRo сообщает об этом
  вверху своего окна, а одна кнопка сбрасывает сохранённый вход
  Roblox и запускает снова. Открытые игры остаются открытыми.
• Новое: настройка, выключенная, пока вы её не включите,
  выполняет этот сброс сама, когда нет открытых игр.
• Новое: когда RoRoRo находится за другим окном, уведомление у
  трея подсказывает, где кнопка.

Выйдите из RoRoRo перед обновлением из Store: щёлкните правой
кнопкой по значку в трее и выберите «Выйти». Обновление,
пришедшее при работающем RoRoRo, может не установиться.

Больше ничего не изменилось. Аккаунты, темы, плагины, история и
все остальные настройки остаются как были.
```

## Português (Brasil)

```
v1.43.1.0

Uma redefinição para o erro 403 do Roblox no login

• Novo: às vezes o próprio cliente do Roblox recusa o login de
  todas as contas em um PC (erro 403). Agora o RoRoRo avisa no
  alto da janela, e um botão redefine o login salvo do Roblox e
  inicia de novo. Os jogos que você tem abertos continuam
  abertos.
• Novo: uma configuração, desligada até você ligar, faz essa
  redefinição sozinha quando nenhum jogo está aberto.
• Novo: quando o RoRoRo está atrás de outra janela, uma
  notificação perto da bandeja mostra onde fica o botão.

Saia do RoRoRo antes de atualizar pela Store: clique com o
botão direito no ícone da bandeja e escolha “Sair”. Uma
atualização que chega com o RoRoRo aberto pode falhar ao
instalar.

Nada mais mudou. Contas, temas, plugins, histórico e todas as
outras configurações continuam como estavam.
```

## Polski

```
v1.43.1.0

Reset przy błędzie 403 Roblox podczas logowania

• Nowość: klient Roblox czasem sam odrzuca logowanie każdego
  konta na komputerze (błąd 403). RoRoRo mówi o tym teraz u góry
  swojego okna, a jeden przycisk resetuje zapisane logowanie
  Roblox i uruchamia ponownie. Otwarte gry zostają otwarte.
• Nowość: ustawienie, wyłączone, dopóki go nie włączysz,
  wykonuje ten reset samo, gdy żadna gra nie jest otwarta.
• Nowość: gdy RoRoRo jest za innym oknem, powiadomienie przy
  zasobniku pokazuje, gdzie jest przycisk.

Zakończ RoRoRo przed aktualizacją ze Store: kliknij prawym
przyciskiem ikonę w zasobniku i wybierz „Zakończ”. Aktualizacja,
która nadejdzie przy uruchomionym RoRoRo, może się nie
zainstalować.

Nic więcej się nie zmieniło. Konta, motywy, pluginy, historia i
wszystkie inne ustawienia zostają bez zmian.
```

## Español

```
v1.43.1.0

Restablecimiento para el error 403 de Roblox al iniciar sesión

• Nuevo: a veces el propio cliente de Roblox rechaza el inicio
  de sesión de todas las cuentas de un PC (error 403). Ahora
  RoRoRo lo dice en la parte superior de su ventana, y un botón
  restablece el inicio de sesión guardado de Roblox y vuelve a
  iniciar. Los juegos que tienes abiertos siguen abiertos.
• Nuevo: un ajuste, desactivado hasta que lo actives, hace ese
  restablecimiento por sí solo cuando no hay ningún juego
  abierto.
• Nuevo: cuando RoRoRo está detrás de otra ventana, una
  notificación junto a la bandeja indica dónde está el botón.

Sal de RoRoRo antes de actualizar desde la Store: haz clic
derecho en el icono de la bandeja y elige «Salir». Una
actualización que llega con RoRoRo abierto puede fallar al
instalarse.

Nada más cambió. Cuentas, temas, plugins, historial y todos los
demás ajustes se mantienen intactos.
```

## Türkçe

```
v1.43.1.0

Girişte Roblox'un 403 hatası için sıfırlama

• Yeni: Roblox'un kendi istemcisi bazen bir bilgisayardaki tüm
  hesaplar için girişi reddediyor (403 hatası). RoRoRo artık
  bunu penceresinin üstünde söylüyor ve tek bir düğme Roblox'un
  kayıtlı girişini sıfırlayıp yeniden başlatıyor. Açık oyunların
  açık kalıyor.
• Yeni: sen açana kadar kapalı olan bir ayar, hiçbir oyun açık
  değilken bu sıfırlamayı kendiliğinden yapıyor.
• Yeni: RoRoRo başka bir pencerenin arkasındayken, tepsinin
  yanındaki bir bildirim düğmenin nerede olduğunu söylüyor.

Store'dan güncellemeden önce RoRoRo'dan çık: tepsi simgesine
sağ tıkla ve Çıkış'ı seç. RoRoRo çalışırken gelen bir güncelleme
yüklenemeyebilir.

Başka bir şey değişmedi. Hesaplar, temalar, eklentiler, geçmiş
ve diğer tüm ayarlar olduğu gibi kalır.
```

## Bahasa Indonesia

```
v1.43.1.0

Reset untuk Error 403 Roblox saat login

• Baru: klien Roblox sendiri kadang menolak login untuk semua
  akun di sebuah PC (Error 403). RoRoRo sekarang
  memberitahukannya di bagian atas jendelanya, dan satu tombol
  mereset login tersimpan milik Roblox lalu meluncurkan lagi.
  Game yang sedang kamu buka tetap terbuka.
• Baru: sebuah pengaturan, mati sampai kamu menyalakannya,
  menjalankan reset itu sendiri saat tidak ada game yang
  terbuka.
• Baru: saat RoRoRo berada di belakang jendela lain, sebuah
  notifikasi di dekat baki sistem menunjukkan letak tombolnya.

Keluar dari RoRoRo sebelum memperbarui dari Store: klik kanan
ikon baki sistem dan pilih Keluar. Pembaruan yang masuk saat
RoRoRo sedang berjalan bisa gagal terinstal.

Tidak ada yang lain berubah. Akun, tema, plugin, riwayat, dan
semua pengaturan lain tetap seperti semula.
```
