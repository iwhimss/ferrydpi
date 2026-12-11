# Faz 2 — Güncelleme istemcisi ve sürüm sonu

**Sürüm:** v0.4.0
**Durum:** Bitti

## Amaç
Kullanıcı yeni sürümü uygulama içinden görür, tek onayla kurar. Bir şey ters giderse eski sürüm çalışmaya devam eder.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/Updates/UpdateChecker.cs`, `UpdateDownloader.cs`, `UpdateApplier.cs`
- `src/Ferrydpi.Updater/` — taşınabilir sürüm için küçük güncelleyici (dosya değiştirme + yeniden başlatma)
- `src/Ferrydpi.App/Views/AboutView` → Hakkında / Güncelleme
- Sürüm sonu dosyaları

## Adımlar
- [x] Denetim: açılışta ve 24 saatte bir GitHub API `GET /repos/iwhimss/ferrydpi/releases` (kimlik doğrulamasız, `ETag` ile; hız sınırına uyar) → uygun kanaldaki en yeni sürümün `update.json` + `.sig` dosyaları indirilir ve doğrulanır.
- [x] Bildirim: tepside ve Hakkında'da "Yeni sürüm: 0.x.y" + sürüm notları (TR/EN). Seçenekler: Şimdi güncelle / Sonra / Bu sürümü atla.
- [x] İndirme: `cache/updates/` altına; devam ettirilebilir; boyut ve SHA256 doğrulanır. Doğrulanmayan dosya silinir ve kullanıcıya bildirilir.
- [x] Kurulu sürüm: imzalı manifest'teki kurulum dosyası `/SILENT /SUPPRESSMSGBOXES` ile çalıştırılır; kurulum servisi durdurup yeniden başlatır (v0.3 faz 3).
- [x] Taşınabilir sürüm: `Ferrydpi.Updater.exe` ana uygulamanın kapanmasını bekler, mevcut klasörü `previous/` olarak yedekler, yeni zip'i açar, `data/` klasörünü korur, uygulamayı yeniden başlatır. Açılış başarısızsa yedeğe döner.
- [x] Güncelleme öncesi motor durdurulur; güncelleme sonrası önceki durum (çalışıyordu / durmuştu) geri yüklenir.
- [x] Testler: sürüm karşılaştırma (SemVer + pre-release), imza reddi, kanal filtresi, taşınabilir geri dönüş senaryosu.
- [x] Sürüm sonu: TEST.md (bir önceki sürümden bu sürüme gerçek yükseltme testi dahil), CHANGELOG, sürüm, STATE, GDD, ARCHITECTURE, README.

## Kabul kriterleri
- v0.4.0 → test amaçlı v0.4.1-test sürümüne uygulama içinden güncelleme, kurulu ve taşınabilir modda çalışıyor.
- İmzası değiştirilmiş bir manifest reddediliyor.
- Güncelleme kontrolü kapalıyken GitHub'a istek gitmiyor.

## Notlar
- Denetim: GitHub releases API (ETag, 24 saat, açılıştan 30 sn sonra), kanal filtresi (0.x'te beta zorunlu), imzalı update.json; manifest kendi etiketine ve o etiketin indirme yoluna bağlı olmalı. İndirme cache/updates altında, Range ile devam, kurulu modda klasör yalnızca SYSTEM/Yöneticilere yazılabilir; doğrulanan dosya kullanılana kadar yazmaya kilitli. Kurulu: /SILENT /AUTOUPDATE=1, kurulum sonunda --updated ile yeniden açılır. Taşınabilir: zip staging'e açılır, YENİ sürümün Ferrydpi.Updater.exe'si eski dosyaları previous/ altına taşır, yenileri kopyalar, data/'ya dokunmaz; yeni sürüm 90 sn içinde update-ok yazmazsa geri döner (--update-failed). Önceki bağlantı durumu update-resume.json ile geri yükleniyor. 'Sonra' yalnızca bu oturum için gizler. Gerçek v0.4.0 -> v0.4.1-test yükseltmesi yayınlanmış imzalı bir release gerektirdiği için kullanıcı testine kaldı.
