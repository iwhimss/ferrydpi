# Faz 2 — Güncelleme istemcisi ve sürüm sonu

**Sürüm:** v0.4.0
**Durum:** Devam ediyor

## Amaç
Kullanıcı yeni sürümü uygulama içinden görür, tek onayla kurar. Bir şey ters giderse eski sürüm çalışmaya devam eder.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/Updates/UpdateChecker.cs`, `UpdateDownloader.cs`, `UpdateApplier.cs`
- `src/Ferrydpi.Updater/` — taşınabilir sürüm için küçük güncelleyici (dosya değiştirme + yeniden başlatma)
- `src/Ferrydpi.App/Views/AboutView` → Hakkında / Güncelleme
- Sürüm sonu dosyaları

## Adımlar
- [ ] Denetim: açılışta ve 24 saatte bir GitHub API `GET /repos/iwhimss/ferrydpi/releases` (kimlik doğrulamasız, `ETag` ile; hız sınırına uyar) → uygun kanaldaki en yeni sürümün `update.json` + `.sig` dosyaları indirilir ve doğrulanır.
- [ ] Bildirim: tepside ve Hakkında'da "Yeni sürüm: 0.x.y" + sürüm notları (TR/EN). Seçenekler: Şimdi güncelle / Sonra / Bu sürümü atla.
- [ ] İndirme: `cache/updates/` altına; devam ettirilebilir; boyut ve SHA256 doğrulanır. Doğrulanmayan dosya silinir ve kullanıcıya bildirilir.
- [ ] Kurulu sürüm: imzalı manifest'teki kurulum dosyası `/SILENT /SUPPRESSMSGBOXES` ile çalıştırılır; kurulum servisi durdurup yeniden başlatır (v0.3 faz 3).
- [ ] Taşınabilir sürüm: `Ferrydpi.Updater.exe` ana uygulamanın kapanmasını bekler, mevcut klasörü `previous/` olarak yedekler, yeni zip'i açar, `data/` klasörünü korur, uygulamayı yeniden başlatır. Açılış başarısızsa yedeğe döner.
- [ ] Güncelleme öncesi motor durdurulur; güncelleme sonrası önceki durum (çalışıyordu / durmuştu) geri yüklenir.
- [ ] Testler: sürüm karşılaştırma (SemVer + pre-release), imza reddi, kanal filtresi, taşınabilir geri dönüş senaryosu.
- [ ] Sürüm sonu: TEST.md (bir önceki sürümden bu sürüme gerçek yükseltme testi dahil), CHANGELOG, sürüm, STATE, GDD, ARCHITECTURE, README.

## Kabul kriterleri
- v0.4.0 → test amaçlı v0.4.1-test sürümüne uygulama içinden güncelleme, kurulu ve taşınabilir modda çalışıyor.
- İmzası değiştirilmiş bir manifest reddediliyor.
- Güncelleme kontrolü kapalıyken GitHub'a istek gitmiyor.

## Notlar
- 
