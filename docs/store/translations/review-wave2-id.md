# Indonesian (id) review notes

162 keys changed out of 1,294. Fixes are in `id-fixes.json`; every one keeps the English tokens, end punctuation, line breaks and product nouns (checked by script).

| Class | Keys |
|---|---|
| 1. Wrong meaning | 27 |
| 2. One concept, two terms | 61 |
| 3. Register and naturalness | 55 |
| 4. Grammar and spelling | 8 |
| 5. Length | 9 |
| 6. Sentence fragments | 1 |
| 7. Third-party UI names | 1 |

Long strings are cut in the tables below; the full text is in `id-fixes.json`.

## 1. Wrong meaning

| Key | Before | After | Why |
|---|---|---|---|
| `Shell_Msg_MainCleared` | Akun utama dihapus. | Tanda akun utama dihapus. | read as 'main account deleted'; only the main mark is unset |
| `MainWindow_InBatches` | Bertahap | Ikut batch | 'Bertahap' means gradually; halves also disagreed ('Dalam batch'). The dot says the account joins the batch |
| `WelcomeWindow_InBatches` | Dalam batch | Ikut batch | 'Bertahap' means gradually; halves also disagreed ('Dalam batch'). The dot says the account joins the batch |
| `Shell_Status_Limited` | Dibatasi Roblox — tangkap ulang atau tunggu | Dibatasi Roblox — autentikasi ulang atau tunggu | 'tangkap ulang' (catch again) means nothing here; re-capture is the Re-authenticate action |
| `Shell_Age_Days` | {0}hr | {0} hari | 'hr' reads as hours |
| `Shell_Stats_StreakSuffix` |  · streak {0}hr |  · streak {0} hari | 'hr' reads as hours |
| `Shell_Idle_Seconds` | idle {0}d | idle {0} dtk | 'd' reads as days; seconds are 'dtk' as in the colour picker |
| `Shell_Status_Closing` | Menutup… {0}d | Menutup… {0} dtk | 'd' reads as days |
| `Library_Chip_Recent` | Terbaru | Baru dimainkan | 'Terbaru' reads as newest in a game library; Recent is recently played |
| `Library_Kind_Recent` | Terbaru | Baru dimainkan | 'Terbaru' reads as newest in a game library; Recent is recently played |
| `Shell_Panel_Heading_Recent` | TERBARU | BARU DIMAINKAN | same as the Library chip |
| `Shell_Panel_Empty_Favourites` | Belum ada favorit. Simpan dari Terbaru, atau tambahkan game di Pustak… | Belum ada favorit. Simpan dari Baru dimainkan, atau tambahkan game di… | names the Recent column |
| `Shell_Panel_Expander_Name` | Tampilkan game terbaru untuk {0} | Tampilkan game yang baru dimainkan {0} | 'game terbaru' reads as the newest games |
| `Shell_Panel_Meta_InRecent` | {0} di sesi terbaru | {0} di beberapa sesi terakhir | 'di sesi terbaru' reads as one latest session; the figure spans several |
| `WelcomeWindow_PickOrPlayFromThePanel_Detail` | Terbaru, Favorit, dan Server privat ada di situ. Belum punya game? Bu… | Baru dimainkan, Favorit, dan Server privat ada di situ. Belum punya g… | names the Recent column |
| `Plugin_Cap_AccountActivity` | Lihat berapa lama tiap akun diam — hanya stempel waktu, tidak pernah … | Lihat berapa lama tiap akun idle — hanya stempel waktu, tidak pernah … | 'diam' is silent/still, not idle |
| `Plugin_Cap_MarkAccountActive` | Biarkan plugin ini memberi tahu RoRoRo bahwa sebuah akun masih aktif … | Biarkan plugin ini memberi tahu RoRoRo bahwa sebuah akun masih aktif … | 'peringatan diam' reads as silent alert |
| `SettingsPage_AnAccountGoesIdle` | Sebuah akun diam di dalam game | Sebuah akun idle di dalam game | 'diam' is silent/still, not idle |
| `SettingsPage_IdleActivityHint` | Aktivitas dihitung per akun, dan hanya dari klien yang ada di latar d… | Aktivitas dihitung per akun, dan hanya dari klien yang ada di latar d… | idle term |
| `SettingsPage_IdleInvisibleHint` | Akun dengan privasi presence Roblox aktif (Invisible) tidak pernah da… | Akun yang menyembunyikan status online di Roblox (Invisible) tidak pe… | idle term; 'privasi presence Roblox aktif' was opaque |
| `SettingsPage_IdleWarnThreshold` | Ambang peringatan diam | Ambang peringatan idle | 'peringatan diam' reads as silent alert |
| `WelcomeWindow_StarNextToARow` | bintang di samping aksi baris — tandai akun itu sebagai akun utamamu … | bintang di samping aksi baris — tandai akun itu sebagai akun utamamu … | 'satu per satu' means one by one; the source means only one main at a time. Also 'di-klik' spelling |
| `RobloxNotInstalledWindow_IfYouUseBloxstrapMake` | Kalau kamu pakai Bloxstrap, pastikan ia diatur sebagai launcher Roblo… | Kalau kamu pakai Bloxstrap, pastikan ia diatur sebagai launcher Roblo… | 'harus' is must; the source is an expectation |
| `SettingsPage_AlertColumnHowOften` | Paling sering sekali setiap | Maksimal sekali tiap | 'Paling sering sekali' parses as 'very often' |
| `Shell_Join_RobloxShare` | Bagikan Roblox ({0}) | Tautan berbagi Roblox ({0}) | noun read as the imperative 'Share Roblox' |
| `MainWindow_LaunchYourMainAccountInto` | Luncurkan akun utamamu ke game per-baris yang sedang aktif. | Luncurkan akun utamamu ke game yang sedang dipilih di barisnya. | 'game per-baris yang sedang aktif' says the active game, not the one picked in its row |
| `MainWindow_ForceCloseEveryRunningRoblox` | Paksa tutup semua klien Roblox yang berjalan. Tanya dulu. | Paksa tutup semua klien Roblox yang berjalan. Minta konfirmasi dulu. | 'Tanya dulu.' reads as an instruction to the user to ask first |

