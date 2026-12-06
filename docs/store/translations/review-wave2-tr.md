# Turkish (tr) review notes

172 keys changed out of 1,294. `review/tr-fixes.json` holds only those keys. Every fix keeps the
English format tokens, product nouns, line breaks, edge spaces and end punctuation (checked by
script against all three parts; the unchanged catalog was already clean on those points).

Counts: wrong meaning 29, one concept two terms 85, register and naturalness 37, grammar 2,
length 8, sentence fragments 8, third-party UI names 3.

## 1. Wrong meaning (29)

| Key(s) | Before | After | Why |
|---|---|---|---|
| `CoreMsg_Compat_Banner`, `_UpdatedTo`, `_DowngradedTo` | "Roblox {0} {1}." with "güncellendi, sürüm" / "düşürüldü, sürüm" | "Roblox {1} sürümüne {0}." with "güncellendi" / "düşürüldü" | The guessed slot order produced "Roblox güncellendi, sürüm 0.7". Now reads "Roblox 0.7 sürümüne güncellendi." for both verbs, no suffix on a token. |
| `SettingsPage_OpenTheDashboard` | Panoyu aç | Paneli aç | "Pano" is the Windows clipboard. The other half already calls the Pushover dashboard "panel". |
| `MainWindow_ClickAChipToLaunch`, `WelcomeWindow_ChipsBelowAnAccountClick` | "bir etikete tıkla", "çipler" | "o hesabın düğmesine tıkla", "düğmeler" | The follow chips were called "etiket", which is the catalog's word for account tags, and "çip" (a microchip). |
| `Library_Chip_Recent`, `Library_Kind_Recent` | Son | Son oynananlar / Son oynanan | "Son" alone reads "End". Matches the panel heading "SON OYNANAN" and the two strings that already say "Son oynananlar". |
| `Shell_Export_SavedBody` | senin gibi giriş yapabilir | senin yerine giriş yapabilir | "sign in as you", not "sign in like you do". |
| `Shell_Leftover_Found` | Multi-Instance sorun değil | Multi-Instance'ta sorun yok | Said "Multi-Instance is not the problem"; the English says it is working. |
| `Shell_Leftover_Windowless_*` (4) | penceresiz {0} artık Roblox işlemi | geride kalmış penceresiz {0} Roblox işlemi | "artık" before a noun reads "now/any more". |
| `Shell_Status_Limited` | yeniden yakala ya da bekle | yeniden giriş yap ya da bekle | "Re-capture" is the sign-in; "yakala" means nothing to a user. |
| `MainWindow_HoldingYourOtherAccountsUntil` | Diğer hesapların bitene kadar bekletiliyor | Güncelleme bitene kadar diğer hesapların bekletiliyor | Read as "until your other accounts finish". |
| `PluginsPage_EachPluginRunsInIts` | yalnızca verdiğin yetkileri görür | yalnızca izin verdiğin şeyleri görür | It sees what you grant, not the grants. |
| `Shell_Msg_FollowingFromSource` | Takip ediliyor: {0} (kaynak: {1}) | {1} hesabı takip ediyor: {0} | "kaynak" hid who follows whom. |
| `SettingsPage_RobloxRemembersFullscreenFromLast` | "Bir çökme ya da ... Alt+Enter, sonraki istemci ..." | "... bir Alt+Enter yeter, sonraki istemci ..." | Sentence had no verb linking the cause to the result. |
| `Shell_Friends_JoinPrivacyOff`, `Shell_Msg_CantFollow` | Katılma gizliliği kapalı | Katılmaya kapalı | "Privacy off" reads as "open to everyone", the opposite of the state. |
| `Shell_ThemeStatus_OnButNotSaved` | RoRoRo bunu hatırlayamadı | RoRoRo bu seçimi kaydedemedi | Literal "could not remember". |
| `MainWindow_Skipped`, `WelcomeWindow_Skipped` | Atlandı | Atlanır | The dot shows a standing setting, not a past event. |
| `DpapiCorruptWindow_YourSavedAccountsCanT` | hesapların bu PC'de açılamıyor | hesaplarının kilidi bu PC'de açılamıyor | "unlocked" was dropped; the window title has it. |
| `MainWindow_AddGamesFromToolsGames` | Kitaplık'tan ekle | Kitaplık'ta ekle | Add in the Library, not from it. |
| `MainWindow_JoinViaFriendChallengeProne` (2) | doğrulama isteyen hesap | doğrulamaya takılan hesap | The account gets challenged; it does not ask for verification. |
| `CoreMsg_Pushover_WebhookUrl` | "{0}, pushover.net'ten ..." | "Buraya gereken {0}, pushover.net'ten ..." | {0} is a lower-case noun ("kullanıcı anahtarı"); it opened a sentence. |
| `SettingsPage_PointYourPhoneCameraAt` (grammar) | Taratan herkes | Bu kodu okutan herkes | "taratan" is "whoever has it scanned"; the idiom for QR is "okutmak". |

