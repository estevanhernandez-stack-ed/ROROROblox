# Store listing — Bahasa Indonesia (id)

> Paste-ready for Partner Center → Store listings → **Bahasa Indonesia**. Drafted 2026-12-06 from
> `listing-copy.md` at the nine-language text (localization wave 2). Product nouns stay in English
> (RoRoRo, Squad Launch, Friend Follow, Pushover, ntfy). Register: kamu. UI labels are taken
> from `translations/ui-id.json`. Translation verifier run pending.

## Short description (≤200 chars)

```
Satu tempat untuk meluncurkan Roblox di Windows: game-mu, batas FPS, peringatan ke ponsel, tema, dalam 9 bahasa. Alt kalau kamu mau: beberapa akun tersimpan berdampingan, satu klik per akun.
```

## Long description

```
Satu tempat untuk meluncurkan Roblox di Windows.

Tambahkan akun Roblox-mu sekali saja, lewat halaman login Roblox sendiri, dan RoRoRo jadi launcher-mu: semua game yang kamu mainkan ada di satu Pustaka, satu klik untuk masuk ke game atau server privat tersimpan, batas frame rate yang tetap bertahan, dan peringatan di ponselmu kalau kamu terputus dari game. Akunmu menampilkan Robux, Plus, dan teman yang online sekilas pandang, dan memberi tahu kalau butuh perhatian.

Kalau kamu mau akun alt, RoRoRo menjalankan beberapa klien Roblox sekaligus di satu PC, masing-masing masuk dengan akun tersimpan berbeda yang kamu miliki. Luncurkan salah satunya dengan satu klik: ke game bawaannya, ke server privat tersimpan, atau ke tautan game apa pun yang kamu tempel.

Yang kamu dapat:
• Multi-instance dengan satu klik. Memegang mutex singleton Roblox, jadi klien tambahan terbuka dan tidak sekadar memfokuskan klien pertama.
• Brankas akun terenkripsi DPAPI. Cookie yang tersimpan dienkripsi dengan Data Protection API milik Windows, terikat ke akun Windows-mu: salinan file brankas yang dipindah ke PC lain tidak bisa didekripsi. Memindahkan akun antar-PC milikmu sendiri dilakukan lewat ekspor yang disengaja, dilindungi frasa sandi.
• Status langsung untuk setiap akun. Lihat akun mana ada di game mana, siapa yang idle dan sudah berapa lama, serta batas FPS per akun yang tetap bertahan.
• Semua akun sekilas pandang. Robux, Plus, dan teman yang online tampil di bawah tiap akun, lengkap dengan catatan darimu. Buka sebuah akun untuk melihat game yang baru dimainkan, favorit, dan server privatnya, lalu mainkan salah satunya dengan satu klik.
• Tahu kapan sebuah akun butuh kamu. Sesi kedaluwarsa, Perlu verifikasi, Dibatasi Roblox: masing-masing punya lencananya sendiri, dan satu klik memulai perbaikannya.
• Satu Pustaka untuk semua game. Semua yang pernah kamu mainkan, kamu favoritkan, atau kamu simpan sebagai server privat, dalam tampilan grid atau daftar. Cari, saring, tempel tautan game, dan pilih akun mana yang main.
• Squad Launch + Friend Follow. Kirim semua akun yang dipilih ke server privat yang sama, ikuti teman ke servernya, atau satukan akun-akunmu di satu server publik.
• Pengawas memori + Recycle. RoRoRo mempelajari berapa RAM yang sebenarnya dipakai klien Roblox di mesinmu dan memperingatkan sebelum RAM habis. Satu klik menutup klien yang berat dan mengembalikannya ke server yang sama.
• Gabung lagi kalau terputus. Aktifkan per akun, dan alt yang jendela Roblox-nya masih terbuka tapi sudah keluar dari game (ditendang karena idle, gagal bergabung) akan ditutup dan bergabung lagi sendiri. Paling banyak tiga kali sejam, tidak pernah untuk akun utama, dan Hentikan darimu selalu didahulukan.
• Satu jendela alat. Pustaka, Pengaturan, Riwayat, Diagnostik, Plugin, Masalah Roblox yang diketahui, dan Tentang adalah halaman dalam satu jendela yang duduk di samping akun-akunmu. Pintasan keyboard di mana-mana, F1 menampilkan daftarnya.
• Tema. Empat bawaan, termasuk satu yang tidak menyampaikan arti lewat warna saja, plus pembuat tema untuk membuat milikmu sendiri dari sepuluh warna dan membagikannya sebagai file.
• Peringatan opsional: desktop, Discord, atau ponselmu. Arahkan tiap peringatan ke campuran apa pun dari notifikasi desktop, webhook Discord yang kamu buat, dan ponselmu lewat Pushover atau ntfy. Terputus, peringatan memori, akun idle, Recycle selesai, dan tanda semua aman tiap dua jam selama akunmu berjalan. Pilih seberapa sering tiap peringatan boleh berulang dan bunyinya seperti apa. Pada instalasi baru, peringatan terputus dan verifikasi muncul sebagai notifikasi desktop, dan tidak ada yang dikirim ke mana pun sampai kamu menyiapkan Discord atau ponselmu.
• Baki sistem. Ikon baki berwarna sesuai status menunjukkan status multi-instance sekilas pandang; klik dua kali meluncurkan akun utamamu.
• Sistem plugin. Plugin opsional berjalan sebagai proses terpisah dan tidak memegang izin apa pun sampai kamu memberikan tiap izin dengan menyebut namanya.
• Pembaruan otomatis lewat Velopack. Konfigurasi jarak jauh melacak versi Roblox dan nama mutex yang diketahui aman, jadi perubahan nama dari sisi Roblox tidak membuatmu terhenti lama.
• Aksesibel, dan diukur. Setiap kontrol menyebutkan namanya ke teknologi bantu, dan kontras diverifikasi dari piksel yang dirender di setiap tema.
• Bicara bahasamu. Seluruh antarmuka (setiap menu, pengaturan, tooltip, dan jendela, juga pesan yang ditulis RoRoRo selagi kamu memakainya) diterjemahkan ke bahasa Prancis, Jerman, Rusia, Portugis (Brasil), Polandia, Spanyol, Turki, dan Indonesia, mengikuti bahasa Windows-mu atau pilihanmu di Pengaturan. Pergantiannya langsung berlaku, dan pemilih bahasa hanya menawarkan bahasa yang diterjemahkan penuh, jadi kamu tidak pernah berakhir di layar yang setengah Inggris.

Privasi & keamanan:
RoRoRo tidak pernah melihat kata sandi Roblox-mu. Login berlangsung sepenuhnya di dalam halaman Roblox sendiri, yang disematkan dalam bingkai Microsoft Edge WebView2: HTML yang sama, koneksi HTTPS yang sama seperti yang dibuat browsermu. RoRoRo hanya mengambil cookie sesi yang diset Roblox setelah login berhasil, dan mengenkripsinya sebelum menulisnya ke disk. Data akun (Robux, Plus, teman yang online) dibaca dari Roblox dengan sesi milik akun itu sendiri dan hanya disimpan di brankas terenkripsi yang sama. Tanpa telemetri. Tanpa analitik. Tidak ada apa pun tentang dirimu yang keluar dari mesinmu kecuali panggilan sisi Roblox yang dibuat RoRoRo untukmu, panggilan yang sama dengan yang dibuat Roblox.com dari browsermu, dan, hanya jika kamu menyiapkannya sendiri, peringatan ke webhook Discord-mu atau ke layanan push ponsel pilihanmu (Pushover atau ntfy). RoRoRo juga mengunduh file bertanda tangannya sendiri dari rilis GitHub-nya, yaitu pembaruan, pengaturan kompatibilitas Roblox, dan daftar masalah Roblox yang diketahui, tanpa mengirim apa pun tentang dirimu untuk mendapatkannya. Pada instalasi Store, RoRoRo juga bertanya ke Microsoft Store, lewat Windows, apakah ada pembaruan yang menunggu, tanpa mengirim apa pun darinya sendiri. RoRoRo juga memeriksa halaman status publik Roblox, yang dihosting pihak ketiga (Status.io) untuk Roblox, tidak mengirim apa pun tentang dirimu untuk melakukannya, dan punya sakelar di Pengaturan untuk mematikannya. Jika kamu memasang plugin dari sebuah tautan, RoRoRo juga membaca ulang manifest plugin itu dari tautan tersebut kira-kira sekali sehari untuk melihat apakah ada versi yang lebih baru, tidak mengirim apa pun tentang dirimu untuk melakukannya, dan punya sakelar di Pengaturan untuk mematikannya.

Penting: pemberitahuan merek dagang dan afiliasi.
"Roblox" dan logo Roblox adalah merek dagang Roblox Corporation. RoRoRo adalah alat pihak ketiga yang independen, tidak berafiliasi dengan, tidak didukung oleh, dan tidak disponsori oleh Roblox Corporation. Istilah bermerek dagang itu dipakai semata-mata untuk menjelaskan kompatibilitas dengan platform Roblox. RoRoRo meluncurkan klien Roblox resmi tanpa dimodifikasi: tidak menyuntik, tidak mengait (hook), dan tidak mengubah proses Roblox dengan cara apa pun; RoRoRo hanya memegang named mutex Windows sebelum peluncuran supaya instance klien berikutnya melihat pemeriksaan singleton sebagai sudah terklaim.

Produk 626 Labs.
```

