# What's new in this version — v1.43.0.0

> The listing console reads the fenced blocks below (`apps/rororo-live`, `ref` pointed at the commit
> that carries this file and `reviewer-letter-1.43.0.0.md`): the English block for the en listing, and
> each translated block for its own language listing.
>
> **PREPARED 2026-12-07 on `docs/v1.43-release`, NOT SHIPPED.** Drafted from `git diff
> v1.42.2.0..a2a1c88` and the 2026-12-06 and 2026-12-07 entries in `docs/decisions.md`. The
> translations are hand-written from the English block; the listing verifier's result is recorded in
> `submission-packet-1.43.0.0.md` section 7. Nobody who speaks these languages natively has read
> them: Turkish and Indonesian ship on the verifier alone, as the first six did (owner's ruling,
> 2026-12-06).
>
> **Written for someone on the v1.42.2 Store install.** One version's delta, four bullets: the two new
> languages, the wrong name on Roblox's human check, the Store update that left launches crashing,
> and the two History fixes found on the live Turkish page.
>
> **What the bullets do not say.** No account is named. "Helper" stands for Roblox's windowless tray
> client in every language, as since v1.42.0. "About four seconds" is the v1.42.2 measurement and now
> applies to every launch Roblox hands to its helper, the account's own relaunch included. The
> second bullet says "could": the wrong name was seen twice, on one account, on 2026-12-06. The third
> says "could": seen once, on 2026-12-06, and no launch was tried while RoRoRo's warning stood.
>
> **This is the first What's new with nine blocks.** Turkish and Indonesian join here. Their listings
> do not exist on the Store until this release's submission creates them.
>
> Register follows each existing sheet: **vous** in French, **вы** in Russian, **du** in German,
> informal elsewhere. Product nouns stay English and undeclined: RoRoRo, Roblox, Microsoft Store. The
> helper and launch words are v1.42.2's in every language. The quit and nothing-else paragraphs are
> v1.42.2's, unchanged in every language. History is named as each language's UI names it; no other
> UI label is quoted.

---

## English

```
v1.43.0.0

Turkish and Indonesian, and two launch fixes

• New: RoRoRo now speaks Turkish and Indonesian. The whole app,
  nine languages in all, following Windows or your pick.
• Fixed: when you relaunched an account after its own game
  closed, with another game still running, Roblox's human check
  could show another account's name. Every launch Roblox hands
  to its background helper now gets a fresh helper first. Those
  launches take about four seconds longer.
• Fixed: a Store update that arrived while games were running
  could leave new launches crashing until you closed those
  games. When RoRoRo restarts, it now keeps the helper Roblox
  is counting on.
• Fixed: in History, a row for a game you followed someone into
  reads in the language you picked, and a line no longer breaks
  in the middle of a duration.

Quit RoRoRo before updating from the Store: right-click the tray
icon and choose Quit. An update that lands while RoRoRo is
running can fail to install.

Nothing else moved. Accounts, themes, plugins, history and every
other setting carry over untouched.
```

## Deutsch

```
v1.43.0.0

Türkisch und Indonesisch, und zwei Korrekturen beim Start

• Neu: RoRoRo spricht jetzt Türkisch und Indonesisch. Die ganze
  App, insgesamt neun Sprachen, gemäß Windows oder deiner Wahl.
• Behoben: Hast du ein Konto neu gestartet, nachdem sein eigenes
  Spiel geschlossen war und ein anderes Spiel noch lief, konnte
  Roblox beim Nachweis, dass du ein Mensch bist, den Namen
  eines anderen Kontos zeigen. Jeder Start, den Roblox an
  seinen Helfer im Hintergrund übergibt, bekommt jetzt zuerst
  einen neuen Helfer. Diese Starts dauern etwa vier Sekunden
  länger.
• Behoben: Ein Store-Update, das bei laufenden Spielen eintraf,
  konnte neue Starts abstürzen lassen, bis du diese Spiele
  geschlossen hattest. Beim Neustart behält RoRoRo jetzt den
  Helfer, auf den Roblox sich verlässt.
• Behoben: Im Verlauf steht die Zeile eines Spiels, in das du
  jemandem gefolgt bist, in der gewählten Sprache, und eine
  Zeile bricht nicht mehr mitten in einer Dauer um.

Beende RoRoRo, bevor du aus dem Store aktualisierst: Rechtsklick
auf das Symbol im Infobereich, dann „Beenden“. Ein Update, das
bei laufendem RoRoRo eintrifft, kann sich nicht installieren.

Sonst hat sich nichts geändert. Konten, Designs, Plugins,
Verlauf und alle anderen Einstellungen bleiben, wie sie sind.
```

## Français