## 2. One concept, one term (85)

Terminology chosen (concept, term):

| Concept | Term | Changed |
|---|---|---|
| Launch As | Hesapla başlat | The English "Launch As" left in `Shell_DefaultGameTooltip_Set`. |
| Launch multiple (button) | Çoklu başlat | `Shortcut_LaunchMultiple`, two Welcome strings said "Çoklu başlatma". `Shell_Launch_VerbMultiple` stays "Çoklu başlatma tamamlandı" (a sentence, not the label). |
| Re-authenticate | Yeniden giriş yap | 17 keys (18 with "re-capture" in `Shell_Status_Limited`). "Yeniden doğrula" collided with "Doğrulama gerekli" (Roblox's own check), whose cure is a different button. Noun: "yeniden giriş". Done: "Yeniden giriş yapıldı." |
| Session expired | Oturum süresi doldu | "Oturum doldu" / "oturumu doldu" in badges and banners. |
| Quit (label) | Çıkış | `DpapiCorruptWindow_Quit` was "Çık"; tray already "Çıkış". Verb phrases stay "çık" ("RoRoRo'dan çık", "Çık ve güncelle"). The two "X minimizes to tray" lines now name the tray item. |
| Dismiss | Gizle | No change. "Kapat" would read as "turn the alert off" in this app. |
| Compact / Expand / compact mode | Daralt / Genişlet / kompakt mod | No change, already consistent. |
| Plugin capability | yetki | No change. |
| Passphrase, password | parola | No change ("şifre" would collide with "şifrele" = encrypt). "Confirm passphrase" is now "Parolayı onayla". |
| Settings › Appearance | Ayarlar › Dil ve Görünüm | `LanguageNotice_Body` now matches `SettingsPage_Appearance` exactly. |
| Time units | g, sa, dk, sn | No change, consistent in both halves. |
| token | token | Four keys said "jeton". |
| Drop-out alerts | düşme uyarıları | Four keys said "bağlantı kopma". |
| Auto-rejoin paused | otomatik yeniden katılma duraklar / duraklatma uyarıları | Two keys said "durur" / "durdu". |
| Mute | sessize al | Three keys said "sustur". |
| Button outline | düğme çerçevesi | One key said "dış çizgi". |
| Reroll | yenile | One key said "yeniden oluştur". |
| Roblox instances | Roblox istemcileri | One key said "örnekleri". |
| squad (lower case) | ekip | Four keys said "Squad" / "Squad'ı". Squad Launch stays English. |
| Verification prompts | doğrulama istekleri | One key said "ekranları". |
| place id, Place {0} | oyun ID'si, Oyun {0} | 12 keys; one half had "yer kimliği" / "Yer {0}", the other "place id". Roblox ID is "Roblox ID'si". |
| Installed RAM | Takılı RAM | "Yüklü" in one half, "kurulu" in the other; this is the Windows Settings wording. |
| Runtime | çalışma zamanı | Two keys said "runtime"; the WebView2 dialog already had Microsoft's term. |
| In batches / Skipped | Toplu / Atlanır | Main window said "Gruplar halinde", Welcome said "Toplu". Batches are "toplu başlatmalar". |
| Uptime | toplam süre | Integrity note (4) follows the shortened badge. |
| Limited | kısıtlı | "sınırlı" in one clause. |
| Clear a default / the main | kaldır | Three keys said "temizle". |
| Dispatched | başlatıldı | Four keys said "gönderildi". |
| Test my phone, Reset to auto | Telefonumu test et, Otomatiğe sıfırla | Hints named the buttons with different words. |
| Idle, tray, Library, Favourites, Alerts, Autostart, private server, default game | boşta, (sistem) tepsi(si), Kitaplık, Favoriler, Uyarılar, Otomatik başlat, özel sunucu, varsayılan oyun | No change, consistent. |

## 3. Register and naturalness (37), grammar (2)

Literal or stiff phrasing rewritten, meaning unchanged. The main ones:

| Key | After | Why |
|---|---|---|
| `LanguageNotice_Body` | Sistem dilini otomatik olarak kullanır. ... | "izler" (watches) for "follows". Same in `SettingsPage_FollowThePaceAbove`. |
| `SettingsPage_AlertColumnHowOften`, `_HowOftenAtMost` | En kısa aralık / En kısa tekrar aralığı | "En sık aralık" is not Turkish. |
| `Shell_Status_InGameNamed`, `_Age` | Oyunda: {0} | "{0} içinde" is a calque of "In {0}". |
| `Library_Pulse_Updated` | güncelleme: {0} | "Mar 2023 güncellendi" needed a case suffix on the token. |
| `Shell_Squad_Added` | " · {0} eklendi" | Was "eklendi 2 gün önce", inverted. |
| `KnownIssuesPage_CheckFailed` | Kontrol edilemedi ({0}). ... | "{0} saatinde" is stiff and breaks if the token carries a date. |
| `SquadLaunchWindow_CarefulModeLandAccountsOne`, `SettingsPage_RecycleClosesAClientAnd` | "hesaplar tek tek girsin", "geri döndürür" | "sok" / "geri sokar" is crude for a UI label. |
| `Shell_Pref_PushRateLimited`, `Shell_Pref_TestResult_RateLimited` | ... şu an isteklerimizi sınırlıyor. | "bizi hız sınırına takıyor" is a calque. |
| `Shell_MultiInstance_FpsCapMismatch`, `SettingsPage_EachAccountFinishesLandingIn`, `SettingsPage_PairWithTheToggleAbove`, `MainWindow_ShrinkToASmallOps`, `Shell_Pref_NoThemeChoice` | rewritten | Machine-sounding sentence order. |
| `Diag_Label_OS` | İşletim sistemi | "İS" is not an abbreviation Turkish users read. |
| `EdgeRemediationWindow_YourTheme`, `RenameWindow_ResetToOriginal`, `SessionHistoryPage_SinceHistoryBegan` | Senin teman / Orijinal ada dön / ilk kayıttan beri | "Temanın hali", "Aslına sıfırla", "geçmiş başladığından beri". |
| `Shell_Theme_Desc_Midnight` (grammar) | Brand temasından ... | "Brand'dan" breaks vowel harmony (read "brend"). |

Also touched: `AboutPage_RunMultipleRobloxClientsSide`, `MainWindow_LaunchEverySelectedAccountInto`,
`MainWindow_LaunchYourMainAccountInto`, `MainWindow_ReplayTheFirstRunTour`, `SettingsPage_1GetTheFreeNtfy`,
`SettingsPage_HowOftenAtMostHint`, `SettingsPage_AssignEveryFakeNameAnd`, `SettingsPage_GetToldWhenSomethingHappens`,
`SettingsPage_IdleInvisibleHint`, `SettingsPage_KeepRobloxWindowed` (2), `SettingsPage_AWholeNumberOfMinutes`,
`Shell_Headroom_BodyMany`, `WelcomeWindow_SignInToRobloxCom`, `WelcomeWindow_StarNextToARow`,
`WelcomeWindow_TheColoredSwatchNextTo`.

## 5. Length (8)

| Key | Before | After |
|---|---|---|
| `SessionHistoryPage_PeakAltsAtOnce` | AYNI ANDA EN ÇOK YAN HESAP (26) | AYNI ANDA EN ÇOK HESAP (22) |
| `SessionHistoryPage_TotalUptime` | TOPLAM AÇIK SÜRE (16) | TOPLAM SÜRE (11) |
| `JoinRequestWindow_RobloxChecksAccessServerSide` | ROBLOX ERİŞİMİ SUNUCU TARAFINDA KONTROL EDER (44) | ERİŞİMİ ROBLOX SUNUCUSU DENETLER (31) |
| `Shell_Health_Limited` | Roblox tarafından kısıtlı (25) | Roblox kısıtladı (16) |
| `Library_By` | {0} tarafından | Yapan: {0} |
| `Shell_Friends_LauncherHint` | 72 chars | Birini takip et, {0} hesabı onun sunucusuna girsin. |
| `Shell_Friends_ViewOthers` | {0} hesabının arkadaşlarını gör | Arkadaşlarını gör: {0} |
| `Shell_Pref_PostsTo` | Gönderilen yer: #{0}, sunucu: {1}. | #{0} kanalına gönderir ({1}). |

Findings left alone on purpose: `Plugin_Restarted` (status banner, natural), `Shell_Export_NothingTitle`
and `Shell_Pref_NothingToExportTitle` (dialog titles, room to spare), `Diag_Channel_Sideload` and
`Shell_Fact_Robux_Name` (identical to English is correct).

## 6. Sentence fragments (8)

| Sequence | Now reads |
|---|---|
| `MainWindow_Follow_2` + [name] + `MainWindow_IntoTheirServer` | Takip et [ad] ve sunucusuna gir (reads with or without a name between) |
| `WelcomeWindow_WelcomeTo` + [RoRoRo] | Hoş geldin, burası RoRoRo (was "Hoş geldin RoRoRo", which greets RoRoRo) |
| `WelcomeWindow_TheDotLabeled` + [Toplu / Atlanır] + `WelcomeWindow_TogglesWhetherThisAccountJoins` | Yanında Toplu / Atlanır yazan nokta — bu hesabın ... değiştirir. (was "Etiketli nokta Toplu ...", noun before its label) |
| `WelcomeWindow_ClickThe` + [^] + `WelcomeWindow_InTheSystemTrayAnd` | Sistem tepsisindeki ^ simgesine tıkla ve RoRoRo'yu dışarı sürükle, böylece hep görünür kalır. |
| `CookieCaptureWindow_YourPasswordGoesOnlyTo` + [roblox.com] + `CookieCaptureWindow_OverHttpsInsideThisEmbedded` | Parolan yalnızca roblox.com adresine gider; HTTPS üzerinden, ... |

`Shell_Leftover_Connector` (" ve ") and `Shell_ThemeStatus_MoreNames` (" ve {0} tane daha") are kept
as they are. Joined: "öncesinden kalan 2 açık Roblox penceresi ve geride kalmış penceresiz 1 Roblox
işlemi" and "a.json, b.json ve 3 tane daha". Turkish takes no comma before "ve", so the leading
space instead of ", " is right; the edge-space finding is a false alarm for both.

## 7. Third-party UI names (3)

| Key | After | Why |
|---|---|---|
| `Shell_Pref_NoServerHelp` | "Kendim Oluşturayım" (Create My Own) | Discord's Turkish label is "Kendim Oluşturayım", not "Kendim Oluştur". English kept in brackets because I am confident, not certain. |
| `RobloxAlreadyRunningWindow_ChooseQuitRobloxThenHit` | Quit Roblox'u (Roblox'tan çık) seç, ... | I do not know what Roblox's tray menu shows in Turkish, so the English item is named with a gloss. |
| `CookieCaptureWindow_IfThePageIsBlank` | Sayfa boşsa F5 ile yeniden yükle. | The Reload button's label is not in the catalog; naming the key works whatever it shows. |

