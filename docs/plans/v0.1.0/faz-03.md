# Faz 3 — zapret motor yönetimi

**Sürüm:** v0.1.0
**Durum:** Devam ediyor

## Amaç
Core katmanı, bir stratejiyi ve profili alıp winws'i güvenle başlatır, izler, durdurur. WinDivert sürücüsünün durumunu bilir ve gerektiğinde temizler. Çakışan araçları (GoodbyeDPI, başka bir winws, başka bir WinDivert kullanıcısı) algılar.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/Engines/IEngine.cs` — ortak arayüz (v0.2'de ByeDPI de uygulayacak)
- `src/Ferrydpi.Core/Engines/Zapret/ZapretEngine.cs`, `WinwsArgumentBuilder.cs`
- `src/Ferrydpi.Core/Engines/ProcessJob.cs` — Windows Job Object sarmalayıcı
- `src/Ferrydpi.Core/System/WinDivertService.cs`, `ConflictDetector.cs`
- `tests/Ferrydpi.Core.Tests/Engines/`

## Adımlar
- [ ] `IEngine`: `StartAsync(EngineRequest, CancellationToken)`, `StopAsync()`, `State` (Durdu / Başlıyor / Çalışıyor / Duruyor / Hata), `StateChanged` olayı, `LastError`. Durum geçişleri tek bir kilit altında; çift başlatma ya da yarışta durdurma güvenli olmalı.
- [ ] `WinwsArgumentBuilder`: strateji şablonu + profilin hostlist/ipset dosyaları + port filtreleri → argüman listesi. Argümanlar diziyle verilir; kullanıcı verisi asla tek bir komut satırı metnine elle birleştirilmez (enjeksiyon riski). Bu sınıf için birim testleri yazılır.
- [ ] Süreç başlatma: `UseShellExecute=false`, gizli pencere, çalışma klasörü `engines/zapret`. stdout/stderr satır satır loga "motor" kaynağıyla akar.
- [ ] Job Object (`JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`): Ferrydpi çökse bile winws kapanır.
- [ ] Başlatma doğrulaması: süreç ilk 2 saniyede çıkarsa çıkış kodu ve son stderr satırları ile birlikte "Hata"ya geçer. Bilinen hata kalıpları (WinDivert yüklenemedi, erişim reddedildi, dosya bulunamadı) sade metne çevrilir.
- [ ] Beklenmedik çıkışta en fazla 1 otomatik yeniden başlatma, sonra Hata durumu ve kullanıcıya bildirim.
- [ ] `WinDivertService`: `WinDivert` / `WinDivert14` servisinin durumunu sorgular (Service Control Manager API'si, `sc.exe` yerine P/Invoke ya da `System.ServiceProcess`). "Sürücüyü temizle": önce winws'i durdurur, sonra sürücüyü durdurup siler. Başka bir uygulama kullanıyorsa (örneğin GoodbyeDPI) kullanıcıyı uyarır, açık onay ister.
- [ ] `ConflictDetector`: çalışan `goodbyedpi.exe`, kendi dışımızdaki `winws.exe`, bilinen VPN/DPI araçları. Başlatmadan önce kontrol edilir; çakışma varsa kullanıcıya hangi süreç olduğu ve ne yapması gerektiği söylenir. Süreçler bizim tarafımızdan öldürülmez.
- [ ] Testler: argüman üretimi (boşluklu yollar, Türkçe karakterli yollar), durum makinesi geçişleri (sahte süreçle).

## Kabul kriterleri
- Elle verilen bir stratejiyle winws başlıyor, `Çalışıyor` durumuna geçiyor, Durdur ile 2 saniye içinde kapanıyor.
- Ferrydpi Görev Yöneticisi'nden öldürüldüğünde winws de kapanıyor.
- "Sürücüyü temizle" sonrası `sc query WinDivert` servisi bulamıyor.
- GoodbyeDPI açıkken başlatma, anlaşılır bir uyarıyla engelleniyor.

## Notlar
- 
