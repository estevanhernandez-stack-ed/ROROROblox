# What's new in this version — v1.44.0.0

> The listing console reads the fenced blocks below (`apps/rororo-live`, `ref` pointed at the commit
> that carries this file and `reviewer-letter-1.44.0.0.md`): the English block for the en listing, and
> each translated block for its own language listing.
>
> **PREPARED 2026-12-11 on `spec/now1-say-why-not-landed`, NOT SHIPPED.** Drafted from `git diff
> v1.43.1.0..HEAD` (Roadmap Now 1) and the 2026-12-11 entry in `docs/decisions.md`. The owner
> pre-approved the drafted copy for this release on 2026-12-11 and asked for the Store submission to
> be left unpublished after certification, in case the privacy page needs a change; he has not read
> these blocks. The translations are hand-written from the English block; the listing verifier's
> result is recorded in `submission-packet-1.44.0.0.md`. Nobody who speaks these languages natively
> has read them.
>
> **Written for someone on the v1.43.1 Store install.** One version's delta, four bullets: the row
> says a human check is waiting and where it clears; a disconnect shows Roblox's code; the alert
> says why and goes out at the check; nothing automatic launches the account meanwhile.
>
> **What the bullets do not say.** They do not say RoRoRo passes, clears or avoids the check: it
> does none of those, and the last paragraph says the check is the person's to pass. They do not
> say the phone always clears it (the help page records nights when it did not). They do not name
> the follow-mark offer, the History wording or the badge: those are in the release notes. They do
> not say it has been seen on a real check: it has not (release notes, known issues).
>
> **"Human check" is each language's shipped term** (`Shell_Health_HumanCheck`): Bot-Prüfung,
> vérification humaine, проверка на робота, verificação humana, weryfikacja człowieka, verificación
> humana, insan doğrulaması, verifikasi manusia. "Where it clears" uses the words of
> `Shell_Landing_ClearOnPhone` in each language.
>
> **No UI label is quoted in a translation.** English names the Launch button; the eight
> translations say it with a verb ("your own click to launch it"), so the listing verifier's rule 3
> has nothing to flag in the new bullets. The quit paragraph is 1.43's and still quotes the tray's
> Quit label in each language, as published.
>
> Register follows each existing sheet: **vous** in French, **вы** in Russian, **du** in German,
> informal elsewhere. Product nouns stay English and undeclined: RoRoRo, Roblox, Microsoft Store.
> The quit and nothing-else paragraphs are v1.43's, unchanged in every language, copied by script.

---

## English

```
v1.44.0.0

RoRoRo now says why an account did not land

• New: when Roblox stops an account at its human check, the
  account's row says so while the window is still open, and
  says where to clear it: the Roblox app on your phone.
• New: when Roblox disconnects an account, the row shows
  Roblox's own code and says if a human check went unanswered
  first. History keeps it.
• New: the alert for an account that dropped out now says
  why, and it goes out when the check appears, not when the
  window finally closes.
• New: while an account is stopped at a check, RoRoRo does
  not launch it by itself: not the automatic rejoin, not a
  launch of all accounts, not a plugin. Your own click on
  Launch still goes through.

RoRoRo reads this from Roblox's own log file on your PC and
sends nothing new anywhere. It never presses or types in the
Roblox window. The check is yours to pass.

Quit RoRoRo before updating from the Store: right-click the tray
icon and choose Quit. An update that lands while RoRoRo is
running can fail to install.

Nothing else moved. Accounts, themes, plugins, history and every
other setting carry over untouched.
```

## Deutsch

