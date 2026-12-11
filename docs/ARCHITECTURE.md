# Mimari Haritası

> Ajanın kodun tamamını okumadan "neyin nerede olduğunu" bulabilmesi için yazılır.
> Yeni bir sistem, klasör ya da önemli bir dosya eklendiğinde güncellenir. Kod kopyalanmaz, sadece yönlendirme yapılır.

## Genel bakış
Tek bir WPF uygulaması (`Ferrydpi.exe`, yönetici olarak çalışır). Tüm mantık `Ferrydpi.Core` kütüphanesindedir, arayüz bilmez; `Ferrydpi.App` yalnızca WPF, tepsi ve DI bağlantısıdır. İki motor vardır: zapret (`winws.exe` + WinDivert sürücüsü, tüm trafiği işler) ve ByeDPI (`ciadpi.exe`, sürücüsüz yerel SOCKS5 proxy, "güvenli mod"). Motorlar ayrı süreç olarak Job Object içinde başlatılır; uygulama kapanırsa Windows motoru da kapatır. Aynı anda yalnızca bir motor çalışır. Strateji bulucu motoru sırayla adaylarla başlatır ve Discord'a gerçek bağlantı prob'larıyla test eder.

## Klasör haritası
| Yol | Ne içerir |
|-----|-----------|
| `src/Ferrydpi.Core/Control/` | `IConnection` (arayüzün konuştuğu tek giriş noktası), `ConnectionController` (yerel uygulaması): Başlat/Durdur/Ara/ses onayı |
| `src/Ferrydpi.Core/Ipc/` | Kontrol pipe'ı: sözleşme (`IpcMessage`, sürümlü JSON satırları), `IpcServer` (serviste), `RemoteConnection` (UI'da `IConnection`), `PipeIdentity` (ACL, süreç yolu doğrulaması) |
| `src/Ferrydpi.Core/Changes/` | `ChangeLedger` (iki aşamalı kayıt, `.bak`, ters sırada geri alma) ve değişiklik türleri: sürücü, servis, zamanlanmış görev |
| `src/Ferrydpi.Core/CoreServices.cs` | Uygulama ve servisin ortak DI kayıtları (`AddFerrydpiCore`) |
| `src/Ferrydpi.Core/Updates/` | `SemVersion`, imzalı `UpdateManifest`, `UpdateChecker` (GitHub releases, ETag, kanal), `UpdateDownloader` (devam, SHA256, kilitli dosya), `UpdateApplier` (sessiz kurulum / taşınabilir staging) |
| `src/Ferrydpi.Updater/` | Taşınabilir güncelleyici: eski dosyaları `previous/`'a taşır, yenileri kopyalar, yeni sürüm açılmazsa geri döner |
| `src/Ferrydpi.Service/` | İsteğe bağlı Windows servisi (`FerrydpiService`, LocalSystem): açılışta kayıtlı stratejiyi başlatır, pipe sunucusunu çalıştırır |
| `src/Ferrydpi.Core/Engines/` | `IEngine`, `ProcessEngine` (durum makinesi, yeniden başlatma), Job Object, bütünlük kontrolü (`EngineIntegrity`) |
| `src/Ferrydpi.Core/Engines/Zapret/` | `ZapretEngine`, `WinwsArgumentBuilder` (argüman dizisi, yasaklı önekler) |
| `src/Ferrydpi.Core/Engines/ByeDpi/` | `ByeDpiEngine` (port seçimi, `ProxyEndpoint`), `ByeDpiArgumentBuilder` (izinli seçenekler) |
| `src/Ferrydpi.Core/Apps/` | `DiscordLauncher`: kurulu Discord kanallarını bulur, proxy ile başlatır |
| `src/Ferrydpi.Core/Security/` | `SignatureVerifier` (Ed25519, güvenilen açık anahtarlar) |
| `src/Ferrydpi.Core/Strategies/` | Strateji modeli, `StrategyCatalog` (gömülü `strategies/strategies.json`), `RemoteStrategySource` (imzalı uzak liste + önbellek) |
| `src/Ferrydpi.Core/Health/` | Sağlık kontrolü: `HealthPolicy` (saf durum makinesi), `HealthMonitor` (döngü, tetikleyici), `HealthHistory` (24 saat), `InternetCheck` |
| `src/Ferrydpi.Core/GameCompat/` | Oyun uyumluluğu: `AntiCheatCatalog` (`Data/anticheat.json`), `GameCompatMonitor` (3 sn yoklama), `IGameModeTarget` |
| `src/Ferrydpi.Core/Dns/` | DNS koruması: `DohProvider` (+`Data/dns/providers.json`), `DnsMessage`, `DohResolver`/`CachingResolver`, `LocalDohForwarder` (Win10), `Win11NativeDoh` (netsh), `WindowsAdapterDns`, `DnsLedger`/`DnsRestore`, `DnsProtection` |
| `src/Ferrydpi.Core/Profiles/` | Profil modeli (`Data/profiles/*.json`: discord, roblox), `ProfileStore` (gömülü + `data/profiles/custom-*.json`, çakışma tespiti), `EntryValidator` ve `.ferryprofile` içe/dışa aktarma, hostlist yazıcı |
| `src/Ferrydpi.Core/Probes/` | DNS, TLS, HTTPS, Gateway, Ses prob'ları; `Socks5Client` (ByeDPI üzerinden ölçüm) |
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
| `tools/` | resx ve ikon üreticileri; `Ferrydpi.Sign` (`ferrydpi-sign` imza aracı) |
| `tests/Ferrydpi.Core.Tests/` | xUnit; motor ve prob'lar sahte nesnelerle test edilir |

