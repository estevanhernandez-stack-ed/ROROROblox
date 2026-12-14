# What's new in this version — v1.45.0.0

> The listing console reads the fenced blocks below (`apps/rororo-live`, `ref` pointed at the commit
> that carries this file and `reviewer-letter-1.45.0.0.md`): the English block for the en listing, and
> each translated block for its own language listing.
>
> **PREPARED 2026-12-14 on `release/1.45.0.0`, NOT SHIPPED.** Drafted from `git diff
> v1.44.0.0..HEAD` and the approved 1.45 reviewer letter. The owner asked for the Store submission on
> 2026-12-14 ("Start the RoRoRo 1.45 Store submission. You have my explicit approval."); he has not
> read these blocks, and the Store commit waits for his word. The translations are hand-written from
> the English block; the listing verifier's result is recorded in `submission-packet-1.45.0.0.md`.
> Nobody who speaks these languages natively has read them.
>
> **Written for someone on the v1.44 Store install.** One version's delta, four bullets: the plugin
> update notice, a plugin's install request, the damaged-file set-aside, and the plugin that closes
> itself at start.
>
> **What the bullets do not say.** They do not name a plugin catalog or a place to find plugins: the
> Store build has none. They do not say the check sends anything about the user: it sends no account,
> cookie or identifier. They do not mention the Plugins-window read: the middle paragraph says
> "about once a day", the approved wording, and `docs/PRIVACY.md` names the extra read.
>
> **UI labels are each language's shipped string:** `MainWindow_PluginUpdate_one` is quoted in every
> block. The switch is described, not quoted ("A switch in Settings" in English, "a setting" in the
> translations).
>
> Register follows each existing sheet: **vous** in French, **вы** in Russian, **du** in German,
> informal elsewhere. Product nouns stay English and undeclined: RoRoRo, Roblox, Microsoft Store.
> The quit and nothing-else paragraphs are v1.44's, unchanged in every language, copied by script.

---

## English

```
v1.45.0.0

RoRoRo now tells you when a plugin has an update

• New: when a plugin you installed from a link has a newer
  version, a “Plugin update” button shows in the main window.
  The update asks for your consent first, like an install, and
  the old version stays if anything fails.
• New: a plugin you allowed to can ask RoRoRo to install
  another plugin. RoRoRo shows its own consent sheet, and
  nothing installs without your click.
• New: if RoRoRo cannot read all of one of its own files, it
  keeps the rows it could read and sets the file aside instead
  of saving over it.
• Fixed: a plugin that closes itself right after it starts is
  no longer shown as a crash.

The update check reads each plugin's manifest from the link
you installed it from, about once a day. A switch in Settings
turns it off.

Quit RoRoRo before updating from the Store: right-click the tray
icon and choose Quit. An update that lands while RoRoRo is
running can fail to install.

Nothing else moved. Accounts, themes, plugins, history and every
other setting carry over untouched.
```

## Deutsch

```
v1.45.0.0

RoRoRo sagt dir jetzt, wenn ein Plugin ein Update hat

• Neu: Hat ein Plugin, das du über einen Link installiert
  hast, eine neuere Version, erscheint im Hauptfenster die
  Schaltfläche „Plugin-Update“. Das Update fragt wie eine
  Installation zuerst nach deiner Zustimmung, und schlägt
  etwas fehl, bleibt die alte Version.
• Neu: Ein Plugin, dem du das erlaubt hast, kann RoRoRo
  bitten, ein anderes Plugin zu installieren. RoRoRo zeigt
  dafür sein eigenes Zustimmungsfenster, und ohne deinen Klick
  wird nichts installiert.
• Neu: Kann RoRoRo eine seiner eigenen Dateien nicht ganz
  lesen, behält es die Zeilen, die es lesen konnte, und legt
  die Datei beiseite, statt sie zu überschreiben.
• Behoben: Ein Plugin, das sich gleich nach dem Start selbst
  schließt, wird nicht mehr als Absturz angezeigt.

Die Prüfung liest etwa einmal am Tag das Manifest jedes
Plugins von dem Link, über den du es installiert hast. Eine
Einstellung schaltet sie aus.

Beende RoRoRo, bevor du aus dem Store aktualisierst: Rechtsklick
auf das Symbol im Infobereich, dann „Beenden“. Ein Update, das
bei laufendem RoRoRo eintrifft, kann sich nicht installieren.

Sonst hat sich nichts geändert. Konten, Designs, Plugins,
Verlauf und alle anderen Einstellungen bleiben, wie sie sind.
```

## Français