## 2. One concept, two terms

| Key | Before | After | Why |
|---|---|---|---|
| `Shell_Launch_VerbMultiple` | Peluncuran ganda selesai | Luncurkan banyak selesai | Launch multiple = the button label 'Luncurkan banyak' |
| `Shortcut_LaunchMultiple` | Peluncuran ganda | Luncurkan banyak | Launch multiple |
| `WelcomeWindow_TogglesWhetherThisAccountJoins` | — mengatur apakah akun ini ikut dalam Peluncuran ganda / Squad Launch… | — mengatur apakah akun ini ikut dalam Luncurkan banyak / Squad Launch… | Launch multiple |
| `WelcomeWindow_WhenYouWantAlts_Detail` | Dengan dua akun atau lebih, Peluncuran ganda dan Squad Launch muncul,… | Dengan dua akun atau lebih, Luncurkan banyak dan Squad Launch muncul,… | Launch multiple |
| `MainWindow_LaunchAs` | Luncurkan sebagai | Luncurkan Sebagai | source is title case; lower case vanished inside sentences |
| `CoreMsg_History_PlaceholderEmptyDetail` | Klik Luncurkan sebagai di akun mana pun dan entrinya akan muncul di s… | Klik Luncurkan Sebagai di akun mana pun dan entrinya akan muncul di s… | Launch As |
| `GamesPage_StopUsingThisAsThe` | Berhenti memakai ini sebagai bawaan. Luncurkan sebagai akan membuka b… | Berhenti memakai ini sebagai bawaan. Luncurkan Sebagai akan membuka b… | Launch As |
| `Shell_DefaultGameTooltip_Set` | Game bawaan yang dipakai Luncurkan sebagai saat tidak ada pilihan per… | Game bawaan yang dipakai Luncurkan Sebagai saat tidak ada pilihan per… | Launch As |
| `AlertStatus_Channel_Clan` | channel clan | channel klan | clan/klan: klan |
| `AlertStatus_ClanWebhookDeleted` | Webhook clan sudah dihapus, jadi tidak ada yang sampai ke channel itu… | Webhook klan sudah dihapus, jadi tidak ada yang sampai ke channel itu… | klan |
| `SettingsPage_ASharedRoomAnythingRouted` | Ruang bersama. Apa pun yang diarahkan ke sini dibaca semua orang di c… | Ruang bersama. Apa pun yang diarahkan ke sini dibaca semua orang di c… | klan |
| `SettingsPage_BuzzesYourPhoneDirectlyNo` | Langsung menggetarkan ponselmu — tanpa Discord. Pushover aplikasi yan… | Langsung menggetarkan ponselmu — tanpa Discord. Pushover aplikasi yan… | klan |
| `SettingsPage_ClanChannel` | Channel clan | Channel klan | klan |
| `SettingsPage_ClanChannelWebhookUrl` | Channel clan — URL webhook | Channel klan — URL webhook | klan |
| `SettingsPage_ClanChannelWebhookUrl_2` | URL webhook channel clan | URL webhook channel klan | klan |
| `AlertStatus_Channel_Mine` | channel kamu | channel-mu | possessive style used everywhere else (-mu) |
| `AlertStatus_PhoneRejected` | Layanan push-mu menolak kunci yang tersimpan, jadi tidak ada yang sam… | Layanan push-mu menolak key yang tersimpan, jadi tidak ada yang sampa… | the field is 'User key'; 'kunci' is the multi-instance lock in this app |
| `SettingsPage_DiscordPresence` | Presence Discord | Status Discord | Discord presence: 'Status Discord' in the other half and plainer |
| `Discord_Status_NotRunning` | Discord tidak berjalan — presence aktif begitu Discord berjalan. | Discord tidak berjalan — status aktif begitu Discord berjalan. | presence = status |
| `Discord_Status_Off` | Presence mati. | Status Discord mati. | presence = status |
| `SettingsPage_SendAutoRejoinPausedAlertsToMy` | Kirim peringatan rejoin otomatis dijeda ke channel Discord-ku | Kirim peringatan jeda gabung ulang otomatis ke channel Discord-ku | auto-rejoin = gabung ulang otomatis |
| `SettingsPage_SendAutoRejoinPausedAlertsToMy_2` | Kirim peringatan rejoin otomatis dijeda ke ponselku | Kirim peringatan jeda gabung ulang otomatis ke ponselku | auto-rejoin = gabung ulang otomatis |
| `SettingsPage_SendAutoRejoinPausedAlertsToThe` | Kirim peringatan rejoin otomatis dijeda ke desktop | Kirim peringatan jeda gabung ulang otomatis ke desktop | auto-rejoin = gabung ulang otomatis |
| `SettingsPage_SendAutoRejoinPausedAlertsToThe_2` | Kirim peringatan rejoin otomatis dijeda ke channel Discord klan | Kirim peringatan jeda gabung ulang otomatis ke channel Discord klan | auto-rejoin = gabung ulang otomatis |
| `Shell_Msg_CouldntSaveAutoRejoin` | Gagal menyimpan pengaturan rejoin: {0} | Gagal menyimpan pengaturan gabung ulang: {0} | rejoin = gabung ulang |
| `SettingsPage_NormallyStopGivesRobloxTen` | Biasanya Stop memberi Roblox sepuluh detik untuk menutup sendiri, den… | Biasanya Hentikan memberi Roblox sepuluh detik untuk menutup sendiri,… | the Stop button is 'Hentikan'; 'keluar yang bersih' was literal |
| `Shell_Theme_Desc_MagentaHeat` | Mengutamakan magenta, bukan cyan, jadi tombol Luncurkan dan Stop jadi… | Mengutamakan magenta, bukan cyan, jadi tombol Luncurkan dan Hentikan … | the Stop button is 'Hentikan' |
| `SettingsPage_SendTest` | Kirim uji | Kirim tes | test = tes ('uji' in four keys, 'tes' in three) |
| `SettingsPage_TestMyPhone` | Uji ponselku | Tes ponselku | test = tes |
| `SettingsPage_SendATestNotificationTo` | Kirim notifikasi uji ke ponselku | Kirim notifikasi tes ke ponselku | test = tes |
| `Shell_Pref_NtfySubscribeHint` | Berlangganan topik persis ini di aplikasi ntfy di ponselmu, lalu teka… | Berlangganan ke topik ini, persis seperti tertulis, di aplikasi ntfy … | names the 'Tes ponselku' button |
| `Shell_Status_RobloxNotInstalled` | Roblox belum terpasang. | Roblox belum terinstal. | install = instal ('pasang' in four keys) |
| `WebView2NotInstalledWindow_InstallNow` | Pasang sekarang | Instal sekarang | install = instal |
| `WebView2NotInstalledWindow_RororoUsesMicrosoftSWebview2` | RoRoRo memakai runtime WebView2 dari Microsoft untuk mengelola login … | RoRoRo memakai runtime WebView2 dari Microsoft untuk mengelola login … | install = instal |
| `Shell_FlaggedLaunch_Body` | {0} masuk lewat akun utamamu, dan akun utamamu belum ada di dalam gam… | {0} bergabung lewat akun utamamu, dan akun utamamu belum ada di dalam… | join = gabung; 'masuk' is sign in, and the dialog title says 'Gabung lewat akun utamamu' |
| `Shell_FlaggedLaunch_BodyMany` | {0} masuk lewat akun utamamu, dan akun utamamu belum ada di dalam gam… | {0} bergabung lewat akun utamamu, dan akun utamamu belum ada di dalam… | join = gabung; 'masuk' is sign in, and the dialog title says 'Gabung lewat akun utamamu' |
| `Shell_Msg_JoiningServerFallbackProgress` | Masuk ke server (langsung): {0} ({1} dari {2})... | Bergabung ke server (langsung): {0} ({1} dari {2})... | join = gabung |
| `Shell_Msg_JoiningServerProgress` | Masuk ke server: {0} ({1} dari {2})... | Bergabung ke server: {0} ({1} dari {2})... | join = gabung |
| `Shell_Msg_JoiningViaAnchorProgress` | {0} masuk lewat {1} ({2} dari {3})... | {0} bergabung lewat {1} ({2} dari {3})... | join = gabung |
| `Shell_Msg_JoiningViaTakeover` | Masuk lewat {0} — ini mengambil alih sesi akun itu yang sedang berjal… | Bergabung lewat {0} — ini mengambil alih sesi akun itu yang sedang be… | join = gabung |
| `Shell_Msg_NoSquadLanded` | Tidak ada anggota squad yang masuk tepat waktu — akun bertanda masuk … | Tidak ada anggota squad yang masuk tepat waktu — akun bertanda bergab… | join = gabung |
| `Shell_Msg_NothingToJoin` | Tidak ada yang bisa dipakai untuk masuk — tambahkan akun dulu. | Tidak ada akun untuk bergabung — tambahkan akun dulu. | join = gabung |
| `SessionHistoryPage_DayStreak` | RUNTUNAN HARI | STREAK HARIAN | streak: 'streak' in the leaderboard suffix, 'runtunan' here |
| `Shell_Stats_IntegrityNote_few` | {0} sesi tidak mencatat akhir dan tidak dihitung dalam uptime. | {0} sesi tidak tercatat akhirnya dan tidak dihitung dalam waktu aktif. | the stat it refers to is 'TOTAL WAKTU AKTIF'; 'tidak mencatat akhir' was literal |
| `Shell_Stats_IntegrityNote_many` | {0} sesi tidak mencatat akhir dan tidak dihitung dalam uptime. | {0} sesi tidak tercatat akhirnya dan tidak dihitung dalam waktu aktif. | the stat it refers to is 'TOTAL WAKTU AKTIF'; 'tidak mencatat akhir' was literal |
| `Shell_Stats_IntegrityNote_one` | {0} sesi tidak mencatat akhir dan tidak dihitung dalam uptime. | {0} sesi tidak tercatat akhirnya dan tidak dihitung dalam waktu aktif. | the stat it refers to is 'TOTAL WAKTU AKTIF'; 'tidak mencatat akhir' was literal |
| `Shell_Stats_IntegrityNote_other` | {0} sesi tidak mencatat akhir dan tidak dihitung dalam uptime. | {0} sesi tidak tercatat akhirnya dan tidak dihitung dalam waktu aktif. | the stat it refers to is 'TOTAL WAKTU AKTIF'; 'tidak mencatat akhir' was literal |
| `Shell_Squad_ResetName` | Reset nama | Setel ulang nama | Reset name is 'Setel ulang nama' in the Library and main window |
| `Shell_Caption_TypeHex` | Ketik warna hex seperti #4FE08C, atau klik Reset untuk kembali ke oto… | Ketik warna hex seperti #4FE08C, atau klik Setel ulang ke otomatis. | names the 'Setel ulang ke otomatis' button |
| `Shell_Pref_Title` | Preferensi | Pengaturan | caption of Settings message boxes; the page is 'Pengaturan' |
| `WelcomeWindow_ClosingXMinimizesToTray` | Tombol X menutup ke baki sistem; klik kanan ikon baki untuk Preferens… | Menutup dengan X meminimalkan ke baki sistem; klik kanan ikon baki si… | the tray item it names reads 'Pengaturan...'; minimize wording matched to the main window footer |
| `WelcomeWindow_WindowsHidesNewTrayIcons` | Windows menyembunyikan ikon baki baru secara bawaan, jadi ikon RoRoRo… | Windows menyembunyikan ikon baki sistem yang baru secara bawaan, jadi… | tray = baki sistem |
| `SettingsPage_TheTrayIconColoursWhatever` | Ikon baki mewarnai apa pun yang kamu hapus centangnya di sini, jadi k… | Ikon baki sistem tetap berubah warna untuk apa pun yang kamu hapus ce… | tray = baki sistem; 'mewarnai apa pun' was a word-for-word calque |
| `WelcomeWindow_SignInToRobloxCom` | Masuk ke roblox.com di popup. Kami menangkap cookie-nya, mengenkripsi… | Masuk ke roblox.com di popup. Kami mengambil cookie-nya, mengenkripsi… | cookie capture is 'mengambil' in the other half |
| `Shell_PreWarm_Updating` | Roblox sedang memperbarui — tunggu sebentar. | Roblox sedang diperbarui — tunggu sebentar. | matches 'Roblox sedang diperbarui'; 'sedang memperbarui' lacks an object |
| `Shell_Status_Connecting` | Menyambung… | Menghubungkan… | matches 'Menghubungkan ke Discord…' |
| `Shell_Msg_AccountsNotRead` | Akun tersimpanmu tidak bisa dibaca kali ini. File-nya tidak diubah. R… | Akun tersimpanmu tidak bisa dibaca kali ini. File-nya tidak diubah. M… | Restart is 'Mulai ulang' |
| `CoreMsg_Compat_Banner` | Roblox {0} {1}. Kami sudah menguji sampai {2}. Multi-Instance mungkin… | Roblox {0} {1}. Kami sudah menguji sampai {2}. Multi-instance mungkin… | capitalised as in the source, as the other half does |
| `Plugin_Cap_MutexStateChanged` | Beri tahu plugin saat status Multi-Instance berubah. | Beri tahu plugin saat status multi-instance berubah. | source capitalisation |
| `RobloxAlreadyRunningWindow_AlreadyHaveAnotherCopyOf` | Sudah ada salinan RoRoRo lain atau alat kompatibel yang memegang kunc… | Sudah ada salinan RoRoRo lain atau alat kompatibel yang memegang kunc… | source capitalisation |
| `RobloxAlreadyRunningWindow_RororoNeedsTheMultiInstance` | RoRoRo butuh kunci Multi-Instance, tapi Roblox sedang memegangnya — m… | RoRoRo butuh kunci multi-instance, tapi Roblox sedang memegangnya — m… | source capitalisation |