```
v1.44.0.0

RoRoRo sagt jetzt, warum ein Konto nicht angekommen ist

• Neu: Hält Roblox ein Konto an seiner Bot-Prüfung an, steht
  das in der Zeile des Kontos, solange das Fenster noch offen
  ist, und auch, wo du sie löst: in der Roblox-App auf deinem
  Handy.
• Neu: Trennt Roblox ein Konto, zeigt die Zeile den Code von
  Roblox und sagt, ob vorher eine Bot-Prüfung unbeantwortet
  blieb. Der Verlauf behält das.
• Neu: Die Benachrichtigung für ein Konto, das rausgeflogen
  ist, nennt jetzt den Grund und kommt, sobald die Prüfung
  erscheint, nicht erst, wenn das Fenster zugeht.
• Neu: Solange ein Konto an einer Prüfung hängt, startet
  RoRoRo es nicht von selbst: nicht der automatische
  Wiedereinstieg, nicht der Start aller Konten, kein Plugin.
  Dein eigener Klick zum Starten geht weiter durch.

RoRoRo liest das aus der Logdatei von Roblox auf deinem PC und
sendet nichts Neues irgendwohin. Es drückt und tippt nie im
Roblox-Fenster. Die Prüfung löst du selbst.

Beende RoRoRo, bevor du aus dem Store aktualisierst: Rechtsklick
auf das Symbol im Infobereich, dann „Beenden“. Ein Update, das
bei laufendem RoRoRo eintrifft, kann sich nicht installieren.

Sonst hat sich nichts geändert. Konten, Designs, Plugins,
Verlauf und alle anderen Einstellungen bleiben, wie sie sind.
```

## Français

```
v1.44.0.0

RoRoRo dit maintenant pourquoi un compte n'est pas arrivé

• Nouveau : quand Roblox arrête un compte à sa vérification
  humaine, la ligne du compte le dit tant que la fenêtre est
  encore ouverte, et dit où la passer : dans l'application
  Roblox sur votre téléphone.
• Nouveau : quand Roblox déconnecte un compte, la ligne
  affiche le code de Roblox et dit si une vérification
  humaine est restée sans réponse avant. L'historique le
  garde.
• Nouveau : l'alerte pour un compte qui a décroché dit
  désormais pourquoi, et elle part quand la vérification
  apparaît, pas quand la fenêtre finit par se fermer.
• Nouveau : tant qu'un compte est arrêté à une vérification,
  RoRoRo ne le lance pas tout seul : ni la reconnexion
  automatique, ni le lancement de tous les comptes, ni un
  plugin. Votre propre clic pour le lancer passe toujours.

RoRoRo lit cela dans le fichier journal de Roblox sur votre
PC et n'envoie rien de nouveau nulle part. Il n'appuie ni ne
tape jamais dans la fenêtre Roblox. La vérification, c'est à
vous de la passer.

Quittez RoRoRo avant de mettre à jour depuis le Store : clic
droit sur l'icône de la zone de notification, puis « Quitter ».
Une mise à jour qui arrive pendant que RoRoRo tourne peut
échouer à s'installer.

Rien d'autre n'a changé. Comptes, thèmes, plugins, historique et
tous les autres réglages sont conservés tels quels.
```

## Русский

```
v1.44.0.0

Теперь RoRoRo говорит, почему аккаунт не попал в игру

• Новое: когда Roblox останавливает аккаунт на проверке на
  робота, строка аккаунта сообщает об этом, пока окно ещё
  открыто, и подсказывает, где её пройти: в приложении
  Roblox на телефоне.
• Новое: когда Roblox отключает аккаунт, строка показывает
  код Roblox и сообщает, осталась ли перед этим проверка на
  робота без ответа. Это сохраняется в истории.
• Новое: оповещение об аккаунте, который вылетел, теперь
  называет причину и приходит, когда появляется проверка,
  а не когда окно наконец закрывается.
• Новое: пока аккаунт остановлен на проверке, RoRoRo не
  запускает его сам: ни автоматическое возвращение, ни
  запуск всех аккаунтов, ни плагин. Ваш собственный запуск
  по щелчку по-прежнему проходит.

RoRoRo читает это из файла журнала Roblox на вашем ПК и
ничего нового никуда не отправляет. Он никогда не нажимает
и не печатает в окне Roblox. Проверку проходите вы сами.

Выйдите из RoRoRo перед обновлением из Store: щёлкните правой
кнопкой по значку в трее и выберите «Выйти». Обновление,
пришедшее при работающем RoRoRo, может не установиться.

Больше ничего не изменилось. Аккаунты, темы, плагины, история и
все остальные настройки остаются как были.
```

