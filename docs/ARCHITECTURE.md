# Mimari Haritası

> Ajanın kodun tamamını okumadan "neyin nerede olduğunu" bulabilmesi için yazılır.
> Yeni bir sistem, klasör ya da önemli bir dosya eklendiğinde güncellenir. Kod kopyalanmaz, sadece yönlendirme yapılır.

## Genel bakış
Tek bir WPF uygulaması (`Ferrydpi.exe`, yönetici olarak çalışır). Tüm mantık `Ferrydpi.Core` kütüphanesindedir, arayüz bilmez; `Ferrydpi.App` yalnızca WPF, tepsi ve DI bağlantısıdır. Motor (zapret `winws.exe` + WinDivert sürücüsü) ayrı bir süreç olarak Job Object içinde başlatılır; uygulama kapanırsa Windows motoru da kapatır. Strateji bulucu motoru sırayla adaylarla başlatır ve Discord'a gerçek bağlantı prob'larıyla test eder.

## Klasör haritası
| Yol | Ne içerir |
|-----|-----------|
| `src/Ferrydpi.Core/Control/` | `ConnectionController`: Başlat/Durdur/Ara/ses onayı; arayüzün konuştuğu tek giriş noktası |
| `src/Ferrydpi.Core/Engines/` | `IEngine`, `ProcessEngine` (durum makinesi, yeniden başlatma), Job Object, bütünlük kontrolü (`EngineIntegrity`) |
| `src/Ferrydpi.Core/Engines/Zapret/` | `ZapretEngine`, `WinwsArgumentBuilder` (argüman dizisi, yasaklı önekler) |
| `src/Ferrydpi.Core/Strategies/` | Strateji modeli ve `StrategyCatalog` (gömülü `strategies/strategies.json`) |
| `src/Ferrydpi.Core/Profiles/` | Profil modeli (`Data/profiles/*.json`), hostlist yazıcı |
| `src/Ferrydpi.Core/Probes/` | DNS, TLS, HTTPS, Gateway, Ses prob'ları |
| `src/Ferrydpi.Core/Finder/` | `StrategyFinder` (temel ölçüm, aday sırası, erken çıkış), ASN'ye göre strateji hafızası |
| `src/Ferrydpi.Core/Network/` | RIPEstat ASN çözümleyici, operatör kataloğu (`Data/operators.json`) |
| `src/Ferrydpi.Core/Platform/` | Yönetici kontrolü, çakışan araç algılama, WinDivert servis sorgu/temizlik |
| `src/Ferrydpi.Core/Lifecycle/` | Tek örnek, `SessionStateStore` (çökme tespiti), `StartupRecovery` |
| `src/Ferrydpi.Core/Diagnostics/` | Maskeli tanı zip'i |
| `src/Ferrydpi.Core/Settings/`, `Paths/`, `Logging/`, `Common/` | Ayarlar, kurulu/taşınabilir veri yolları, maskeli Serilog + log halkası, atomik dosya yazımı |
| `src/Ferrydpi.App/Composition.cs` | DI kayıtları ve açılış bağlantıları |
| `src/Ferrydpi.App/Theme/` | Token'lar (açık/koyu), tipografi, ikonlar (üretilmiş), kontrol stilleri |
| `src/Ferrydpi.App/Motion/` | DESIGN.md'deki adlandırılmış hareketler |
| `src/Ferrydpi.App/Controls/` | Feribot sahnesi, ikon görünümü, ekli özellikler, dönüştürücüler |
| `src/Ferrydpi.App/ViewModels/`, `Views/` | Ana ekran, bulucu, loglar, ayarlar, hakkında, ilk açılış |
| `src/Ferrydpi.App/Services/` | Tema, diyalog, eylemler (yönetici, sürücü temizliği, rapor), yaşam döngüsü, Debug ekran görüntüsü modu |
| `src/Ferrydpi.App/Tray/` | Tepsi ikonu ve menüsü, çalışma anında ikon çizimi |
| `src/Ferrydpi.App/Resources/strings.tsv` | Tüm arayüz metinleri (EN + TR); `tools/gen_resx.py` resx üretir |
| `build/` | `fetch-deps.ps1` (hash'li bağımlılıklar), `package.ps1` (taşınabilir zip) |
| `tools/` | resx ve ikon üreticileri |
| `tests/Ferrydpi.Core.Tests/` | xUnit; motor ve prob'lar sahte nesnelerle test edilir |

## Ana akışlar
- **Başlat:** `HomeViewModel.Primary` → `ConnectionController.StartAsync` → kayıtlı strateji varsa `ZapretEngine.StartAsync` (bütünlük + yönetici + çakışma kontrolü → `WinwsArgumentBuilder` → Job Object içinde süreç) → 1,5 sn → `StrategyFinder.QuickVerifyAsync`. Kayıt yoksa ya da bozulduysa Strateji bulma akışına geçer.
- **Strateji bulma:** `ConnectionController.SearchAsync` → `StrategyFinder.FindAsync`: temel ölçüm (motorsuz, hepsi geçerse "Engel yok") → aday sırası (ASN hafızası → operatör etiketi → maliyet) → her aday: başlat, ısınma, prob'lar paralel, durdur → ilk tam geçen kazanır → `AppSettings.SelectedStrategies` + `StrategyMemory`.
- **Ses onayı:** ses giriş olmadan test edilemez; `ConnectionController.ConfirmVoiceAsync(false)` sıradaki ses stratejisine geçer.
- **Tanı raporu:** `AppActions.CreateReportAsync` → içerik listesi diyaloğu → kayıt yeri → `DiagnosticReportBuilder.Build` (loglar + ayarlar + son bulucu sonucu, `LogMasker` ile maskeli).
- **Açılış kurtarma:** `LifecycleService.Start` → `SessionStateStore.MarkLaunched` → `StartupRecovery.Run` (bizim klasörden yetim winws'i durdurur, kullanılmayan sürücüyü bildirir; temizlik kullanıcı onayıyla).
- **Kapatma:** pencere kapatma → ayara göre tepsiye gizle ya da çık; çıkış → `Composition.Stop` (motor durur, Job Object kapanır) → temiz kapanış işaretlenir.

## Veri modeli
- `AppSettings` (`settings.json`): dil, tema, kapatma davranışı, bildirimler, ASN izni, profil başına seçili strateji (strateji id'leri + bulunduğu ASN).
- `state/strategy-memory.json`: ASN → çalışan strateji id'leri ve onaylar. `state/asn-cache.json`: ASN (IP yok), 24 saat. `state/session.json`: motor PID'i ve temiz kapanış bayrağı.
- Veri klasörü: kurulu modda `%ProgramData%\Ferrydpi`, taşınabilir modda (`portable.flag`) `<exe>\data`.

## Dış bağımlılıklar
- zapret v72.13 (`winws.exe`, `cygwin1.dll`) ve WinDivert 2.2 — paket yönlendirme motoru; `deps.lock.json` ile sabit, SHA256 doğrulamalı.
- RIPEstat (RIPE NCC) — operatör algılama; Ayarlar'dan kapatılabilir.
- CommunityToolkit.Mvvm, H.NotifyIcon.Wpf, Serilog, Microsoft.Extensions.Hosting.
- Rubik, DM Mono (OFL), Lucide ikonları (ISC).

## Kritik dosyalar
- `deps.lock.json` — motor ve font hash'leri; yanlış hash motoru çalıştırmaz.
- `src/Ferrydpi.Core/Engines/Zapret/WinwsArgumentBuilder.cs` — strateji metninin komut satırına güvenli geçişi; yasaklı önekler burada.
- `strategies/strategies.json` — strateji listesi ve maliyetleri; sıra bulucunun hızını belirler.
- `src/Ferrydpi.Core/Logging/LogMasker.cs` — kişisel bilgilerin log ve rapordan çıkarılması.
- `src/Ferrydpi.App/app.manifest` — Release'te yönetici izni (Debug'da `app.debug.manifest`, asInvoker).
