# Faz 2 — Oyun uyumluluk modu

**Sürüm:** v0.7.0
**Durum:** Bekliyor

## Amaç
Anti-cheat kullanan bir oyun ya da hizmet başlayınca Ferrydpi, seçilen eylemi kendiliğinden uygular (WinDivert'i devreden çıkar ya da güvenli moda geç). Oyun kapanınca önceki duruma döner.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/GameCompat/ProcessWatcher.cs`, `AntiCheatCatalog.cs`, `GameCompatController.cs`
- `strategies/strategies.json` zarfına `antiCheat` listesi (uzaktan güncellenebilir, imzalı)
- `src/Ferrydpi.App/Views/SettingsView` — Oyun uyumluluğu bölümü

## Adımlar
- [ ] Anti-cheat kataloğu: süreç ve servis adları (ör. `vgc` / `vgk` Vanguard, FACEIT `faceit.exe` / `FACEITService`, `EasyAntiCheat*.exe`, BattlEye `BEService*.exe`, ESEA, Ricochet). Uzak listede güncellenebilir; uygulama sırasında güncel adlar doğrulanır.
- [ ] `ProcessWatcher`: WMI `Win32_ProcessStartTrace` / `StopTrace` (yönetici gerektirir; servis ya da yönetici UI'da çalışır). WMI kullanılamazsa 5 sn aralıklı hafif sorgulamaya düşer.
- [ ] Kurulu sürücü tespiti: `vgk` gibi açılışta yüklenen anti-cheat sürücüleri varsa uygulama bunu baştan bilir ve kullanıcıya önerir.
- [ ] Eylemler (ayar, katalog girdisi başına değiştirilebilir): Güvenli moda geç / Motoru durdur ve sürücüyü kaldır / Sadece uyar. Eylem öncesi motor durumu kaydedilir; son anti-cheat süreci kapanınca 10 sn bekleyip geri dönülür.
- [ ] Kullanıcı kendi oyun exe'sini listeye ekleyebilir.
- [ ] Bildirim: "FACEIT açıldı, güvenli moda geçildi (yalnızca mesajlar)".
- [ ] Testler: başlama/bitme olayları, çoklu anti-cheat, eski duruma dönüş.

## Kabul kriterleri
- Katalogdaki bir süreç adıyla sahte bir exe çalıştırılınca seçili eylem 5 sn içinde uygulanıyor; kapanınca eski duruma dönülüyor.
- "Motoru durdur ve sürücüyü kaldır" sonrası WinDivert servisi sistemde yok.

## Notlar
- Bu mod mavi ekran riskini azaltır ama sıfırlamaz. SSS'te bu açıkça yazılır.
