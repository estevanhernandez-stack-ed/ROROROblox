# What's new in this version — v1.46.0.0

> The listing console reads the fenced blocks below (`apps/rororo-live`, `ref` pointed at the commit
> that carries this file and `reviewer-letter-1.46.0.0.md`): the English block for the en listing, and
> each translated block for its own language listing.
>
> **PREPARED 2026-12-18 on `release/1.46.0.0`, NOT SHIPPED.** Drafted from `git diff
> v1.45.0.0..HEAD` and the decisions of 2026-12-18. The owner asked for the release through the Store
> submission on 2026-12-18 ("go through store submission"); he has not read these blocks, and the Store
> commit waits for his word. The translations are hand-written from the English block; the listing
> verifier's result is recorded in `submission-packet-1.46.0.0.md`. Nobody who speaks these languages
> natively has read them.
>
> **Written for someone on the v1.45 Store install.** One version's delta, five bullets: the desktop
> default for drop and check alerts, the pasted-link consent order, the private-server rule, the log
> copy, and the save retry. Left out as too small for the Store page: the `?`/`#` link refusal, the
> plugin contract's three calls, the Store update log line, the Follow badge colour and the support
> bundle redactor. The release notes carry them.
>
> **No UI label is quoted.** "Human check" is each culture's shipped `Shell_Health_HumanCheck` word;
> "Settings" is each culture's `MainWindow_Settings`. The log-copy bullet says nothing is sent, which
> is true: the copy stays in RoRoRo's folder and is not in the support bundle.
>
> Register follows each existing sheet: **vous** in French, **вы** in Russian, **du** in German,
> informal elsewhere. Product nouns stay English and undeclined: RoRoRo, Roblox, Microsoft Store.
> The quit and nothing-else paragraphs are v1.45's, unchanged in every language, copied by script.

---

## English

```
v1.46.0.0

Drop and check alerts now reach your desktop

• New: when an account drops out of a game or stops at a human
  check, RoRoRo shows a desktop notification, even if you
  never set up alerts. Change it or turn it off in Settings.
• Changed: pasting a plugin's link shows the consent sheet
  before anything downloads.
• Changed: a refused private-server join counts as a human
  check only when Roblox marks it as one.
• New: when Roblox refuses a join in a way RoRoRo does not
  know yet, RoRoRo keeps a short copy of that part of Roblox's
  log on your PC, with sign-in values removed. Nothing is sent
  anywhere.
• Fixed: a save could fail when another program held the file.
  RoRoRo now tries again.

Quit RoRoRo before updating from the Store: right-click the tray
icon and choose Quit. An update that lands while RoRoRo is
running can fail to install.

Nothing else moved. Accounts, themes, plugins, history and every
other setting carry over untouched.
```

## Deutsch

```
v1.46.0.0

Abbruch- und Bot-Prüfungs-Hinweise erreichen jetzt deinen Desktop

• Neu: Fliegt ein Konto aus einem Spiel oder bleibt es an
  einer Bot-Prüfung hängen, zeigt RoRoRo eine
  Desktop-Benachrichtigung, auch wenn du nie
  Benachrichtigungen eingerichtet hast. Ändern oder
  ausschalten kannst du das in den Einstellungen.
• Geändert: Fügst du den Link eines Plugins ein, erscheint das
  Zustimmungsfenster, bevor etwas heruntergeladen wird.
• Geändert: Ein abgelehnter Beitritt zu einem privaten Server
  zählt nur dann als Bot-Prüfung, wenn Roblox ihn so
  kennzeichnet.
• Neu: Lehnt Roblox einen Beitritt auf eine Art ab, die RoRoRo
  noch nicht kennt, behält RoRoRo eine kurze Kopie dieses
  Teils des Roblox-Protokolls auf deinem PC, ohne
  Anmeldedaten. Nichts wird irgendwohin gesendet.
• Behoben: Ein Speichern konnte fehlschlagen, wenn ein anderes
  Programm die Datei geöffnet hatte. RoRoRo versucht es jetzt
  erneut.

Beende RoRoRo, bevor du aus dem Store aktualisierst: Rechtsklick
auf das Symbol im Infobereich, dann „Beenden“. Ein Update, das
bei laufendem RoRoRo eintrifft, kann sich nicht installieren.

Sonst hat sich nichts geändert. Konten, Designs, Plugins,
Verlauf und alle anderen Einstellungen bleiben, wie sie sind.
```

## Français