## Product features (20 entries, ≤200 chars each)

```
Launcher multi-instance Roblox sekali klik di Windows
Brankas akun terenkripsi DPAPI dengan ekspor yang dilindungi frasa sandi
Status langsung tiap akun: sedang di game mana, waktu idle, dan batas FPS yang tetap bertahan, bisa dinaikkan, diturunkan, atau dicabut per klien
Semua akun sekilas pandang: Robux, Plus, teman online, dan catatanmu, dengan lencana perbaikan satu klik saat sesi kedaluwarsa atau perlu verifikasi
Pengawas memori yang mempelajari biaya RAM nyata tiap klien, plus Recycle satu klik kembali ke server yang sama
Squad Launch dan Friend Follow: server privat yang sama, atau satu server publik bersama
Satu Pustaka untuk setiap game yang kamu mainkan: grid atau daftar, pencarian dan filter, tempel tautan roblox.com apa pun, dan pilih akun mana yang main
Satu jendela alat untuk Pustaka, Pengaturan, Riwayat, dan lainnya, dengan pintasan keyboard di mana-mana
Empat tema bawaan plus editor untuk membuat temamu sendiri
Peringatan Discord opsional ke webhook yang kamu buat
Baki sistem dengan ikon berwarna status dan klik dua kali untuk meluncurkan akun utama
Sistem plugin dengan persetujuan per kemampuan dan isolasi di luar proses
Pembaruan otomatis yang tetap jalan saat Roblox berubah di bawahnya
Mulai bersama Windows kalau kamu mau: satu sakelar, dan daftar Startup Windows sendiri yang memegang kendali
Discord Join menyalakan RoRoRo walau sedang tertutup, dan selalu bertanya dulu sebelum meluncurkan apa pun
Peringatan ke ponsel lewat Pushover atau ntfy, dan ke desktop serta channel Discord dalam campuran apa pun per peringatan: alt terputus, ponselmu bergetar
Tanda uptime: getaran semua aman tiap dua jam selama akunmu berjalan, jadi kalau sepi berarti ada yang salah
Tersedia dalam sembilan bahasa: seluruh app dalam Inggris, Prancis, Jerman, Rusia, Portugis (Brasil), Polandia, Spanyol, Turki, atau Indonesia, langsung ganti, ikut Windows atau pilihanmu
Masalah Roblox yang diketahui: masalah di sisi Roblox, cara mengatasinya, dan fitur RoRoRo yang membantu, selalu terbaru tanpa update app
Gabung lagi kalau terputus: alt yang tertendang atau tersangkut di luar game ditutup dan bergabung lagi sendiri, tidak pernah akun utama
```

