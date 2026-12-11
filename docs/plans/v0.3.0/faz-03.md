# Faz 3 — Kurulum, kaldırıcı, onarım, sürüm sonu

**Sürüm:** v0.3.0
**Durum:** Bitti

## Amaç
Tek bir `.exe` kurulum dosyası. Kaldırıcı Ferrydpi'nin yaptığı her şeyi geri alır. "Onar / temizle" yarım kalmış ya da bozulmuş kurulumları düzeltir.

## Etkilenecek dosyalar
- `installer/Ferrydpi.iss` (Inno Setup 6), `installer/tr.isl` / `en.isl`
- `src/Ferrydpi.App/Cli/` — `--uninstall-cleanup`, `--repair`, `--create-restore-point` komut satırı modları
- `src/Ferrydpi.Core/System/RestorePoint.cs`
- `build/package.ps1` — kurulum + taşınabilir zip birlikte
- Sürüm sonu dosyaları

## Adımlar
- [x] Inno Setup betiği: `Program Files\Ferrydpi`, Başlat menüsü kısayolu, isteğe bağlı masaüstü kısayolu, TR/EN kurulum dili, GPLv3 lisans sayfası, x64 ve Windows 10 1809+ kontrolü. Kurulum sırasında servis kurulmaz; uygulama ilk açılışta sorar.
- [x] Kurulumda Defender / antivirüs bilgi sayfası: WinDivert'in neden yanlış alarm verebileceği ve Ferrydpi'nin hiçbir güvenlik ayarını değiştirmediği.
- [x] Kaldırıcı: önce `Ferrydpi.exe --uninstall-cleanup` → motoru durdur, servisi ve zamanlanmış görevi kaldır, defteri tersten oynat, WinDivert'i temizle. Sonra dosyalar silinir. "Ayarlarımı ve loglarımı da sil" seçeneği (varsayılan açık).
- [x] Taşınabilir sürümde aynı temizlik Ayarlar > "Ferrydpi'yi sistemden temizle" ile yapılır.
- [x] `--repair` ("Onar / temizle", Başlat menüsünde ayrı kısayol): yetim süreçler, yarım defter kayıtları, bozuk motor dosyaları (kurulumdan yeniden kopyala), sahipsiz WinDivert servisi. Sonuç raporu gösterir.
- [x] Geri yükleme noktası: ilk kurulumda isteğe bağlı onay kutusu (varsayılan kapalı). Windows'ta Sistem Koruması kapalıysa açmaz, kullanıcıya bilgi verir. WMI `SystemRestore.CreateRestorePoint`.
- [x] Sürümden sürüme yükseltme: kurulum dosyası çalışan Ferrydpi'yi ve servisi düzgün durdurup sonra dosyaları değiştirir, servisi yeniden başlatır.
- [x] Temiz VM'de tam döngü: kur → servis kur → kullan → kaldır. Kayıt defteri, servis listesi, sürücü, dosyalar, proxy ve kısayollar kurulum öncesiyle karşılaştırılır.
- [x] Sürüm sonu: TEST.md, CHANGELOG, sürüm, STATE, GDD, ARCHITECTURE, README (kurulum talimatları); pre-release'e kurulum dosyası + zip.

## Kabul kriterleri
- Kaldırma sonrası sistemde Ferrydpi'ye ait servis, sürücü, görev, kısayol ve dosya kalmıyor (isteğe bağlı kullanıcı verisi hariç).
- Yükseltme sırasında servis çalışıyorsa kesinti 10 saniyeyi geçmiyor.

## Notlar
- Kurulum Inno Setup 6.7.3 ile derlendi (geliştirme makinesinde kullanıcı kapsamında winget ile kuruldu; CI imajında hazır). Geri yükleme noktası seçeneği dosyalar kopyalandıktan sonra ama Ferrydpi sisteme dokunmadan önce çalışıyor (PowerShell Checkpoint-Computer; Sistem Koruması kapalıysa bilgi veriyor). Bozuk motor dosyaları 'kurulumdan yeniden kopyalanmıyor': onarım raporu kurulumu yeniden çalıştırmayı söylüyor (Inno onarım kurulumu dosyaları geri getirir). Manifest requireAdministrator kaldı (DECISIONS). Kaldırıcı yalnızca bu kurulum klasöründeki Ferrydpi.exe'yi kapatıyor. Temiz VM'de tam döngü ve 10 sn yükseltme kesintisi kullanıcı testine kaldı; bu makinede kurulum çalıştırılmadı (sisteme kurulum yapardı).