## 3. Register and naturalness

| Key | Before | After | Why |
|---|---|---|---|
| `CoreMsg_Launch_AuthTicketFailed` | Tidak bisa memasukkan akun ini ke Roblox: {0} | Tidak bisa masuk ke Roblox dengan akun ini: {0} | 'memasukkan akun ini ke Roblox' reads as inserting the account |
| `CoreMsg_Pushover_WrongShape` | Itu tidak terlihat seperti {0} — itu kode 30 karakter berisi huruf da… | Sepertinya itu bukan {0} — yang benar kode 30 karakter berisi huruf d… | 'Itu tidak terlihat seperti' is a calque; 'pushover.net-mu' |
| `CoreMsg_Webhook_Unrecognized` | Itu tidak terlihat seperti URL webhook. Harusnya diawali discord.com/… | Sepertinya itu bukan URL webhook. Harusnya diawali discord.com/api/we… | calque |
| `Shell_Caption_BadHex` | Itu tidak terlihat seperti warna hex. Pakai #rrggbb (mis. #4FE08C). | Sepertinya itu bukan warna hex. Pakai #rrggbb (mis. #4FE08C). | calque |
| `GamesPage_PreSelectThisServerWhen` | Pilih server ini lebih dulu saat kamu meluncurkan semua akun ke serve… | Pilih server ini secara otomatis saat kamu meluncurkan semua akun ke … | 'Pilih ... lebih dulu' reads as 'choose this server first' |
| `GamesPage_StopPreSelectingThisServer` | Berhenti memilih server ini lebih dulu. Kamu akan memilih satu setiap… | Berhenti memilih server ini secara otomatis. Kamu akan memilih sendir… | same |
| `LanguageNotice_Title` | RoRoRo sekarang berbahasa kamu | RoRoRo sekarang pakai bahasamu | 'berbahasa kamu' is not Indonesian |
| `MainWindow_ClickAChipToLaunch` | Klik chip untuk meluncurkan akun ini ke server Roblox akun lain yang … | Klik chip untuk meluncurkan akun ini ke server Roblox tempat akun lai… | 'server Roblox akun lain yang sedang aktif' was ambiguous |
| `WelcomeWindow_ChipsBelowAnAccountClick` | chip di bawah akun — klik salah satu akun lainmu untuk meluncurkan ak… | chip di bawah akun — klik salah satu akun lainmu untuk meluncurkan ak… | same phrase in the tour |
| `MainWindow_LaunchEverySelectedAccountInto` | Luncurkan setiap akun terpilih ke game per-barisnya sendiri, satu per… | Luncurkan setiap akun terpilih ke game yang dipilih di barisnya masin… | 'game per-barisnya sendiri' is a calque |
| `MainWindow_RobloxFlaggedThisAccountRe` | Roblox menandai akun ini. Autentikasi ulang, atau tunggu sampai tenan… | Roblox menandai akun ini. Autentikasi ulang, atau tunggu dulu sampai … | 'tunggu sampai tenang' is odd |
| `MainWindow_SquadLaunchesRouteThisAccount` | Squad Launch mengarahkan akun ini ke server dengan mengikuti anggota … | Squad Launch mengarahkan akun ini ke server dengan mengikuti anggota … | 'verifikasi Roblox mengenai gabung langsung' is literal |
| `MainWindow_StopDiscordAlertsForThis` | Hentikan semua peringatan untuk akun ini, termasuk yang di desktop. P… | Hentikan semua peringatan untuk akun ini, termasuk yang di desktop. T… | 'Pengarahan' and 'pembisuan' are stiff coinages; routing is 'tujuan peringatan' elsewhere |
| `Plugin_Consent_HostEnforced` | RoRoRo menegakkan ini di setiap panggilan. | RoRoRo memberlakukan ini di setiap panggilan. | 'menegakkan' is courtroom register |
| `RobloxAlreadyRunningWindow_RobloxCanStartItselfWith` | Roblox bisa menyala sendiri bersama Windows. Kamu bisa mematikannya d… | Roblox bisa menyala sendiri bersama Windows. Kamu bisa mematikannya d… | 'menangkapnya' is literal for catch |
| `RobloxNotInstalledWindow_StoreEditionFound` | Kamu punya edisi Microsoft Store dari Roblox. RoRoRo butuh yang dari … | Kamu punya Roblox edisi Microsoft Store. RoRoRo butuh yang dari roblo… | 'edisi Microsoft Store dari Roblox' is English word order |
| `SessionHistoryPage_PeakAltsAtOnce` | PUNCAK ALT SEKALIGUS | REKOR ALT SEKALIGUS | 'PUNCAK ALT SEKALIGUS' is word for word |
| `SettingsPage_1GetTheFreeNtfy` | 1. Ambil aplikasi ntfy gratis dari toko aplikasi ponselmu — tanpa aku… | 1. Ambil aplikasi ntfy gratis dari toko aplikasi ponselmu — tanpa aku… | 'pengiriman seadanya' means makeshift, not best-effort |
| `SettingsPage_AServerOnlyYouRead` | Server yang hanya kamu yang membaca. Disimpan terenkripsi di PC ini d… | Server yang hanya dibaca kamu sendiri. Disimpan terenkripsi di PC ini… | 'hanya kamu yang membaca' stacked relative clause |
| `SettingsPage_AWholeNumberOfMinutes` | Bilangan bulat menit dari 1 sampai 1440. Bawaannya 120. | Jumlah menit berupa bilangan bulat dari 1 sampai 1440. Bawaannya 120. | 'Bilangan bulat menit' is not a phrase |
| `SettingsPage_AnAccountEatsMemory` | Sebuah akun menghabiskan memori | Sebuah akun boros memori | 'menghabiskan memori' says it uses it all up; also shorter |
| `SettingsPage_AssignEveryFakeNameAnd` | Beri setiap nama dan avatar palsu pilihan baru. | Acak ulang semua nama dan avatar palsu. | tooltip of 'Acak ulang semua identitas'; the old line was word for word |
| `SettingsPage_HowOftenAnyAlertMayRepeat` | Seberapa sering peringatan apa pun boleh berulang, paling banyak | Maksimal seberapa sering peringatan apa pun boleh berulang | trailing ', paling banyak' is a calque of 'at most' |
| `SettingsPage_HowOftenAtMost` | Seberapa sering, paling banyak | Maksimal seberapa sering | same |
| `SettingsPage_HowOftenAutoRejoinPausedAlertsMay` | Seberapa sering peringatan gabung ulang yang dijeda boleh berulang, p… | Maksimal seberapa sering peringatan jeda gabung ulang otomatis boleh … | same; auto-rejoin term |
| `SettingsPage_HowOftenDropOutAlertsMay` | Seberapa sering peringatan terputus boleh berulang, paling banyak | Maksimal seberapa sering peringatan terputus boleh berulang | same |
| `SettingsPage_HowOftenIdleAlertsMay` | Seberapa sering peringatan diam boleh berulang, paling banyak | Maksimal seberapa sering peringatan idle boleh berulang | same; idle term |
| `SettingsPage_HowOftenMemoryWarningsMay` | Seberapa sering peringatan memori boleh berulang, paling banyak | Maksimal seberapa sering peringatan memori boleh berulang | same |
| `SettingsPage_HowOftenMetricAlertsMay` | Seberapa sering peringatan metrik boleh berulang, paling banyak | Maksimal seberapa sering peringatan metrik boleh berulang | same |
| `SettingsPage_HowOftenRecycleNoticesMay` | Seberapa sering pemberitahuan Recycle boleh berulang, paling banyak | Maksimal seberapa sering pemberitahuan Recycle boleh berulang | same |
| `SettingsPage_KeepRobloxWindowed` | Jaga Roblox tetap berjendela | Pertahankan Roblox dalam mode jendela | 'berjendela' is not used for windowed mode |
| `SettingsPage_KeepRobloxWindowed_2` | Jaga Roblox tetap berjendela. | Pertahankan Roblox dalam mode jendela. | same |
| `SettingsPage_LaunchASquadOneAccount` | Luncurkan squad satu akun per satu waktu | Luncurkan akun squad satu per satu | 'satu akun per satu waktu' is a calque |
| `SettingsPage_LaunchASquadOneAccount_2` | Luncurkan squad satu akun per satu waktu. | Luncurkan akun squad satu per satu. | same |
| `SettingsPage_PairWithTheToggleAbove` | Gabungkan dengan sakelar di atas untuk setelan langsung dari boot ke … | Gabungkan dengan sakelar di atas supaya begitu PC menyala, Roblox lan… | 'setelan langsung dari boot ke Roblox' and 'daftar baris' are literal |
| `SettingsPage_UnmuteAll` | Aktifkan semua | Bunyikan semua | 'Aktifkan semua' lost what is being switched; unmute is 'bunyikan' |
| `SettingsPage_UnmuteEveryMutedAccount` | Aktifkan lagi semua akun yang dibisukan | Bunyikan lagi semua akun yang dibisukan | same |
| `SettingsPage_WorthKnowingWhileRobloxIs` | Perlu tahu: selama Roblox berjalan, temanmu melihat Roblox di profilm… | Perlu diketahui: selama Roblox berjalan, temanmu melihat Roblox di pr… | idiom |
| `Shell_Caption_BurntOrange` | Oranye gosong | Oranye tua | 'gosong' is burnt food |
| `Shell_Friends_SessionExpiredSwitch` | Sesi {0} sudah kedaluwarsa — autentikasi ulang, atau pindah ke teman … | Sesi {0} sudah kedaluwarsa — autentikasi ulang, atau pindah ke daftar… | 'pindah ke teman akun lain' dropped 'list' |
| `Shell_Launch_Dispatched_few` | {1}. {0} klien dikirim. | {1}. {0} klien diluncurkan. | 'dikirim' (sent) is not said of clients |
| `Shell_Launch_Dispatched_many` | {1}. {0} klien dikirim. | {1}. {0} klien diluncurkan. | same |
| `Shell_Launch_Dispatched_one` | {1}. {0} klien dikirim. | {1}. {0} klien diluncurkan. | same |
| `Shell_Launch_Dispatched_other` | {1}. {0} klien dikirim. | {1}. {0} klien diluncurkan. | same |
| `Shell_Msg_AlreadySaved` | {0} sudah tersimpan, jadi masuknya diperbarui. Untuk menjalankan dua … | {0} sudah tersimpan, jadi sesinya diperbarui. Untuk menjalankan dua s… | 'masuknya diperbarui' is not a phrase |
| `Shell_Msg_NoAnchorAccounts` | Tidak ada akun gabung langsung untuk dijadikan jangkar — akun bertand… | Tidak ada akun gabung langsung yang bisa diikuti — akun bertanda berg… | 'dijadikan jangkar' is a literal anchor |
| `Shell_PreWarm_NeverConnected` | Roblox tidak mulai. Pastikan Roblox sudah versi terbaru dan antivirus… | Roblox gagal dimulai. Pastikan Roblox sudah versi terbaru dan antivir… | 'Roblox tidak mulai.' is clipped |
| `Shell_Pref_FinishPhoneSetup` | Selesaikan dulu setelan ponsel di atas — belum ada tujuan untuk mengi… | Selesaikan dulu penyiapan ponsel di atas — belum ada tujuan untuk men… | 'setelan' is a setting, not the setup |
| `Shell_Pref_PushRateLimited` | Layanan push membatasi kecepatan kita. Tunggu semenit; setelannya sen… | Layanan push sedang membatasi permintaan kita. Tunggu semenit; pengat… | 'membatasi kecepatan' is about speed; 'setelannya' |
| `Shell_Pref_TestResult_RateLimited` | {0}: Discord membatasi kecepatan kita. Tunggu semenit; webhook-nya se… | {0}: Discord sedang membatasi permintaan kita. Tunggu semenit; webhoo… | same |
| `Shell_ThemeStatus_OnButNotSaved` | {0} aktif sekarang, tapi RoRoRo tidak bisa mengingatnya{1} Kamu akan … | {0} aktif sekarang, tapi RoRoRo tidak bisa mengingatnya{1} Kamu akan … | 'saat memulai berikutnya' has no subject |
| `Shell_ThemeStatus_UnreadableMany` | RoRoRo tidak bisa membaca {0} file di folder temamu, jadi tidak ada d… | RoRoRo tidak bisa membaca {0} file di folder temamu, jadi tidak ada d… | 'Periksa ... untuk salah ketik' is a calque of 'check for' |
| `Shell_ThemeStatus_UnreadableOne` | RoRoRo tidak bisa membaca {0}, jadi tidak ada di daftar. Periksa untu… | RoRoRo tidak bisa membaca {0}, jadi tidak ada di daftar. Periksa apak… | same |
| `SquadLaunchWindow_SendEveryActiveAccountInto` | Kirim semua akun aktif ke server Roblox yang sama. Server privat: sem… | Kirim semua akun aktif ke server Roblox yang sama. Server privat: sem… | 'tempat dia mendarat' is a literal landing |
| `Shell_Pref_NoServerHelp` | Kamu butuh server Discord sendiri. Gratis, bisa cuma kamu sendiri, da… | Kamu butuh server Discord sendiri. Gratis, isinya boleh cuma kamu sen… | 'Buat satu:' and 'bisa cuma kamu sendiri' are calques; install = instal |