```
v1.46.0.0

Les alertes de déconnexion et de vérification arrivent sur votre bureau

• Nouveau : quand un compte est éjecté d'un jeu ou bloqué par
  une vérification humaine, RoRoRo affiche une notification
  sur le bureau, même si vous n'avez jamais configuré
  d'alertes. Modifiez-la ou désactivez-la dans les Paramètres.
• Modifié : coller le lien d'un plugin affiche la fenêtre
  d'accord avant tout téléchargement.
• Modifié : un refus d'accès à un serveur privé ne compte
  comme une vérification humaine que si Roblox l'indique comme
  tel.
• Nouveau : quand Roblox refuse une connexion d'une façon que
  RoRoRo ne connaît pas encore, RoRoRo garde sur votre PC une
  courte copie de ce passage du journal de Roblox, sans les
  données de connexion. Rien n'est envoyé nulle part.
• Corrigé : un enregistrement pouvait échouer quand un autre
  programme tenait le fichier ouvert. RoRoRo réessaie
  maintenant.

Quittez RoRoRo avant de mettre à jour depuis le Store : clic
droit sur l'icône de la zone de notification, puis « Quitter ».
Une mise à jour qui arrive pendant que RoRoRo tourne peut
échouer à s'installer.

Rien d'autre n'a changé. Comptes, thèmes, plugins, historique et
tous les autres réglages sont conservés tels quels.
```

## Русский

```
v1.46.0.0

Оповещения о вылете и проверке теперь приходят на рабочий стол

• Новое: когда аккаунт вылетает из игры или останавливается на
  проверке на робота, RoRoRo показывает уведомление на рабочем
  столе, даже если вы не настраивали оповещения. Изменить или
  отключить это можно в настройках.
• Изменено: если вставить ссылку на плагин, окно согласия
  появляется до любой загрузки.
• Изменено: отказ во входе на приватный сервер считается
  проверкой на робота, только если Roblox помечает его так.
• Новое: когда Roblox отказывает во входе так, как RoRoRo ещё
  не знает, RoRoRo сохраняет на вашем ПК короткую копию этой
  части журнала Roblox без данных входа. Ничего никуда не
  отправляется.
• Исправлено: сохранение могло не пройти, если файл был открыт
  другой программой. Теперь RoRoRo пробует снова.

Выйдите из RoRoRo перед обновлением из Store: щёлкните правой
кнопкой по значку в трее и выберите «Выйти». Обновление,
пришедшее при работающем RoRoRo, может не установиться.

Больше ничего не изменилось. Аккаунты, темы, плагины, история и
все остальные настройки остаются как были.
```

## Português (Brasil)

```
v1.46.0.0

Alertas de queda e de verificação agora chegam à sua área de trabalho

• Novo: quando uma conta cai de um jogo ou para numa
  verificação humana, o RoRoRo mostra uma notificação na área
  de trabalho, mesmo que você nunca tenha configurado alertas.
  Mude ou desligue isso nas Configurações.
• Mudou: colar o link de um plugin mostra a tela de
  consentimento antes de qualquer download.
• Mudou: uma entrada recusada num servidor privado só conta
  como verificação humana quando o Roblox a marca assim.
• Novo: quando o Roblox recusa uma entrada de um jeito que o
  RoRoRo ainda não conhece, o RoRoRo guarda no seu PC uma
  cópia curta desse trecho do log do Roblox, sem os dados de
  login. Nada é enviado para lugar nenhum.
• Corrigido: salvar podia falhar quando outro programa estava
  com o arquivo aberto. Agora o RoRoRo tenta de novo.

Saia do RoRoRo antes de atualizar pela Store: clique com o
botão direito no ícone da bandeja e escolha “Sair”. Uma
atualização que chega com o RoRoRo aberto pode falhar ao
instalar.

Nada mais mudou. Contas, temas, plugins, histórico e todas as
outras configurações continuam como estavam.
```

## Polski

```
v1.46.0.0

Alerty o wyrzuceniu i weryfikacji trafiają teraz na pulpit

• Nowość: gdy konto wypadnie z gry albo zatrzyma się na
  weryfikacji człowieka, RoRoRo pokazuje powiadomienie na
  pulpicie, nawet jeśli nigdy nie ustawiałeś alertów. Zmienisz
  to lub wyłączysz w Ustawieniach.
• Zmiana: po wklejeniu linku do pluginu okno zgody pojawia się
  przed jakimkolwiek pobieraniem.
• Zmiana: odrzucone wejście na serwer prywatny liczy się jako
  weryfikacja człowieka tylko wtedy, gdy Roblox tak je
  oznaczy.
• Nowość: gdy Roblox odrzuci wejście w sposób, którego RoRoRo
  jeszcze nie zna, RoRoRo zachowuje na twoim PC krótką kopię
  tego fragmentu dziennika Robloxa, bez danych logowania. Nic
  nie jest nigdzie wysyłane.
• Poprawka: zapis mógł się nie udać, gdy inny program trzymał
  otwarty plik. RoRoRo próbuje teraz ponownie.

Zakończ RoRoRo przed aktualizacją ze Store: kliknij prawym
przyciskiem ikonę w zasobniku i wybierz „Zakończ”. Aktualizacja,
która nadejdzie przy uruchomionym RoRoRo, może się nie
zainstalować.

Nic więcej się nie zmieniło. Konta, motywy, pluginy, historia i
wszystkie inne ustawienia zostają bez zmian.
```

