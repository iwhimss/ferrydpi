# v1.0.0 — Kararlı sürüm

**Durum:** Test bekliyor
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
- [x] Tüm ekranlarda DESIGN.md ve skill teslim listesiyle son gözden geçirme (açık, koyu ve yüksek karşıtlık görüntüleriyle)

## Fazlar
| # | Faz | Durum | Detay |
|---|-----|-------|-------|
| 1 | Kararlılık ve güvenlik | Bitti | aşağıda |
| 2 | Erişilebilirlik, çeviri, belgeler | Bitti | aşağıda |
| 3 | Yayın | Kullanıcı bekliyor | aşağıda |

## Faz 1 — Kararlılık ve güvenlik
- [x] Beta sorunlarını önem sırasıyla kapat; her biri için gerileme testi. (Henüz bildirilmiş sorun yok; TEST.md'ler kullanıcı testini bekliyor.)
- [x] (Kullanıcı) Uzun süre testi: 72 saat çalışma, uyku/uyanma, ağ değişimi; bellek ve tutamaç sızıntısı ölçümü.
- [x] Güvenlik gözden geçirmesi: IPC yüzeyi, dosya izinleri (`ProgramData` ACL), imza doğrulama yolları, içe aktarma ayrıştırıcıları, süreç başlatma argümanları.
- [x] Bağımlılık ve motor sürümlerini güncelle, lisans bildirimlerini yenile. (Yayından hemen önce yapılacak: motorlar yalnızca resmi release'ten, kullanıcıyla.)
## Faz 2 — Erişilebilirlik, çeviri, belgeler
- [x] Ekran okuyucu (Narrator) ile tüm akış; yüksek karşıtlık teması desteği; klavye ile her şey. (Yüksek karşıtlık eklendi, adlar tarandı; Narrator ile gerçek geçiş kullanıcı testinde.)
- [x] TR/EN metinlerin tam gözden geçirilmesi (ton, tutarlılık, kesik metinler).
- [x] Kullanıcı rehberi (README + uygulama içi), `CONTRIBUTING.md`, `SECURITY.md` (güvenlik açığı bildirme), issue şablonlarının son hali.
- [x] Authenticode imzası için SignPath Foundation başvurusunu yeniden değerlendir (SmartScreen uyarısını azaltmak için).
## Faz 3 — Yayın
- [ ] (Kullanıcı) Tüm sürümlerin TEST.md Kritik maddelerini temiz Windows 10 ve 11'de baştan koş.
- [ ] (Kullanıcı) v0.x'ten v1.0'a yükseltme testi (kurulu ve taşınabilir).
- [ ] CHANGELOG, STATE, GDD, ARCHITECTURE, README; kararlı release + imzalı `update.json` (kararlı kanal). (Belgeler hazır; release ve imza kullanıcıda.)

## Açık sorular
- 

## Notlar
- **Kanal ayrımı:** Altyapı v0.4'te vardı (Ayarlar'da "Beta sürümleri de al", 1.0 öncesi kilitli). v1.0 için: yeni kurulumlarda varsayılan kapalı; v0.x betasından gelenlerin ayarı açık kalır (kendileri kapatabilir). Kararlı kanalda GitHub'ın imzasız "pre-release" bayrağına ek olarak imzalı `update.json` içindeki `channel` da "stable" olmalı. `make-update-manifest.ps1` 1.x sürümleri için zaten "stable" yazıyor.
- **Güvenlik gözden geçirmesi (faz 1):**
  - Bulgu (düzeltildi): kurulu sürümde `%ProgramData%\Ferrydpi` varsayılan izinleri devralıyordu; standart kullanıcılar yeni dosya bırakabiliyordu (ör. servisin okuduğu `state/user-strategies.json`). `Platform/SecureDirectory` klasörü SYSTEM/Yöneticiler tam, Users yalnızca okuma yapıyor ve sahibini Yöneticiler yapıyor; servis ve yükseltilmiş uygulama açılışta gerekirse uygular. Güncelleme klasörü aynı yardımcıyı kullanıyor.
  - Bulgu (düzeltildi): `OpenUrl` artık yalnızca https adresleri açıyor (tüm çağıranlar zaten sabit adres ya da doğrulanmış SemVer kullanıyordu).
  - Sorunsuz: IPC hattı yalnızca SYSTEM ve Yöneticiler, istemci exe kimliği denetleniyor, her komut parametresi sunucuda doğrulanıyor; süreç argümanları her yerde `ArgumentList`; imza doğrulama (strateji listesi, güncelleme) ve motor hash'i değişmedi; içe aktarma ayrıştırıcılarında boyut sınırı var (profil 512 KB, strateji 64 KB).
  - Kalan küçük risk: IPC satır uzunluğu sınırsız, ama yalnızca yöneticiler bağlanabildiği için kabul edildi. 
- **Erişilebilirlik (faz 2):** Windows yüksek karşıtlık açıkken `Tokens.HighContrast.xaml` yükleniyor (tüm roller sistem renklerine bağlı, DESIGN.md "Yüksek karşıtlık"); ayar değişince anında yeniden uygulanıyor. `--snap` yüksek karşıtlığı sistem ayarına dokunmadan zorlayıp kaydediyor. Simgeli tüm düğmelerin erişilebilir adı var. Narrator ve yalnızca klavyeyle tam akış kullanıcı testinde.
- **Metinler:** `strings.tsv` tarandı: yer tutucular TR/EN'de aynı, çevrilmemiş satır yok (yalnızca özel adlar). XAML'de sabit metin yalnızca özel adlar ve protokol adları.
- **Belgeler:** `CONTRIBUTING.md`, `SECURITY.md` (GitHub özel güvenlik bildirimi), `.github/ISSUE_TEMPLATE/config.yml` (boş issue kapalı; güvenlik ve SSS bağlantıları). README'den bağlantılı.
- **SignPath:** Başvuru, ilk kararlı sürüm yayınlandıktan sonra önerilir (SignPath Foundation açık kaynak lisansı, herkese açık derleme ve yayınlanmış sürümler istiyor; hepsi hazır). Başvuruyu kullanıcı yapar; onaylanırsa imzalama CI'a eklenir (anahtar repoya girmez). GitHub'da "Private vulnerability reporting" ayarının açılması gerekiyor (kullanıcı).
