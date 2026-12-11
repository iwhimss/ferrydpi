# v0.7.0 — Sağlık kontrolü, oyun uyumluluğu ve Defender rehberi

**Durum:** Test bekliyor
**Başlangıç:** 2026-12-11
**GDD'den seçilen sistem(ler):** Sağlık kontrolü, Oyun uyumluluk modu, Defender bilgi ekranı + SSS

## Amaç
Ferrydpi çalışırken stratejinin bozulduğunu fark edip kullanıcıya tek tıkla çözüm sunar. Anti-cheat kullanan oyunlar açılınca WinDivert'i güvenle devreden çıkarır. Antivirüs yanlış alarmları için uygulama içinde ve repoda anlaşılır bir rehber bulunur.

## Kapsam
### Yeni özellikler
- [x] Sürüm bilgisini güncelle (0.7.0).
- [x] Arka plan sağlık kontrolü ve yeniden arama akışı (faz 1)
- [x] Oyun uyumluluk modu: anti-cheat süreç izleme ve otomatik eylem (faz 2)
- [x] Defender/antivirüs bilgi ekranı ve SSS sayfası (faz 3)
### Sorunlar
- [ ] v0.6 beta geri bildirimleri (henüz yok)
### Stil değişiklikleri
- [x] Ana ekranda sağlık durumu satırı, oyun modu göstergesi

## Fazlar
| # | Faz | Durum | Detay |
|---|-----|-------|-------|
| 1 | Sağlık kontrolü | Bitti | `faz-01.md` |
| 2 | Oyun uyumluluk modu | Bitti | `faz-02.md` |
| 3 | Defender rehberi, SSS ve sürüm sonu | Bitti | `faz-03.md` |

## Açık sorular
- **Vanguard:** Riot Vanguard (`vgk.sys`) açılışta yüklenen bir çekirdek sürücüsü. Oyun açıkken WinDivert'i durdurmak yetmeyebilir. Önerim: Vanguard kurulu sistemlerde varsayılan eylem "güvenli moda geç (ByeDPI)" olsun; WinDivert hiç yüklenmesin. → Öneriyle devam edildi: varsayılan eylem güvenli mod, Vanguard kuruluysa Ayarlar'da "Önce güvenli mod" önerisi.
- **Varsayılan eylem:** Diğer anti-cheat'lerde oyun açılınca "motoru durdur ve sürücüyü kaldır" mı, yoksa "güvenli moda geç" mi? Önerim: güvenli moda geç, çünkü Discord mesajları açık kalır. → Öneriyle devam edildi.

## Notlar
- 