```
v1.45.0.0

RoRoRo vous signale maintenant la mise à jour d'un plugin

• Nouveau : quand un plugin installé depuis un lien a une
  version plus récente, un bouton « Mise à jour de plugin »
  apparaît dans la fenêtre principale. La mise à jour demande
  d'abord votre accord, comme une installation, et l'ancienne
  version reste si quelque chose échoue.
• Nouveau : un plugin que vous y avez autorisé peut demander à
  RoRoRo d'installer un autre plugin. RoRoRo affiche alors sa
  propre fenêtre d'accord, et rien ne s'installe sans votre
  clic.
• Nouveau : si RoRoRo ne peut pas lire en entier l'un de ses
  propres fichiers, il garde les lignes qu'il a pu lire et met
  le fichier de côté au lieu de l'écraser.
• Corrigé : un plugin qui se ferme tout seul juste après son
  démarrage n'est plus affiché comme un plantage.

La vérification lit le manifeste de chaque plugin depuis le
lien d'installation, environ une fois par jour. Un réglage
permet de la désactiver.

Quittez RoRoRo avant de mettre à jour depuis le Store : clic
droit sur l'icône de la zone de notification, puis « Quitter ».
Une mise à jour qui arrive pendant que RoRoRo tourne peut
échouer à s'installer.

Rien d'autre n'a changé. Comptes, thèmes, plugins, historique et
tous les autres réglages sont conservés tels quels.
```

## Русский

```
v1.45.0.0

Теперь RoRoRo сообщает, когда у плагина есть обновление

• Новое: когда у плагина, установленного по ссылке, выходит
  новая версия, в главном окне появляется кнопка «Обновление
  плагина». Обновление сначала спрашивает ваше согласие, как
  установка, а если что-то не получится, остаётся старая
  версия.
• Новое: плагин, которому вы это разрешили, может попросить
  RoRoRo установить другой плагин. RoRoRo показывает своё окно
  согласия, и без вашего щелчка ничего не устанавливается.
• Новое: если RoRoRo не может целиком прочитать один из своих
  файлов, он сохраняет строки, которые смог прочитать, и
  откладывает файл в сторону, а не записывает поверх него.
• Исправлено: плагин, который закрывается сам сразу после
  запуска, больше не показывается как сбой.

Проверка примерно раз в день читает манифест каждого плагина
по ссылке, с которой вы его установили. Её можно выключить в
настройках.

Выйдите из RoRoRo перед обновлением из Store: щёлкните правой
кнопкой по значку в трее и выберите «Выйти». Обновление,
пришедшее при работающем RoRoRo, может не установиться.

Больше ничего не изменилось. Аккаунты, темы, плагины, история и
все остальные настройки остаются как были.
```

## Português (Brasil)

```
v1.45.0.0

O RoRoRo agora avisa quando um plugin tem atualização

• Novo: quando um plugin que você instalou por um link tem uma
  versão mais nova, aparece o botão “Atualização de plugin” na
  janela principal. A atualização pede seu consentimento
  antes, como uma instalação, e a versão antiga continua se
  algo falhar.
• Novo: um plugin que você autorizou pode pedir ao RoRoRo para
  instalar outro plugin. O RoRoRo mostra a própria tela de
  consentimento, e nada é instalado sem o seu clique.
• Novo: se o RoRoRo não consegue ler inteiro um dos próprios
  arquivos, ele mantém as linhas que conseguiu ler e deixa o
  arquivo de lado em vez de gravar por cima.
• Corrigido: um plugin que se fecha sozinho logo depois de
  iniciar não aparece mais como travamento.

A verificação lê o manifesto de cada plugin no link de onde
você o instalou, mais ou menos uma vez por dia. Uma opção nas
configurações desliga isso.

Saia do RoRoRo antes de atualizar pela Store: clique com o
botão direito no ícone da bandeja e escolha “Sair”. Uma
atualização que chega com o RoRoRo aberto pode falhar ao
instalar.

Nada mais mudou. Contas, temas, plugins, histórico e todas as
outras configurações continuam como estavam.
```

## Polski

```
v1.45.0.0

RoRoRo mówi teraz, gdy plugin ma aktualizację

• Nowość: gdy plugin zainstalowany z linku ma nowszą wersję, w
  oknie głównym pojawia się przycisk „Aktualizacja pluginu”.
  Aktualizacja najpierw pyta o twoją zgodę, tak jak
  instalacja, a jeśli coś się nie uda, zostaje stara wersja.
• Nowość: plugin, któremu na to pozwolisz, może poprosić
  RoRoRo o instalację innego pluginu. RoRoRo pokazuje wtedy
  własne okno zgody i nic się nie instaluje bez twojego
  kliknięcia.
• Nowość: jeśli RoRoRo nie może w całości odczytać jednego ze
  swoich plików, zachowuje wiersze, które odczytało, i odkłada
  plik na bok zamiast go nadpisać.
• Poprawka: plugin, który zamyka się sam zaraz po starcie, nie
  jest już pokazywany jako awaria.

Sprawdzanie mniej więcej raz dziennie odczytuje manifest
każdego pluginu z linku, z którego go zainstalowano. Można je
wyłączyć w ustawieniach.

Zakończ RoRoRo przed aktualizacją ze Store: kliknij prawym
przyciskiem ikonę w zasobniku i wybierz „Zakończ”. Aktualizacja,
która nadejdzie przy uruchomionym RoRoRo, może się nie
zainstalować.

Nic więcej się nie zmieniło. Konta, motywy, pluginy, historia i
wszystkie inne ustawienia zostają bez zmian.
```