```
v1.43.0.0

Turc et indonésien, et deux corrections de lancement

• Nouveau : RoRoRo parle désormais turc et indonésien. Toute
  l'app, neuf langues en tout, selon Windows ou votre choix.
• Corrigé : quand vous relanciez un compte après la fermeture
  de son propre jeu, avec un autre jeu encore ouvert, Roblox
  pouvait vous demander de prouver que vous êtes humain sous le
  nom d'un autre compte. Chaque lancement que Roblox confie à
  son assistant en arrière-plan reçoit désormais d'abord un
  nouvel assistant. Ces lancements prennent environ quatre
  secondes de plus.
• Corrigé : une mise à jour du Store arrivée pendant que des
  jeux tournaient pouvait faire planter les nouveaux lancements
  jusqu'à la fermeture de ces jeux. Au redémarrage, RoRoRo
  conserve désormais l'assistant sur lequel Roblox compte.
• Corrigé : dans l'historique, la ligne d'un jeu où vous avez
  suivi quelqu'un s'affiche dans la langue choisie, et une
  ligne ne se coupe plus au milieu d'une durée.

Quittez RoRoRo avant de mettre à jour depuis le Store : clic
droit sur l'icône de la zone de notification, puis « Quitter ».
Une mise à jour qui arrive pendant que RoRoRo tourne peut
échouer à s'installer.

Rien d'autre n'a changé. Comptes, thèmes, plugins, historique et
tous les autres réglages sont conservés tels quels.
```

## Русский

```
v1.43.0.0

Турецкий и индонезийский, и два исправления запуска

• Новое: RoRoRo теперь говорит по-турецки и по-индонезийски.
  Всё приложение, всего девять языков, по языку Windows или по
  вашему выбору.
• Исправлено: если вы снова запускали аккаунт после закрытия
  его собственной игры, пока работала другая игра, Roblox мог
  попросить подтвердить, что вы человек, под именем другого
  аккаунта. Теперь каждый запуск, который Roblox передаёт
  своему помощнику в фоне, сначала получает нового помощника.
  Такие запуски занимают примерно на четыре секунды больше.
• Исправлено: обновление из Store, пришедшее при работающих
  играх, могло приводить к сбою новых запусков, пока вы не
  закрывали эти игры. Теперь при перезапуске RoRoRo сохраняет
  помощника, на которого рассчитывает Roblox.
• Исправлено: в истории строка игры, в которую вы зашли вслед
  за кем-то, показывается на выбранном языке, и строка больше
  не разрывается посреди длительности.

Выйдите из RoRoRo перед обновлением из Store: щёлкните правой
кнопкой по значку в трее и выберите «Выйти». Обновление,
пришедшее при работающем RoRoRo, может не установиться.

Больше ничего не изменилось. Аккаунты, темы, плагины, история и
все остальные настройки остаются как были.
```

## Português (Brasil)

```
v1.43.0.0

Turco e indonésio, e duas correções de início

• Novo: o RoRoRo agora fala turco e indonésio. O app inteiro,
  nove idiomas ao todo, seguindo o Windows ou sua escolha.
• Corrigido: quando você iniciava de novo uma conta depois que
  o próprio jogo dela fechava, com outro jogo ainda aberto, o
  Roblox podia pedir para provar que você é humano com o nome
  de outra conta. Agora todo início que o Roblox entrega ao
  ajudante em segundo plano recebe antes um ajudante novo.
  Esses inícios levam cerca de quatro segundos a mais.
• Corrigido: uma atualização da Store que chegava com jogos
  abertos podia fazer novos inícios falharem até você fechar
  esses jogos. Agora, ao reiniciar, o RoRoRo mantém o ajudante
  com que o Roblox conta.
• Corrigido: no histórico, a linha de um jogo em que você
  seguiu alguém aparece no idioma escolhido, e uma linha não
  quebra mais no meio de uma duração.

Saia do RoRoRo antes de atualizar pela Store: clique com o
botão direito no ícone da bandeja e escolha “Sair”. Uma
atualização que chega com o RoRoRo aberto pode falhar ao
instalar.

Nada mais mudou. Contas, temas, plugins, histórico e todas as
outras configurações continuam como estavam.
```

## Polski

```
v1.43.0.0

Turecki i indonezyjski oraz dwie poprawki uruchamiania

• Nowość: RoRoRo mówi teraz po turecku i po indonezyjsku. Cała
  aplikacja, łącznie dziewięć języków, zgodnie z Windows albo
  twoim wyborem.
• Naprawiono: gdy ponownie uruchamiano konto po zamknięciu jego
  własnej gry, a inna gra nadal działała, Roblox mógł poprosić
  o potwierdzenie, że jesteś człowiekiem, pod nazwą innego
  konta. Każde uruchomienie, które Roblox przekazuje swojemu
  pomocnikowi w tle, dostaje teraz najpierw nowego pomocnika.
  Takie uruchomienia trwają około czterech sekund dłużej.
• Naprawiono: aktualizacja ze Store, która nadeszła przy
  działających grach, mogła powodować awarie nowych uruchomień
  aż do zamknięcia tych gier. Przy ponownym starcie RoRoRo
  zachowuje teraz pomocnika, na którego liczy Roblox.
• Naprawiono: w historii wiersz gry, do której dołączono za
  kimś, wyświetla się w wybranym języku, a wiersz nie łamie
  się już w środku czasu trwania.

Zakończ RoRoRo przed aktualizacją ze Store: kliknij prawym
przyciskiem ikonę w zasobniku i wybierz „Zakończ”. Aktualizacja,
która nadejdzie przy uruchomionym RoRoRo, może się nie
zainstalować.

Nic więcej się nie zmieniło. Konta, motywy, pluginy, historia i
wszystkie inne ustawienia zostają bez zmian.
```