## 4. Grammar and spelling

| Key | Before | After | Why |
|---|---|---|---|
| `JoinByLinkWindow_PasteARobloxGameUrl` | Tempel URL game Roblox atau tautan bagikan server privat. Kami yang c… | Tempel URL game Roblox atau tautan berbagi server privat. Kami yang c… | 'tautan bagikan' is noun + imperative; the compound is 'tautan berbagi' |
| `SettingsPage_HidesNamesAvatarsAndShare` | Menyembunyikan nama, avatar, dan tautan bagikan di dalam RoRoRo. Tida… | Menyembunyikan nama, avatar, dan tautan berbagi di dalam RoRoRo. Tida… | 'tautan bagikan' is noun + imperative; the compound is 'tautan berbagi' |
| `Shell_Join_CouldntResolve` | Tautan bagikan itu tidak bisa diproses. Pastikan itu URL server priva… | Tautan berbagi itu tidak bisa diproses. Pastikan itu URL server priva… | 'tautan bagikan' is noun + imperative; the compound is 'tautan berbagi' |
| `Shell_Join_Resolving` | Memproses tautan bagikan... | Memproses tautan berbagi... | 'tautan bagikan' is noun + imperative; the compound is 'tautan berbagi' |
| `Shell_Join_ShareLink` | tautan bagikan | tautan berbagi | 'tautan bagikan' is noun + imperative; the compound is 'tautan berbagi' |
| `Shell_Join_NotALink` | Sepertinya bukan tautan Roblox. Coba https://www.roblox.com/games/<id… | Sepertinya bukan tautan Roblox. Coba https://www.roblox.com/games/<id… | the closing period was lost after '...'; list reordered so the sentence can end with one. Also 'URL berbagi' |
| `SettingsPage_ThisAppliesToYourWindows` | Ini hanya berlaku untuk akun Windows-mu, dan tidak menjalankan Roblox… | Ini hanya berlaku untuk akun Windows-mu, dan tidak menjalankan Roblox… | bare 'Hapus centang ini' as a sentence subject |
| `Plugin_Health_ClosedAtStartup` | Menutup sendiri tepat setelah dimulai. | Tertutup sendiri tepat setelah dimulai. | 'Menutup sendiri' is transitive with no object |