Kept as the translator wrote them, and I am confident they match Discord's Turkish UI: Sunucu
Ayarları, Entegrasyonlar, Webhook'lar, Yeni Webhook, Webhook URL'sini Kopyala.

## Not settled: a native speaker with the app open should look

1. **"Hesapla başlat" / "Hesapla oyna".** "Hesapla" is also the imperative "Calculate", a very common
   button word, so the label can be misread for a second. Kept because it is consistent and reads
   right in an account list. The alternative is "Hesabı başlat" (13 chars).
2. **Re-authenticate and "Sign in again" are now the same words** ("Yeniden giriş yap"). The badge
   `Shell_Health_SignInAgain` therefore names the button that cures it, and its accessible name
   reads the phrase twice. Acceptable, but it is a merge of two English terms.
3. **"oyun ID'si" for place id.** Spanish translated the term ("ID de lugar"); I chose the word
   Turkish players use over "yer kimliği" or English "Place ID". If the team wants Roblox's own
   term visible, swap to "Place ID" in the 12 keys.
4. **Discord "Kendim Oluşturayım"** and the five menu names above: verify against a Turkish Discord client.
5. **Roblox's own Turkish labels**: the tray item "Quit Roblox" and the status "Invisible"
   ("Görünmez" in `SettingsPage_IdleInvisibleHint`).
6. **Fragment order.** The five sequences above were fixed from the key names and notes, without
   the XAML. Check each on screen, mainly `MainWindow_Follow_2` + `MainWindow_IntoTheirServer`.
7. **"Çalışma işaretleri" (uptime marks)** is understandable but vague; "Çalışıyor sinyali" may be
   clearer. Left alone: 10 keys, consistent.
8. **`Badge_Available` "MEVCUT"** can read as "already present". "YÜKLENEBİLİR" is clearer and 3 chars longer.
9. **Em-dashes.** Chunks 5 and 6 keep the English " — " in about 40 strings; chunks 1 to 4 replaced
   it with a period, comma or colon. Both read fine; not normalised.
10. **`Library_Chip_Recent` "Son oynananlar"** is 14 chars against 6 in English (same width as the
    "Özel sunucular" chip beside it). Check that the chip row fits.
