# v0.4.0 — Otomatik güncelleme

**Durum:** Planlanıyor
**Başlangıç:** —
**GDD'den seçilen sistem(ler):** Otomatik güncelleme

## Amaç
Uygulama GitHub Releases'tan yeni sürümü kendisi bulur. Kullanıcıya sorar, indirir, Ed25519 imzası ve SHA256 ile doğrular, kurar. Release üretimi CI'da tekrarlanabilir hale gelir.

## Kapsam
### Yeni özellikler
- [ ] Sürüm bilgisini güncelle (0.4.0).
- [ ] İmzalı release hattı ve güncelleme manifest'i (faz 1)
- [ ] Güncelleme denetimi, indirme, doğrulama ve uygulama; kurulu ve taşınabilir sürüm için (faz 2)
### Sorunlar
- [ ] v0.3 beta geri bildirimleri
### Stil değişiklikleri
- [ ] Hakkında/Güncelleme ekranı

## Fazlar
| # | Faz | Durum | Detay |
|---|-----|-------|-------|
| 1 | İmzalı release hattı | Bekliyor | `faz-01.md` |
| 2 | Güncelleme istemcisi ve sürüm sonu | Bekliyor | `faz-02.md` |

## Açık sorular
- **Pre-release kanalı:** v1.0'dan sonra kararlı ve beta kanalları ayrılsın mı? Önerim: Ayarlar'da "Beta sürümleri de al" anahtarı (v1.0 öncesi zorunlu açık).

## Notlar
- Güncelleme kontrolü `allowUpdateCheck` ayarına bağlı; varsayılan açık, ilk açılışta açıklanır (karar: 2026-12-10).