## Español

```
v1.45.0.0

RoRoRo ahora te avisa cuando un plugin tiene una actualización

• Nuevo: cuando un plugin que instalaste desde un enlace tiene
  una versión más nueva, aparece el botón «Actualización de
  plugin» en la ventana principal. La actualización pide tu
  consentimiento antes, como una instalación, y si algo falla
  se queda la versión anterior.
• Nuevo: un plugin al que se lo permitiste puede pedirle a
  RoRoRo que instale otro plugin. RoRoRo muestra su propia
  ventana de consentimiento y nada se instala sin tu clic.
• Nuevo: si RoRoRo no puede leer entero uno de sus propios
  archivos, conserva las filas que pudo leer y aparta el
  archivo en vez de sobrescribirlo.
• Corregido: un plugin que se cierra solo justo después de
  iniciarse ya no aparece como un fallo.

La comprobación lee el manifiesto de cada plugin desde el
enlace con el que lo instalaste, más o menos una vez al día.
Un ajuste la desactiva.

Sal de RoRoRo antes de actualizar desde la Store: haz clic
derecho en el icono de la bandeja y elige «Salir». Una
actualización que llega con RoRoRo abierto puede fallar al
instalarse.

Nada más cambió. Cuentas, temas, plugins, historial y todos los
demás ajustes se mantienen intactos.
```

## Türkçe

```
v1.45.0.0

RoRoRo artık bir eklentinin güncellemesi olduğunda söylüyor

• Yeni: bir bağlantıdan yüklediğin bir eklentinin daha yeni
  bir sürümü çıktığında, ana pencerede “Eklenti güncellemesi”
  düğmesi görünüyor. Güncelleme, bir yükleme gibi önce onayını
  istiyor ve bir şey ters giderse eski sürüm kalıyor.
• Yeni: izin verdiğin bir eklenti, RoRoRo'dan başka bir
  eklentiyi yüklemesini isteyebiliyor. RoRoRo kendi onay
  ekranını gösteriyor ve senin tıklaman olmadan hiçbir şey
  yüklenmiyor.
• Yeni: RoRoRo kendi dosyalarından birini tamamen okuyamazsa,
  okuyabildiği satırları tutuyor ve dosyanın üzerine yazmak
  yerine onu bir kenara ayırıyor.
• Düzeltme: başladıktan hemen sonra kendini kapatan bir
  eklenti artık çökme olarak gösterilmiyor.

Denetim, her eklentinin manifest dosyasını onu yüklediğin
bağlantıdan günde yaklaşık bir kez okuyor. Bir ayarla
kapatabilirsin.

Store'dan güncellemeden önce RoRoRo'dan çık: tepsi simgesine
sağ tıkla ve Çıkış'ı seç. RoRoRo çalışırken gelen bir güncelleme
yüklenemeyebilir.

Başka bir şey değişmedi. Hesaplar, temalar, eklentiler, geçmiş
ve diğer tüm ayarlar olduğu gibi kalır.
```

## Bahasa Indonesia

```
v1.45.0.0

RoRoRo sekarang memberi tahu saat plugin punya pembaruan

• Baru: saat plugin yang kamu pasang dari sebuah tautan punya
  versi lebih baru, tombol “Pembaruan plugin” muncul di
  jendela utama. Pembaruan meminta persetujuanmu dulu, sama
  seperti pemasangan, dan versi lama tetap ada jika ada yang
  gagal.
• Baru: plugin yang sudah kamu izinkan bisa meminta RoRoRo
  memasang plugin lain. RoRoRo menampilkan layar
  persetujuannya sendiri, dan tidak ada yang terpasang tanpa
  klikmu.
• Baru: jika RoRoRo tidak bisa membaca seluruh salah satu
  filenya sendiri, RoRoRo menyimpan baris yang bisa dibaca dan
  menyisihkan file itu alih-alih menimpanya.
• Perbaikan: plugin yang menutup sendiri tepat setelah dimulai
  tidak lagi ditampilkan sebagai mogok.

Pemeriksaan ini membaca manifest setiap plugin dari tautan
tempat kamu memasangnya, kira-kira sekali sehari. Sebuah
pengaturan bisa mematikannya.

Keluar dari RoRoRo sebelum memperbarui dari Store: klik kanan
ikon baki sistem dan pilih Keluar. Pembaruan yang masuk saat
RoRoRo sedang berjalan bisa gagal terinstal.

Tidak ada yang lain berubah. Akun, tema, plugin, riwayat, dan
semua pengaturan lain tetap seperti semula.
```
