# v0.5.0 — Çoklu profil

**Durum:** Test bekliyor
**Başlangıç:** 2026-12-11
**GDD'den seçilen sistem(ler):** Çoklu profil arayüzü

## Amaç
Discord'a ek olarak Roblox ve kullanıcının kendi eklediği alan adı listeleri profil olarak açılıp kapatılabilir. Her profilin kendi stratejisi vardır ve yalnızca açık profillerin trafiğine dokunulur.

## Kapsam
### Yeni özellikler
- [x] Sürüm bilgisini güncelle (0.5.0).
- [x] Çoklu profilli motor çalıştırma, profil başına strateji ve bulucu, Roblox profili (faz 1)
- [x] Profiller ekranı, özel liste düzenleyici, içe/dışa aktarma (faz 2)
### Sorunlar
- [ ] v0.4 beta geri bildirimleri (henüz yok)
### Stil değişiklikleri
- [x] Ana ekranda birden çok profil kartı ve profil başına durum

## Fazlar
| # | Faz | Durum | Detay |
|---|-----|-------|-------|
| 1 | Çoklu profil motoru ve Roblox | Bitti | `faz-01.md` |
| 2 | Profiller arayüzü ve sürüm sonu | Bitti | `faz-02.md` |

## Açık sorular
> 2026-12-11: İki öneri de kabul edildi (kullanıcının "önerilerinle devam et" talimatıyla): Roblox yalnızca zapret ile, güvenli modda devre dışı; özel listelerde ilk N alan adına TLS + HTTPS testi, UDP testi yok.
- **Roblox ve güvenli mod:** Roblox istemcisi SOCKS proxy desteklemiyor. Bu yüzden Roblox profili yalnızca zapret ile çalışır; güvenli modda devre dışı gösterilir. Onay gerekiyor.
- **Özel liste için test hedefi:** Kullanıcı tanımlı profillerde bulucu, listedeki ilk N alan adına TLS + HTTPS testi yapar; ses/UDP testi olmaz. Yeterli mi?

## Notlar
- 