## 5. Length

| Key | Before | After | Why |
|---|---|---|---|
| `KnownIssuesPage_WhatToDo` | Yang bisa dilakukan | Cara mengatasi | 19 vs 10 |
| `KnownIssuesPage_VersionNotYet` | Berlaku untuk {0} dan yang lebih baru. Kamu memakai {1}. | Berlaku untuk {0} ke atas. Kamu memakai {1}. | 56 vs 36 |
| `Library_Meta_NeverPlayed` | Belum pernah dimainkan | Belum dimainkan | 22 vs 12; matches 'Belum dimainkan akun ini' |
| `MainWindow_MutedNoDiscordAlerts` | ✓ Dibisukan — tidak ada peringatan di mana pun | ✓ Dibisukan — semua peringatan mati | 46 vs 28, a menu item |
| `MainWindow_NoRobloxRunning` | Tidak ada Roblox yang berjalan. | Roblox tidak berjalan. | 31 vs 18, compact strip |
| `Shell_Caption_DeepTeal` | Hijau kebiruan tua | Toska tua | 18 vs 9; 'toska' is the everyday word for teal |
| `Shell_History_MostPlayed` | paling sering dimainkan: {0} | paling sering: {0} | 28 vs 16 |
| `Shell_Msg_FlaggedLeftStopped` | {0} tidak diluncurkan: tidak ada yang bisa mereka ikuti yang sedang d… | {0} tidak diluncurkan: tidak ada yang bisa diikuti di dalam game. | 82 vs 54 |
| `WebView2NotInstalledWindow_LearnMore` | Pelajari lebih lanjut | Selengkapnya | 21 vs 10, a button; the standard short form |