## What's new in this version (v1.47.0.0, ≤1500 chars)

> **Synced 2026-12-27** from `whats-new-1.47.0.0.md`. The console and the export read this sheet, not the per-version file, so the two are synced by script at every release.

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

## Copyright (single line)

```
© 2026 626 Labs LLC. Semua hak dilindungi. "Roblox" adalah merek dagang Roblox Corporation. RoRoRo tidak berafiliasi dengan, tidak didukung oleh, dan tidak disponsori oleh Roblox Corporation.
```

## Trademark info

```
"Roblox" dan logo Roblox adalah merek dagang Roblox Corporation. RORORO adalah alat pihak ketiga yang independen, tidak berafiliasi dengan, tidak didukung oleh, dan tidak disponsori oleh Roblox Corporation. Istilah bermerek dagang itu dipakai semata-mata untuk menjelaskan kompatibilitas dengan platform Roblox. RORORO meluncurkan klien Roblox resmi tanpa dimodifikasi.
```

## Screenshot captions (one per image, in file-number order)

Partner Center takes one caption per screenshot. These are in the order the files sort:
`01-accounts.png`, `02-account-panel.png`, `03-account-health.png`, `04-library.png`, `05-multi-instance-en.png`, `06-history.png`, `07-themes.png`, `08-theme-builder.png`, `09-plugins.png`, `10-compact-en.png` (v1.36 order, 2026-11-05; `05` and `10` carry over from English, hence `-en`; see `screenshots/README.md`).

```
Semua akun sekilas pandang: Robux, Plus, teman online, catatanmu, dan game yang sedang dimainkan tiap akun saat ini.
Buka sebuah akun dan game-nya langsung ada: baru dimainkan, favorit, dan server privat, satu klik untuk main.
Kalau sebuah akun butuh kamu, ia bilang. Sesi kedaluwarsa, perlu verifikasi, dibatasi Roblox, masing-masing dengan perbaikan satu klik.
Setiap game yang pernah kamu mainkan, favoritkan, atau simpan, dalam satu Pustaka. Cari, saring, dan pilih akun mana yang main.
Delapan klien Roblox, delapan akun, satu PC. Judul tiap jendela memuat akun yang masuk di dalamnya, jadi kamu selalu tahu mana yang mana.
Setiap peluncuran tercatat, jadi kamu bisa lihat akun mana main apa dan berapa lama.
Empat tema bawaan. Flatline sama sekali tidak menyampaikan arti lewat warna, jadi tidak ada yang hilang karena buta warna, panel yang jelek, atau sinar matahari langsung.
Buat tema dari sepuluh warna dan ia muncul di pemilih. Ia file JSON, jadi kamu bisa memberikannya ke orang lain.
Plugin berjalan sebagai proses terpisah dan bertanya dulu. Kamu memberikan tiap kemampuan dengan menyebut namanya, dan bisa mencabutnya nanti.
Mode ringkas hanya menampilkan yang sedang berjalan. Sematkan di sudut layar dan kembali ke game.
```

## Keywords (max 7, 40 chars each, 21 words total — one per box)

```
roblox
multi instance
multi akun
launcher
pengelola akun
akun alt
multibox
```