## Português (Brasil)

```
v1.44.0.0

O RoRoRo agora diz por que uma conta não entrou

• Novo: quando o Roblox para uma conta na verificação
  humana, a linha da conta avisa enquanto a janela ainda
  está aberta e diz onde resolver: no app do Roblox no seu
  celular.
• Novo: quando o Roblox desconecta uma conta, a linha mostra
  o código do próprio Roblox e diz se antes uma verificação
  humana ficou sem resposta. O histórico guarda isso.
• Novo: o alerta de uma conta que caiu agora diz o motivo e
  sai quando a verificação aparece, não quando a janela
  finalmente fecha.
• Novo: enquanto uma conta está parada em uma verificação,
  o RoRoRo não a inicia sozinho: nem a reentrada automática,
  nem o início de todas as contas, nem um plugin. O seu
  próprio clique para iniciar continua valendo.

O RoRoRo lê isso no arquivo de log do próprio Roblox no seu
PC e não envia nada novo para lugar nenhum. Ele nunca
pressiona nem digita na janela do Roblox. A verificação é
você quem resolve.

Saia do RoRoRo antes de atualizar pela Store: clique com o
botão direito no ícone da bandeja e escolha “Sair”. Uma
atualização que chega com o RoRoRo aberto pode falhar ao
instalar.

Nada mais mudou. Contas, temas, plugins, histórico e todas as
outras configurações continuam como estavam.
```

## Polski

```
v1.44.0.0

RoRoRo mówi teraz, dlaczego konto nie weszło do gry

• Nowość: gdy Roblox zatrzyma konto na weryfikacji
  człowieka, wiersz konta mówi o tym, póki okno jest jeszcze
  otwarte, i podpowiada, gdzie ją przejść: w aplikacji
  Roblox na telefonie.
• Nowość: gdy Roblox rozłączy konto, wiersz pokazuje kod
  Roblox i mówi, czy wcześniej weryfikacja człowieka
  pozostała bez odpowiedzi. Historia to zachowuje.
• Nowość: alert o koncie, które wypadło z gry, podaje teraz
  powód i przychodzi, gdy pojawia się weryfikacja, a nie
  dopiero gdy okno się zamknie.
• Nowość: dopóki konto stoi na weryfikacji, RoRoRo nie
  uruchamia go samo: ani automatyczny powrót, ani
  uruchomienie wszystkich kont, ani plugin. Twoje własne
  kliknięcie, by je uruchomić, nadal działa.

RoRoRo odczytuje to z pliku dziennika Roblox na twoim
komputerze i niczego nowego nigdzie nie wysyła. Nigdy nie
naciska ani nie pisze w oknie Roblox. Weryfikację
przechodzisz ty.

Zakończ RoRoRo przed aktualizacją ze Store: kliknij prawym
przyciskiem ikonę w zasobniku i wybierz „Zakończ”. Aktualizacja,
która nadejdzie przy uruchomionym RoRoRo, może się nie
zainstalować.

Nic więcej się nie zmieniło. Konta, motywy, pluginy, historia i
wszystkie inne ustawienia zostają bez zmian.
```

## Español

```
v1.44.0.0

RoRoRo ahora dice por qué una cuenta no entró

• Nuevo: cuando Roblox detiene una cuenta en su verificación
  humana, la fila de la cuenta lo dice mientras la ventana
  sigue abierta, y dice dónde resolverla: en la app de
  Roblox en tu teléfono.
• Nuevo: cuando Roblox desconecta una cuenta, la fila
  muestra el código del propio Roblox y dice si antes una
  verificación humana quedó sin responder. El historial lo
  conserva.
• Nuevo: la alerta de una cuenta que se cayó ahora dice el
  motivo y sale cuando aparece la verificación, no cuando la
  ventana por fin se cierra.
• Nuevo: mientras una cuenta está detenida en una
  verificación, RoRoRo no la inicia por su cuenta: ni la
  reentrada automática, ni el inicio de todas las cuentas,
  ni un plugin. Tu propio clic para iniciarla sigue
  funcionando.

RoRoRo lee esto del archivo de registro del propio Roblox en
tu PC y no envía nada nuevo a ningún sitio. Nunca pulsa ni
escribe en la ventana de Roblox. La verificación la resuelves
tú.

Sal de RoRoRo antes de actualizar desde la Store: haz clic
derecho en el icono de la bandeja y elige «Salir». Una
actualización que llega con RoRoRo abierto puede fallar al
instalarse.

Nada más cambió. Cuentas, temas, plugins, historial y todos los
demás ajustes se mantienen intactos.
```