## 6. Sentence fragments

| Key | Before | After | Why |
|---|---|---|---|
| `WelcomeWindow_ButtonAtTheBottomLeft` | tombol di kiri bawah — mengecil jadi strip kecil yang hanya menampilk… | adalah tombol di kiri bawah — mengecil jadi strip kecil yang hanya me… | follows the bold label 'Ringkas'; 'Ringkas tombol di kiri bawah' did not parse (Spanish solved it the same way) |

## 7. Third-party UI names

| Key | Before | After | Why |
|---|---|---|---|
| `RobloxAlreadyRunningWindow_ChooseQuitRobloxThenHit` | Pilih Keluar dari Roblox — lalu tekan Coba lagi | Pilih Quit Roblox — lalu tekan Coba lagi | Roblox's tray menu label in Indonesian is not known to me; English kept so the user can match it |

## Terminology settled

| Concept | Chosen term | Note |
|---|---|---|
| Launch As | Luncurkan Sebagai | Title case as in the source, so the name is visible inside a sentence. |
| Launch multiple | Luncurkan banyak | The main-window button; 'Peluncuran ganda' removed from 4 keys. |
| Squad Launch, Recycle, Multi-Instance | English | 'multi-instance' lower case where the source has it lower case. |
| Library | Pustaka | Already consistent. |
| Favourites | Favorit | Already consistent. |
| Recent (games) | Baru dimainkan | Was 'Terbaru' in both halves; that reads as newest. |
| Alerts / notices / notification | Peringatan / pemberitahuan / notifikasi | Already consistent. |
| Autostart | Mulai otomatis | Only one half uses it; consistent. |
| Silent (alert sound) | Senyap | Both halves agree. |
| Re-authenticate | Autentikasi ulang | Kept apart from 'Sign in again' = 'Masuk lagi', which the source also keeps apart. |
| idle | idle | Loanword in every key. 'diam' removed (7 keys): 'peringatan diam' reads as silent alert. |
| session | sesi | Already consistent. |
| private server | server privat | Already consistent. |
| default / default game | bawaan / game bawaan | Already consistent. |
| tray | baki sistem | 'ikon baki' completed to 'ikon baki sistem' in 4 keys. |
| join / rejoin / auto-rejoin | gabung, bergabung / gabung lagi / gabung ulang otomatis | 'masuk' is kept for sign in and for landing in a game. |
| In batches (row dot) | Ikut batch | Was 'Bertahap' on the button and 'Dalam batch' in the tour. |
| clan | klan | Was 'clan' in one half. |
| Discord presence | Status Discord | Was 'Presence Discord' in one half. |
| Stop (button) | Hentikan | English 'Stop' removed from 2 sentences. |
| test (send test) | tes | 'uji' removed from 4 keys. |
| install | instal, terinstal | 'pasang' kept only for hardware ('RAM terpasang'). |
| Reset name | Setel ulang nama |  |
| share link | tautan berbagi | Was 'tautan bagikan' in both halves. |
| streak | streak | Was 'runtunan' in one half. |
| Total uptime (History) | waktu aktif | 'Tanda uptime' is kept for the uptime-mark alert. |
| Pushover key | user key, key | 'kunci' is the multi-instance lock in this app. |
| unmute | bunyikan |  |
| Units | hari (spelled out), j, m, mnt, dtk | '{0} hari', '{0}j {1}m', 'idle {0}m', '{0} mnt', '{0} dtk', '{0} jam lalu'. 'hr' and 'd' removed. |