## Ana akışlar
- **Başlat:** `HomeViewModel.Primary` → `ConnectionController.StartAsync` → kayıtlı strateji varsa (ve motoru seçili modda izinliyse) o motorun `StartAsync`'i, ör. `ZapretEngine.StartAsync` (bütünlük + yönetici + çakışma kontrolü → `WinwsArgumentBuilder` → Job Object içinde süreç) → 1,5 sn → `StrategyFinder.QuickVerifyAsync`. Kayıt yoksa ya da bozulduysa Strateji bulma akışına geçer.
- **Strateji bulma:** `ConnectionController.SearchAsync` → `StrategyFinder.FindAsync`: temel ölçüm (motorsuz, hepsi geçerse "Engel yok") → motor sırası (`EngineMode`: Otomatik = zapret, ByeDPI; Önce güvenli = ByeDPI, zapret; Yalnızca güvenli = ByeDPI) → her motor için aday sırası (ASN hafızası → operatör etiketi → maliyet) → her aday: başlat, ısınma, prob'lar paralel (ByeDPI'de SOCKS5 üzerinden), durdur → ilk tam geçen kazanır; motor hiç çalışamazsa (sürücü, yönetici, bütünlük) sıradakine geçilir → `AppSettings.SelectedStrategies` + `StrategyMemory`.
- **Güvenli mod:** ByeDPI bağlıyken ana eylem "Discord'u aç" → `AppActions.OpenDiscordAsync` → açık Discord için onay → `DiscordLauncher.Launch` (`Update.exe --processStart Discord.exe --process-start-args --proxy-server=socks5://…`). zapret sürücü hatası/çökme → `AppActions.SuggestSafeModeAsync` (oturumda bir kez).
- **Uzak strateji listesi:** `RemoteStrategySource.Start` (ilk açılıştan sonra, ayar açıksa) → GitHub raw, yedek jsDelivr → imza → şema → `listVersion` yeni mi → `minAppVersion` → `StrategyCatalog.Apply` + `cache/strategies.json`; 12 saatte bir.
- **Ses onayı:** ses giriş olmadan test edilemez; `ConnectionController.ConfirmVoiceAsync(false)` sıradaki ses stratejisine geçer.
- **Tanı raporu:** `AppActions.CreateReportAsync` → içerik listesi diyaloğu → kayıt yeri → `DiagnosticReportBuilder.Build` (loglar + ayarlar + son bulucu sonucu, `LogMasker` ile maskeli).
- **Açılış kurtarma:** `LifecycleService.Start` → `SessionStateStore.MarkLaunched` → `StartupRecovery.Run` (bizim klasörden yetim winws'i durdurur, kullanılmayan sürücüyü bildirir; temizlik kullanıcı onayıyla).
- **Servis modu:** açılışta `EngineHostSelector.TryServiceAsync` → servis kuruluysa başlatılır ve `RemoteConnection` bağlanır (sunucunun kurulum klasöründeki `Ferrydpi.Service.exe` olduğu doğrulanır); bütün `IConnection` çağrıları pipe'tan gider. Servis yoksa motor uygulama içinde çalışır. Servis kuruluyken motoru yalnızca servis başlatır. Ayarlar dosyası iki süreçte `Global\Ferrydpi.Settings` kilidiyle okunup yazılır.
- **Kapatma:** pencere kapatma → ayara göre tepsiye gizle ya da çık; çıkış → `Composition.Stop` (motor durur, Job Object kapanır) → temiz kapanış işaretlenir.

## Veri modeli
- `AppSettings` (`settings.json`): dil, tema, kapatma davranışı, bildirimler, ASN ve liste güncelleme izinleri, bağlantı modu (`EngineMode`), profil başına seçili strateji (motor + strateji id'leri + bulunduğu ASN).
- `state/strategy-memory.json`: ASN → çalışan strateji id'leri ve onaylar. `state/asn-cache.json`: ASN (IP yok), 24 saat. `state/session.json`: motor PID'i ve temiz kapanış bayrağı.
- Veri klasörü: kurulu modda `%ProgramData%\Ferrydpi`, taşınabilir modda (`portable.flag`) `<exe>\data`.

## Dış bağımlılıklar
- zapret v72.13 (`winws.exe`, `cygwin1.dll`) ve WinDivert 2.2 — paket yönlendirme motoru; ByeDPI v0.17.3 (`ciadpi.exe`) — güvenli mod. İkisi de `deps.lock.json` ile sabit, SHA256 doğrulamalı.
- GitHub raw / jsDelivr — imzalı strateji listesi; Ayarlar'dan kapatılabilir.
- BouncyCastle.Cryptography — Ed25519 imza doğrulama.
- RIPEstat (RIPE NCC) — operatör algılama; Ayarlar'dan kapatılabilir.
- CommunityToolkit.Mvvm, H.NotifyIcon.Wpf, Serilog, Microsoft.Extensions.Hosting.
- Rubik, DM Mono (OFL), Lucide ikonları (ISC).

## Kritik dosyalar
- `deps.lock.json` — motor ve font hash'leri; yanlış hash motoru çalıştırmaz.
- `src/Ferrydpi.Core/Engines/Zapret/WinwsArgumentBuilder.cs` — strateji metninin komut satırına güvenli geçişi; yasaklı önekler burada.
- `strategies/strategies.json` + `.sig` — strateji listesi ve imzası; her düzenlemeden sonra `ferrydpi-sign sign` (bkz. `docs/strategies.md`). Testler repodaki imzayı doğrular.
- `src/Ferrydpi.Core/Security/SignatureVerifier.cs` — güvenilen açık anahtarlar; anahtar döndürme burada yapılır.
- `src/Ferrydpi.Core/Logging/LogMasker.cs` — kişisel bilgilerin log ve rapordan çıkarılması.
- `src/Ferrydpi.App/app.manifest` — Release'te yönetici izni (Debug'da `app.debug.manifest`, asInvoker).
- **Güncelleme:** `UpdateChecker` (yalnızca UI süreci) → Hakkında'da onay → `UpdateCoordinator` indirir ve doğrular → motoru durdurur, `state/update-resume.json` yazar → kurulu: `setup.exe /SILENT /AUTOUPDATE=1` (kurulum servisi durdurup başlatır, sonunda `Ferrydpi.exe --updated`); taşınabilir: zip `cache/updates/staging-*`'a açılır, oradaki yeni `Ferrydpi.Updater.exe` dosyaları değiştirir ve `state/update-ok` bekler. Yeni sürüm açılışta not dosyasını okur ve gerekirse yeniden bağlanır.
- **Çoklu profil:** `ConnectionController.BuildRequest` açık profilleri kullanıcı sırasıyla tek `EngineRequest`'e koyar (zapret; ByeDPI yalnızca birincil profil). winws her profil için ayrı `--new` bölümü alır, ilk eşleşen bölüm kazanır. Profil aramasında diğer açık profiller `FinderOptions.OtherRuns` ile çalışmaya devam eder. Aç/kapa → `ApplyProfilesAsync` (ayarları ve kullanıcı profillerini yeniden okur, motoru yeni istekle başlatır).
- **DNS koruması:** `DnsProtection` motoru çalıştıran süreçte (servis ya da uygulama) yaşar; `ConnectionController.SetDnsProtectionAsync` ayarı kaydedip açar/kapatır, IPC'de `SetDns` komutu ve `IpcSnapshot.Dns`. Her değişiklikten önce `state/dns-ledger.json` yazılır. Süreç kapanırken geri yükler; açılışta önce kalıntıyı onarır, sonra tercihe göre yeniden açar. `SystemMaintenance` onarım ve kaldırmada defteri geri yükler.
- **Sağlık ve oyun modu:** İkisi de motoru çalıştıran süreçte (`ConnectionController` ve yanında `GameCompatMonitor`). Durumları `ConnectionStatus.Health` ve `ConnectionStatus.GameMode` ile IPC'den arayüze gelir. Oyun modunda arama yapılmaz, Başlat güvenli modla başlar; kayıtlı strateji değişmez.
- **Yardım:** `HelpViewModel` metinleri resx'ten okur; `ShellViewModel.OpenHelp(id)` derin bağlantı. `tools/gen_faq.py` aynı metinlerden `docs/SSS.md` ve `docs/FAQ.md` üretir.
- **Gelişmiş mod:** Ham komut `ConnectionStatus.Command` (`Engines/CommandText`), deneme `IConnection.TryStrategyAsync`. Kullanıcı stratejileri `Strategies/UserStrategyStore` (`state/user-strategies.json`); `StrategyCatalog.User` her zaman çözülür, `SearchUserStrategies` açıkken aramada önce gelir. Yazma işlemleri motoru çalıştıran süreçte (IPC `SaveTrial`, `RemoveUserStrategy`, `ImportStrategies`).
- **İzinler ve kanal (v1.0):** `Platform/SecureDirectory` kurulu sürümde veri klasörünü kilitler (servis ve yükseltilmiş uygulama açılışta gerekirse). Kararlı kanalda `UpdateChecker.Evaluate` imzalı manifestin `channel` alanını da denetler. Yüksek karşıtlıkta `ThemeManager` `Theme/Tokens.HighContrast.xaml` yükler.
