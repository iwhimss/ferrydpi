# Faz 3 — Kurulum, kaldırıcı, onarım, sürüm sonu

**Sürüm:** v0.3.0
**Durum:** Devam ediyor

## Amaç
Tek bir `.exe` kurulum dosyası. Kaldırıcı Ferrydpi'nin yaptığı her şeyi geri alır. "Onar / temizle" yarım kalmış ya da bozulmuş kurulumları düzeltir.

## Etkilenecek dosyalar
- `installer/Ferrydpi.iss` (Inno Setup 6), `installer/tr.isl` / `en.isl`
- `src/Ferrydpi.App/Cli/` — `--uninstall-cleanup`, `--repair`, `--create-restore-point` komut satırı modları
- `src/Ferrydpi.Core/System/RestorePoint.cs`
- `build/package.ps1` — kurulum + taşınabilir zip birlikte
- Sürüm sonu dosyaları

## Adımlar
- [ ] Inno Setup betiği: `Program Files\Ferrydpi`, Başlat menüsü kısayolu, isteğe bağlı masaüstü kısayolu, TR/EN kurulum dili, GPLv3 lisans sayfası, x64 ve Windows 10 1809+ kontrolü. Kurulum sırasında servis kurulmaz; uygulama ilk açılışta sorar.
- [ ] Kurulumda Defender / antivirüs bilgi sayfası: WinDivert'in neden yanlış alarm verebileceği ve Ferrydpi'nin hiçbir güvenlik ayarını değiştirmediği.
- [ ] Kaldırıcı: önce `Ferrydpi.exe --uninstall-cleanup` → motoru durdur, servisi ve zamanlanmış görevi kaldır, defteri tersten oynat, WinDivert'i temizle. Sonra dosyalar silinir. "Ayarlarımı ve loglarımı da sil" seçeneği (varsayılan açık).
- [ ] Taşınabilir sürümde aynı temizlik Ayarlar > "Ferrydpi'yi sistemden temizle" ile yapılır.
- [ ] `--repair` ("Onar / temizle", Başlat menüsünde ayrı kısayol): yetim süreçler, yarım defter kayıtları, bozuk motor dosyaları (kurulumdan yeniden kopyala), sahipsiz WinDivert servisi. Sonuç raporu gösterir.
- [ ] Geri yükleme noktası: ilk kurulumda isteğe bağlı onay kutusu (varsayılan kapalı). Windows'ta Sistem Koruması kapalıysa açmaz, kullanıcıya bilgi verir. WMI `SystemRestore.CreateRestorePoint`.
- [ ] Sürümden sürüme yükseltme: kurulum dosyası çalışan Ferrydpi'yi ve servisi düzgün durdurup sonra dosyaları değiştirir, servisi yeniden başlatır.
- [ ] Temiz VM'de tam döngü: kur → servis kur → kullan → kaldır. Kayıt defteri, servis listesi, sürücü, dosyalar, proxy ve kısayollar kurulum öncesiyle karşılaştırılır.
- [ ] Sürüm sonu: TEST.md, CHANGELOG, sürüm, STATE, GDD, ARCHITECTURE, README (kurulum talimatları); pre-release'e kurulum dosyası + zip.

## Kabul kriterleri
- Kaldırma sonrası sistemde Ferrydpi'ye ait servis, sürücü, görev, kısayol ve dosya kalmıyor (isteğe bağlı kullanıcı verisi hariç).
- Yükseltme sırasında servis çalışıyorsa kesinti 10 saniyeyi geçmiyor.

## Notlar
- 