## Script findings (findings-id.json)

- Fixed: `KnownIssuesPage_VersionNotYet`, `KnownIssuesPage_WhatToDo`, `Library_Meta_NeverPlayed`, `Shell_History_MostPlayed`, `Shell_Msg_FlaggedLeftStopped`.
- Left, same as English on purpose: Sideload, Total, Place ID / Place / place (Roblox's own term, matches 'place id' in the input hints), Desktop, Server, Online, Offline, Robux, user key, `idle {0}m`.
- Left, long but not in fixed space: `Shell_Fact_Hidden` (accessible name only), `Shell_Status_Reauthenticated` ('Autentikasi ulang berhasil.', 27 vs 17; no shorter form keeps the term).
- `SettingsPage_Startup` left as 'Startup': see below.

## Not settled, for a native speaker with the apps open

- **Discord's Indonesian menu names.** 'Pengaturan Server', 'Integrasi', 'Webhook', 'Webhook Baru', 'Salin URL Webhook' and 'Buat Sendiri' are what I believe Discord shows, and both halves use the same names, but I could not check a live Indonesian client. Keys: `Shell_Pref_NoServerHelp`, `CoreMsg_Webhook_ChannelLink`, `CoreMsg_Webhook_ServerInvite`, `CoreMsg_Webhook_Unrecognized`. If any is wrong, put the English name back.
- **Roblox's own labels.** 'Quit Roblox' (tray menu, now English in `RobloxAlreadyRunningWindow_ChooseQuitRobloxThenHit`), 'Invisible' and 'Configure Server' are left in English because I do not know what the Indonesian Roblox client shows.
- **idle.** I kept the loanword. The alternative is 'tidak aktif', but 'peringatan tidak aktif' reads as 'the alert is off'.
- **'Baru dimainkan' is 14 characters against 6 for 'Recent'.** It is one character longer than the sibling chip 'Server privat', so it should fit, but the chip, the list column and the panel heading want a look. Fallback: 'Terakhir'.
- **'Luncurkan Sebagai' is 17 characters against 9** on the row button (`MainWindow_LaunchAs`). No shorter form keeps 'as'.
- **'Masalah Roblox yang diketahui' is 29 characters** in the nav rail and Tools menu (the Spanish is also 29). Left.
- **'Startup'** is left in English in `SettingsPage_Startup`, `MainWindow_StartupAccountsAlertsDiscordAnd` and `Shell_Pref_CouldntUpdateStartup`. Indonesian Windows users know the word; 'Saat mulai' is the alternative.
- **'Privasi gabung mati'** (`Shell_Friends_JoinPrivacyOff`, `Shell_Msg_CantFollow`) carries the source's own ambiguity: it can read as 'privacy is switched off'. Left, since the Spanish does the same.
- **'Pengaturan' where the source says 'Preferences'** (`Shell_Pref_Title`, `WelcomeWindow_ClosingXMinimizesToTray`). The tray item the tour points at is 'Pengaturan...', so I matched it. Spanish kept a separate word.
- **'klan' or 'clan'.** Localised games use 'klan'; chat uses both. One word now, either would do.
- **'Tanda uptime'** for uptime marks is as opaque as the English. Left.
- **'Luncurkan banyak'** is kept as the button label because it is the one already on the button; 'Luncurkan beberapa' is the other candidate.