## Türkçe

```
v1.44.0.0

RoRoRo artık bir hesabın neden oyuna giremediğini söylüyor

• Yeni: Roblox bir hesabı insan doğrulamasında durdurduğunda,
  hesabın satırı pencere hâlâ açıkken bunu söylüyor ve
  nereden tamamlayacağını gösteriyor: telefonundaki Roblox
  uygulamasından.
• Yeni: Roblox bir hesabın bağlantısını kestiğinde, satır
  Roblox'un kendi kodunu gösteriyor ve öncesinde bir insan
  doğrulamasının yanıtsız kalıp kalmadığını söylüyor. Geçmiş
  bunu saklıyor.
• Yeni: oyundan düşen bir hesabın uyarısı artık nedenini
  söylüyor ve pencere sonunda kapandığında değil, doğrulama
  göründüğünde geliyor.
• Yeni: bir hesap doğrulamada dururken RoRoRo onu
  kendiliğinden başlatmıyor: otomatik yeniden katılma da,
  tüm hesapların başlatılması da, bir eklenti de. Senin
  kendi tıklamanla başlatman yine geçerli.

RoRoRo bunu bilgisayarındaki Roblox'un kendi günlük
dosyasından okuyor ve hiçbir yere yeni bir şey göndermiyor.
Roblox penceresinde asla basmıyor veya yazmıyor. Doğrulamayı
sen geçersin.

Store'dan güncellemeden önce RoRoRo'dan çık: tepsi simgesine
sağ tıkla ve Çıkış'ı seç. RoRoRo çalışırken gelen bir güncelleme
yüklenemeyebilir.

Başka bir şey değişmedi. Hesaplar, temalar, eklentiler, geçmiş
ve diğer tüm ayarlar olduğu gibi kalır.
```

## Bahasa Indonesia

```
v1.44.0.0

RoRoRo sekarang memberi tahu kenapa sebuah akun tidak masuk

• Baru: saat Roblox menghentikan sebuah akun di verifikasi
  manusia, baris akun itu memberitahukannya selagi jendela
  masih terbuka, dan menunjukkan tempat menyelesaikannya:
  di aplikasi Roblox di ponselmu.
• Baru: saat Roblox memutus koneksi sebuah akun, barisnya
  menampilkan kode dari Roblox sendiri dan memberi tahu
  apakah sebelumnya ada verifikasi manusia yang tidak
  dijawab. Riwayat menyimpannya.
• Baru: peringatan untuk akun yang terputus sekarang
  menyebutkan sebabnya, dan dikirim saat verifikasi muncul,
  bukan saat jendela akhirnya tertutup.
• Baru: selama sebuah akun terhenti di verifikasi, RoRoRo
  tidak meluncurkannya sendiri: tidak lewat gabung ulang
  otomatis, tidak lewat peluncuran semua akun, tidak lewat
  plugin. Klikmu sendiri untuk meluncurkannya tetap jalan.

RoRoRo membaca ini dari file log milik Roblox di PC-mu dan
tidak mengirim hal baru ke mana pun. RoRoRo tidak pernah
menekan atau mengetik di jendela Roblox. Verifikasinya kamu
sendiri yang menyelesaikan.

Keluar dari RoRoRo sebelum memperbarui dari Store: klik kanan
ikon baki sistem dan pilih Keluar. Pembaruan yang masuk saat
RoRoRo sedang berjalan bisa gagal terinstal.

Tidak ada yang lain berubah. Akun, tema, plugin, riwayat, dan
semua pengaturan lain tetap seperti semula.
```
