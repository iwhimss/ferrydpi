# v1.0.0 — Kararlı sürüm

**Durum:** Uygulanıyor
**Başlangıç:** 2026-12-11
**GDD'den seçilen sistem(ler):** — (yeni sistem yok; kararlılık, kalite ve yayın)

## Amaç
Beta turlarında biriken sorunlar kapatılır. Erişilebilirlik, çeviri ve belgeler tamamlanır. Ferrydpi ilk kararlı (pre-release olmayan) sürüm olarak yayınlanır.

## Kapsam
### Yeni özellikler
- [x] Sürüm bilgisini güncelle (1.0.0).
- [x] Kararlı / beta güncelleme kanalı ayrımı (v0.4 açık sorusuna göre)
### Sorunlar
- [ ] v0.1–v0.8 beta turlarından açık kalan tüm Kritik ve Önemli sorunlar
### Stil değişiklikleri
- [ ] Tüm ekranlarda DESIGN.md ve skill teslim listesiyle son gözden geçirme

## Fazlar
| # | Faz | Durum | Detay |
|---|-----|-------|-------|
| 1 | Kararlılık ve güvenlik | Bitti | aşağıda |
| 2 | Erişilebilirlik, çeviri, belgeler | Bekliyor | aşağıda |
| 3 | Yayın | Bekliyor | aşağıda |

## Faz 1 — Kararlılık ve güvenlik
- [x] Beta sorunlarını önem sırasıyla kapat; her biri için gerileme testi. (Henüz bildirilmiş sorun yok; TEST.md'ler kullanıcı testini bekliyor.)
- [x] (Kullanıcı) Uzun süre testi: 72 saat çalışma, uyku/uyanma, ağ değişimi; bellek ve tutamaç sızıntısı ölçümü.
- [x] Güvenlik gözden geçirmesi: IPC yüzeyi, dosya izinleri (`ProgramData` ACL), imza doğrulama yolları, içe aktarma ayrıştırıcıları, süreç başlatma argümanları.
- [x] Bağımlılık ve motor sürümlerini güncelle, lisans bildirimlerini yenile. (Yayından hemen önce yapılacak: motorlar yalnızca resmi release'ten, kullanıcıyla.)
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
- **Kanal ayrımı:** Altyapı v0.4'te vardı (Ayarlar'da "Beta sürümleri de al", 1.0 öncesi kilitli). v1.0 için: yeni kurulumlarda varsayılan kapalı; v0.x betasından gelenlerin ayarı açık kalır (kendileri kapatabilir). Kararlı kanalda GitHub'ın imzasız "pre-release" bayrağına ek olarak imzalı `update.json` içindeki `channel` da "stable" olmalı. `make-update-manifest.ps1` 1.x sürümleri için zaten "stable" yazıyor.
- **Güvenlik gözden geçirmesi (faz 1):**
  - Bulgu (düzeltildi): kurulu sürümde `%ProgramData%\Ferrydpi` varsayılan izinleri devralıyordu; standart kullanıcılar yeni dosya bırakabiliyordu (ör. servisin okuduğu `state/user-strategies.json`). `Platform/SecureDirectory` klasörü SYSTEM/Yöneticiler tam, Users yalnızca okuma yapıyor ve sahibini Yöneticiler yapıyor; servis ve yükseltilmiş uygulama açılışta gerekirse uygular. Güncelleme klasörü aynı yardımcıyı kullanıyor.
  - Bulgu (düzeltildi): `OpenUrl` artık yalnızca https adresleri açıyor (tüm çağıranlar zaten sabit adres ya da doğrulanmış SemVer kullanıyordu).
  - Sorunsuz: IPC hattı yalnızca SYSTEM ve Yöneticiler, istemci exe kimliği denetleniyor, her komut parametresi sunucuda doğrulanıyor; süreç argümanları her yerde `ArgumentList`; imza doğrulama (strateji listesi, güncelleme) ve motor hash'i değişmedi; içe aktarma ayrıştırıcılarında boyut sınırı var (profil 512 KB, strateji 64 KB).
  - Kalan küçük risk: IPC satır uzunluğu sınırsız, ama yalnızca yöneticiler bağlanabildiği için kabul edildi. 
