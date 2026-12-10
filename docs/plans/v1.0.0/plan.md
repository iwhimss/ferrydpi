# v1.0.0 — Kararlı sürüm

**Durum:** Planlanıyor
**Başlangıç:** —
**GDD'den seçilen sistem(ler):** — (yeni sistem yok; kararlılık, kalite ve yayın)

## Amaç
Beta turlarında biriken sorunlar kapatılır. Erişilebilirlik, çeviri ve belgeler tamamlanır. Ferrydpi ilk kararlı (pre-release olmayan) sürüm olarak yayınlanır.

## Kapsam
### Yeni özellikler
- [ ] Sürüm bilgisini güncelle (1.0.0).
- [ ] Kararlı / beta güncelleme kanalı ayrımı (v0.4 açık sorusuna göre)
### Sorunlar
- [ ] v0.1–v0.8 beta turlarından açık kalan tüm Kritik ve Önemli sorunlar
### Stil değişiklikleri
- [ ] Tüm ekranlarda DESIGN.md ve skill teslim listesiyle son gözden geçirme

## Fazlar
| # | Faz | Durum | Detay |
|---|-----|-------|-------|
| 1 | Kararlılık ve güvenlik | Bekliyor | aşağıda |
| 2 | Erişilebilirlik, çeviri, belgeler | Bekliyor | aşağıda |
| 3 | Yayın | Bekliyor | aşağıda |

## Faz 1 — Kararlılık ve güvenlik
- [ ] Beta sorunlarını önem sırasıyla kapat; her biri için gerileme testi.
- [ ] Uzun süre testi: 72 saat çalışma, uyku/uyanma, ağ değişimi; bellek ve tutamaç sızıntısı ölçümü.
- [ ] Güvenlik gözden geçirmesi: IPC yüzeyi, dosya izinleri (`ProgramData` ACL), imza doğrulama yolları, içe aktarma ayrıştırıcıları, süreç başlatma argümanları.
- [ ] Bağımlılık ve motor sürümlerini güncelle, lisans bildirimlerini yenile.
## Faz 2 — Erişilebilirlik, çeviri, belgeler
- [ ] Ekran okuyucu (Narrator) ile tüm akış; yüksek karşıtlık teması desteği; klavye ile her şey.
- [ ] TR/EN metinlerin tam gözden geçirilmesi (ton, tutarlılık, kesik metinler).
- [ ] Kullanıcı rehberi (README + uygulama içi), `CONTRIBUTING.md`, `SECURITY.md` (güvenlik açığı bildirme), issue şablonlarının son hali.
- [ ] Authenticode imzası için SignPath Foundation başvurusunu yeniden değerlendir (SmartScreen uyarısını azaltmak için).
## Faz 3 — Yayın
- [ ] Tüm sürümlerin TEST.md Kritik maddelerini temiz Windows 10 ve 11'de baştan koş.
- [ ] v0.x'ten v1.0'a yükseltme testi (kurulu ve taşınabilir).
- [ ] CHANGELOG, STATE, GDD, ARCHITECTURE, README; kararlı release + imzalı `update.json` (kararlı kanal).

## Açık sorular
- 

## Notlar
- 