## Español

```
v1.43.0.0

Turco e indonesio, y dos correcciones de inicio

• Nuevo: RoRoRo ahora habla turco e indonesio. Toda la app,
  nueve idiomas en total, según Windows o tu elección.
• Corregido: cuando volvías a iniciar una cuenta después de que
  su propio juego se cerrara, con otro juego aún abierto,
  Roblox podía pedirte demostrar que eres humano con el nombre
  de otra cuenta. Ahora cada inicio que Roblox entrega a su
  ayudante en segundo plano recibe antes un ayudante nuevo.
  Esos inicios tardan unos cuatro segundos más.
• Corregido: una actualización de la Store que llegaba con
  juegos abiertos podía hacer que los nuevos inicios fallaran
  hasta que cerrabas esos juegos. Ahora, al reiniciarse, RoRoRo
  conserva el ayudante con el que cuenta Roblox.
• Corregido: en el historial, la fila de un juego al que
  seguiste a alguien aparece en el idioma elegido, y una línea
  ya no se corta en medio de una duración.

Sal de RoRoRo antes de actualizar desde la Store: haz clic
derecho en el icono de la bandeja y elige «Salir». Una
actualización que llega con RoRoRo abierto puede fallar al
instalarse.

Nada más cambió. Cuentas, temas, plugins, historial y todos los
demás ajustes se mantienen intactos.
```

## Türkçe

```
v1.43.0.0

Türkçe ve Endonezyaca, ve iki başlatma düzeltmesi

• Yeni: RoRoRo artık Türkçe ve Endonezyaca konuşuyor.
  Uygulamanın tamamı, toplam dokuz dil, Windows'u ya da senin
  seçimini izler.
• Düzeltildi: bir hesabı, kendi oyunu kapandıktan sonra ve
  başka bir oyun hâlâ açıkken yeniden başlattığında, Roblox
  insan olduğunu kanıtlamanı başka bir hesabın adıyla
  isteyebiliyordu. Roblox'un arka plandaki yardımcısına
  verdiği her başlatma artık önce yeni bir yardımcı alıyor. Bu
  başlatmalar yaklaşık dört saniye daha uzun sürüyor.
• Düzeltildi: oyunlar açıkken gelen bir Store güncellemesi, sen
  o oyunları kapatana kadar yeni başlatmaların çökmesine yol
  açabiliyordu. RoRoRo artık yeniden başlarken Roblox'un
  güvendiği yardımcıyı koruyor.
• Düzeltildi: geçmişte, birini izleyerek girdiğin bir oyunun
  satırı seçtiğin dilde görünüyor ve bir satır artık bir
  sürenin ortasından bölünmüyor.

Store'dan güncellemeden önce RoRoRo'dan çık: tepsi simgesine
sağ tıkla ve Çıkış'ı seç. RoRoRo çalışırken gelen bir güncelleme
yüklenemeyebilir.

Başka bir şey değişmedi. Hesaplar, temalar, eklentiler, geçmiş
ve diğer tüm ayarlar olduğu gibi kalır.
```

## Bahasa Indonesia

```
v1.43.0.0

Bahasa Turki dan Indonesia, dan dua perbaikan peluncuran

• Baru: RoRoRo sekarang berbahasa Turki dan Indonesia. Seluruh
  app, total sembilan bahasa, ikut Windows atau pilihanmu.
• Diperbaiki: saat kamu meluncurkan ulang sebuah akun setelah
  game-nya sendiri ditutup, sementara game lain masih berjalan,
  Roblox bisa meminta bukti bahwa kamu manusia dengan nama akun
  lain. Setiap peluncuran yang diserahkan Roblox ke helper di
  latar belakang sekarang mendapat helper baru lebih dulu.
  Peluncuran itu butuh sekitar empat detik lebih lama.
• Diperbaiki: pembaruan Store yang masuk saat game sedang
  berjalan bisa membuat peluncuran baru crash sampai kamu
  menutup game itu. Saat memulai ulang, RoRoRo sekarang
  mempertahankan helper yang diandalkan Roblox.
• Diperbaiki: di riwayat, baris untuk game yang kamu masuki
  dengan mengikuti seseorang tampil dalam bahasa yang kamu
  pilih, dan sebuah baris tidak lagi terpotong di tengah
  durasi.

Keluar dari RoRoRo sebelum memperbarui dari Store: klik kanan
ikon baki sistem dan pilih Keluar. Pembaruan yang masuk saat
RoRoRo sedang berjalan bisa gagal terinstal.

Tidak ada yang lain berubah. Akun, tema, plugin, riwayat, dan
semua pengaturan lain tetap seperti semula.
```
