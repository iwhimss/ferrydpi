# v0.1.0 — Çekirdek: zapret ile Discord

**Durum:** Uygulanıyor <!-- Planlanıyor / Onaylandı / Uygulanıyor / Test bekliyor / Tamamlandı -->
**Başlangıç:** 2026-12-10
**GDD'den seçilen sistem(ler):** zapret motor yönetimi, Discord profili, Strateji bulucu, Ana ekran, Loglama + log ekranı, Çoklu dil (TR/EN), Sistem tepsisi (temel), Sürücü temizleme, Operatör (ASN) algılama, Tanı raporu

## Amaç
Teknik bilgisi olmayan bir kullanıcı taşınabilir zip'i açıp Ferrydpi'yi çalıştırdığında, uygulama kendi bağlantısında çalışan bir zapret stratejisini otomatik bulur. Tek tuşla Discord'un mesaj ve ses trafiğini açar. Durumu anlaşılır şekilde gösterir, iyi log tutar ve sorun olursa tanı raporu üretir. Bu sürüm, arkadaş ağındaki beta testlerin ilk turu için GitHub'da pre-release olarak yayınlanır.

## Kapsam
### Yeni özellikler
- [ ] Sürüm bilgisini güncelle (0.1.0).
- [ ] Çözüm iskeleti: WPF uygulaması, Core kütüphanesi, test projesi, CI (faz 1)
- [ ] Ayarlar, veri klasörü, seviyeli log + maskeleme, TR/EN yerelleştirme (faz 1)
- [ ] Motor ikilisi hattı: sabit sürüm + SHA256 kilidi, lisans bildirimleri (faz 2)
- [ ] zapret motor yönetimi + WinDivert durum/temizlik + çakışma algılama (faz 3)
- [ ] Profil ve strateji veri modeli, Discord profili, gömülü strateji listesi (faz 4)
- [ ] Erişim testleri (web, gateway, ses) + strateji bulucu + strateji hafızası (faz 5)
- [ ] Operatör (ASN) algılama + tanı raporu (faz 6)
- [ ] Arayüz: tema, hareket, ikonlar, tüm v0.1 ekranları, ilk açılış (faz 7)
- [ ] Sistem tepsisi + uygulama yaşam döngüsü + yetim süreç kurtarma (faz 8)
- [ ] Paketleme (taşınabilir zip) + sürüm sonu (faz 9)
### Sorunlar
- [ ] —
### Stil değişiklikleri
- [ ] DESIGN.md token'larının ilk uygulaması (faz 7)

## Fazlar
| # | Faz | Durum | Detay |
|---|-----|-------|-------|
| 1 | Çözüm iskeleti ve altyapı | Bitti | `faz-01.md` |
| 2 | Motor ikilisi hattı ve lisanslar | Devam ediyor | `faz-02.md` |
| 3 | zapret motor yönetimi | Bekliyor | `faz-03.md` |
| 4 | Profil ve strateji modeli | Bekliyor | `faz-04.md` |
| 5 | Erişim testleri ve strateji bulucu | Bekliyor | `faz-05.md` |
| 6 | Operatör algılama ve tanı raporu | Bekliyor | `faz-06.md` |
| 7 | Arayüz | Bekliyor | `faz-07.md` |
| 8 | Sistem tepsisi ve yaşam döngüsü | Bekliyor | `faz-08.md` |
| 9 | Paketleme ve sürüm sonu | Bekliyor | `faz-09.md` |

<!-- Durum: Bekliyor / Devam ediyor / Bitti -->

## Mimari özet (bu sürümde kurulan iskelet)
- `src/Ferrydpi.Core`: UI'dan bağımsız tüm iş mantığı (motorlar, testler, strateji bulucu, ayarlar, log, tanı). v0.3'te servis de bu kütüphaneyi kullanacak, bu yüzden WPF'e bağımlılığı olmayacak.
- `src/Ferrydpi.App`: WPF + MVVM (CommunityToolkit.Mvvm). Yönetici manifest'i burada.
- `tests/Ferrydpi.Core.Tests`: xUnit.
- Veri klasörü: `%ProgramData%\Ferrydpi` (ayarlar, loglar, strateji hafızası). Exe'nin yanında `portable.flag` varsa `<exe>\data`. v0.3'teki servis SYSTEM hesabıyla aynı veriye erişebilsin diye ProgramData seçildi.

## Açık sorular
- Yok. Aşağıdaki sorular 2026-12-10'da kullanıcı onayıyla karara bağlandı.

## Karara bağlananlar (2026-12-10)
- **Ses testi yöntemi:** Faz 5'in ilk adımı araştırma. Denenecekler: ses sunucusuna IP discovery paketi, `discord.media` uçlarına UDP/QUIC erişimi. Güvenilir bir yol çıkmazsa ses durumu "doğrulanamadı" gösterilir ve kullanıcıdan Discord'da bir sesli kanala girip "çalıştı / çalışmadı" onayı istenir. Bu onay strateji hafızasına yazılır.
- **Pencere kapatma:** Kapat (X) tepsiye küçültür; bu ilk seferde bir kez bildirilir. Çıkış tepsi menüsünden yapılır ve motoru durdurur. Ayarlardan "Çık" davranışı seçilebilir.
- **ASN servisi:** RIPEstat (RIPE NCC, anahtarsız). Bu servise kullanıcının genel IP'si gider. Ayarlardan kapatılabilir; kapalıyken operatör "bilinmiyor" sayılır.
- **Engelsiz bağlantı:** Discord motor olmadan zaten açıksa "Engel yok, motor gerekmiyor" gösterilir. Kullanıcı yine de başlatmak isterse izin verilir.

## Notlar
- winws, Windows'ta `cygwin1.dll` ile gelir (LGPLv3). Bu dosya da THIRD_PARTY_NOTICES'a girer.
- Kullanılacak NuGet paketleri ve lisansları (hepsi GPLv3 ile uyumlu): CommunityToolkit.Mvvm (MIT), Microsoft.Extensions.Hosting/Logging (MIT), Serilog + Serilog.Sinks.File (Apache-2.0), H.NotifyIcon.Wpf (MIT), xUnit (Apache-2.0).
- Font dosyaları (Rubik, DM Mono) ve motor ikilileri faz uygulanırken indirilecek. İndirmeden önce kullanıcı onayı alınacak.