## Español

```
v1.46.0.0

Los avisos de caída y de verificación ahora llegan a tu escritorio

• Nuevo: cuando una cuenta se cae de un juego o se queda en
  una verificación humana, RoRoRo muestra una notificación en
  el escritorio, aunque nunca hayas configurado alertas.
  Cámbialo o desactívalo en Configuración.
• Cambio: al pegar el enlace de un plugin aparece la ventana
  de consentimiento antes de que se descargue nada.
• Cambio: un acceso rechazado a un servidor privado solo
  cuenta como verificación humana cuando Roblox lo marca así.
• Nuevo: cuando Roblox rechaza un acceso de una forma que
  RoRoRo aún no conoce, RoRoRo guarda en tu PC una copia corta
  de esa parte del registro de Roblox, sin los datos de inicio
  de sesión. No se envía nada a ningún sitio.
• Corregido: guardar podía fallar cuando otro programa tenía
  el archivo abierto. Ahora RoRoRo lo vuelve a intentar.

Sal de RoRoRo antes de actualizar desde la Store: haz clic
derecho en el icono de la bandeja y elige «Salir». Una
actualización que llega con RoRoRo abierto puede fallar al
instalarse.

Nada más cambió. Cuentas, temas, plugins, historial y todos los
demás ajustes se mantienen intactos.
```

## Türkçe

```
v1.46.0.0

Düşme ve doğrulama uyarıları artık masaüstüne geliyor

• Yeni: bir hesap oyundan düştüğünde ya da bir insan
  doğrulamasında takıldığında, uyarıları hiç ayarlamamış olsan
  bile RoRoRo masaüstünde bir bildirim gösteriyor. Bunu
  Ayarlar'dan değiştirebilir ya da kapatabilirsin.
• Değişti: bir eklentinin bağlantısını yapıştırınca, herhangi
  bir şey indirilmeden önce onay ekranı açılıyor.
• Değişti: reddedilen bir özel sunucu girişi, yalnızca Roblox
  onu böyle işaretlediğinde insan doğrulaması sayılıyor.
• Yeni: Roblox bir girişi RoRoRo'nun henüz tanımadığı bir
  şekilde reddettiğinde, RoRoRo Roblox kaydının o kısmının
  kısa bir kopyasını giriş bilgileri çıkarılmış olarak
  bilgisayarında tutuyor. Hiçbir yere bir şey gönderilmiyor.
• Düzeltme: başka bir program dosyayı açık tutarken kaydetme
  başarısız olabiliyordu. RoRoRo artık yeniden deniyor.

Store'dan güncellemeden önce RoRoRo'dan çık: tepsi simgesine
sağ tıkla ve Çıkış'ı seç. RoRoRo çalışırken gelen bir güncelleme
yüklenemeyebilir.

Başka bir şey değişmedi. Hesaplar, temalar, eklentiler, geçmiş
ve diğer tüm ayarlar olduğu gibi kalır.
```

## Bahasa Indonesia

```
v1.46.0.0

Peringatan terputus dan verifikasi kini sampai ke desktopmu

• Baru: saat sebuah akun terlempar dari game atau tertahan di
  verifikasi manusia, RoRoRo menampilkan notifikasi desktop,
  meskipun kamu belum pernah mengatur peringatan. Ubah atau
  matikan di Pengaturan.
• Berubah: menempelkan tautan plugin menampilkan layar
  persetujuan sebelum ada yang diunduh.
• Berubah: masuk ke server privat yang ditolak baru dihitung
  sebagai verifikasi manusia jika Roblox menandainya begitu.
• Baru: saat Roblox menolak masuk dengan cara yang belum
  dikenal RoRoRo, RoRoRo menyimpan salinan singkat bagian log
  Roblox itu di PC-mu, tanpa data masuk. Tidak ada yang
  dikirim ke mana pun.
• Perbaikan: menyimpan bisa gagal saat program lain sedang
  membuka file itu. Sekarang RoRoRo mencoba lagi.

Keluar dari RoRoRo sebelum memperbarui dari Store: klik kanan
ikon baki sistem dan pilih Keluar. Pembaruan yang masuk saat
RoRoRo sedang berjalan bisa gagal terinstal.

Tidak ada yang lain berubah. Akun, tema, plugin, riwayat, dan
semua pengaturan lain tetap seperti semula.
```
