# v0.6.0 — DNS koruması (DoH)

**Durum:** Test bekliyor
**Başlangıç:** 2026-12-11
**GDD'den seçilen sistem(ler):** DNS koruması (DoH)

## Amaç
DNS zehirlemesi olan bağlantılarda Discord ve diğer profil alan adları doğru IP'ye çözülür. Değiştirilen DNS ayarları yedeklenir; durdurma, kaldırma ve onarımda geri yüklenir.

## Kapsam
### Yeni özellikler
- [x] Sürüm bilgisini güncelle (0.6.0).
- [x] DoH çekirdeği: Windows 11'de yerel DoH, Windows 10'da gömülü yerel DoH yönlendiricisi (faz 1)
- [x] Adaptör yönetimi, yedek/geri yükleme, zehirleme algılama ve arayüz (faz 2)
### Sorunlar
- [ ] v0.5 beta geri bildirimleri (henüz yok)
### Stil değişiklikleri
- [x] Ayarlar'a DNS bölümü, Ana ekrana DNS koruması rozeti

## Fazlar
| # | Faz | Durum | Detay |
|---|-----|-------|-------|
| 1 | DoH çekirdeği | Bitti | `faz-01.md` |
| 2 | Adaptör yönetimi, arayüz ve sürüm sonu | Bitti | `faz-02.md` |

## Açık sorular
- **Kapsam:** DoH tüm sistem DNS'ini etkiler (adaptör DNS'i değişir). Önerim: koruma varsayılan kapalı olsun; bulucu zehirleme tespit ederse önerilsin. "Yalnızca seçili profillere dokun" ilkesine en yakın yol bu. → Öneriyle devam edildi (varsayılan kapalı, açarken açık onay).
- **Sağlayıcılar:** Cloudflare (1.1.1.1), Google (8.8.8.8), Quad9 (9.9.9.9), AdGuard. Varsayılan hangisi olsun? Önerim: Cloudflare, yedek olarak Quad9. → Öneriyle devam edildi.

## Notlar
- 
