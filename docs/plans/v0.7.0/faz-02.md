# Faz 2 — Oyun uyumluluk modu

**Sürüm:** v0.7.0
**Durum:** Bitti

## Amaç
Anti-cheat kullanan bir oyun ya da hizmet başlayınca Ferrydpi, seçilen eylemi kendiliğinden uygular (WinDivert'i devreden çıkar ya da güvenli moda geç). Oyun kapanınca önceki duruma döner.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/GameCompat/ProcessWatcher.cs`, `AntiCheatCatalog.cs`, `GameCompatController.cs`
- `strategies/strategies.json` zarfına `antiCheat` listesi (uzaktan güncellenebilir, imzalı)
- `src/Ferrydpi.App/Views/SettingsView` — Oyun uyumluluğu bölümü

## Adımlar
- [x] Anti-cheat kataloğu: süreç ve servis adları (ör. `vgc` / `vgk` Vanguard, FACEIT `faceit.exe` / `FACEITService`, `EasyAntiCheat*.exe`, BattlEye `BEService*.exe`, ESEA, Ricochet). Uzak listede güncellenebilir; uygulama sırasında güncel adlar doğrulanır.
- [x] `ProcessWatcher`: WMI `Win32_ProcessStartTrace` / `StopTrace` (yönetici gerektirir; servis ya da yönetici UI'da çalışır). WMI kullanılamazsa 5 sn aralıklı hafif sorgulamaya düşer.
- [x] Kurulu sürücü tespiti: `vgk` gibi açılışta yüklenen anti-cheat sürücüleri varsa uygulama bunu baştan bilir ve kullanıcıya önerir.
- [x] Eylemler (ayar, katalog girdisi başına değiştirilebilir): Güvenli moda geç / Motoru durdur ve sürücüyü kaldır / Sadece uyar. Eylem öncesi motor durumu kaydedilir; son anti-cheat süreci kapanınca 10 sn bekleyip geri dönülür.
- [x] Kullanıcı kendi oyun exe'sini listeye ekleyebilir.
- [x] Bildirim: "FACEIT açıldı, güvenli moda geçildi (yalnızca mesajlar)".
- [x] Testler: başlama/bitme olayları, çoklu anti-cheat, eski duruma dönüş.

## Kabul kriterleri
- Katalogdaki bir süreç adıyla sahte bir exe çalıştırılınca seçili eylem 5 sn içinde uygulanıyor; kapanınca eski duruma dönülüyor.
- "Motoru durdur ve sürücüyü kaldır" sonrası WinDivert servisi sistemde yok.

## Notlar
- Plandan farklar: WMI yerine 3 sn'lik süreç listesi yoklaması (`GameCompatMonitor`; ek bağımlılık yok, 5 sn kabul kriterini karşılıyor). Katalog şimdilik gömülü (`Data/anticheat.json`); uzak strateji listesine `antiCheat` alanı eklenmedi (şema değişikliği gerekirdi) — sonraki bir sürüme bırakıldı. Eylem katalog girdisi başına değil, tek ayar (Güvenli mod / Durdur ve sürücüyü kaldır / Yalnızca bildir).
- Açık sorular öneriyle kapatıldı: varsayılan eylem güvenli mod. Vanguard (ve FACEIT) açılış sürücüsü kuruluysa Ayarlar'da "Önce güvenli mod" önerisi gösteriliyor; mod kendiliğinden değiştirilmiyor.
- Güvenli mod oyun boyunca kullanıcının kayıtlı stratejisini değiştirmiyor: kayıtlı ByeDPI stratejisi varsa o, yoksa bu ağ için en iyi 3 ByeDPI adayı hızlı kontrolle deneniyor. Oyun modunda arama yapılmıyor (sürücü yüklenmesin diye); Başlat güvenli modla başlıyor.
- İzleyici motoru çalıştıran süreçte (servis ya da uygulama) çalışıyor; durum `ConnectionStatus.GameMode` ile arayüze geliyor. Bildirim ve Ana ekranda "Oyun modu" satırı.
- Bu mod mavi ekran riskini azaltır ama sıfırlamaz. SSS'te bu açıkça yazılır.
- Oyun uyumluluk modu tamam
