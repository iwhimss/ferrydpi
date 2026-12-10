# Faz 1 — Çözüm iskeleti ve altyapı

**Sürüm:** v0.1.0
**Durum:** Bekliyor

## Amaç
Boş ama çalışan bir uygulama: yönetici olarak açılan, tek örnek çalışan, ayarları okuyup yazan, seviyeli ve maskelenmiş log tutan, Türkçe/İngilizce dil değiştirebilen bir WPF penceresi. CI her push'ta derleyip testleri koşar.

## Etkilenecek dosyalar
- `Ferrydpi.sln`, `Directory.Build.props` (ortak ayarlar, `<Version>0.1.0</Version>`, nullable, uyarılar hata), `global.json` (.NET 8 SDK sabitleme)
- `src/Ferrydpi.Core/` — `Settings/`, `Logging/`, `Paths/`, `Localization/` (kültür seçimi)
- `src/Ferrydpi.App/` — `App.xaml`, `app.manifest` (requireAdministrator, Windows 10/11 supportedOS, PerMonitorV2 DPI), `Resources/Strings.resx` + `Strings.en.resx`
- `tests/Ferrydpi.Core.Tests/`
- `.github/workflows/ci.yml`
- `.editorconfig`, `.gitattributes` (satır sonu kuralları)

## Adımlar
- [ ] Çözümü ve üç projeyi oluştur (`net8.0-windows` App, `net8.0` Core, xUnit test).
- [ ] `Directory.Build.props`: sürüm, `TreatWarningsAsErrors`, `Nullable`, `ImplicitUsings`, `InvariantGlobalization=false` (Türkçe kültür için).
- [ ] `.editorconfig` + `.gitattributes` (`* text=auto`, `.ps1` / `.iss` CRLF).
- [ ] `app.manifest`: `requireAdministrator`, uzun yol desteği, DPI ayarları.
- [ ] Generic Host (Microsoft.Extensions.Hosting) ile DI. App başlangıcında host kurulur, pencereler DI'dan alınır.
- [ ] Tek örnek: global mutex `Global\Ferrydpi.SingleInstance`. İkinci açılışta named pipe ile ilk örneğe "pencereni göster" mesajı gönderilip çıkılır.
- [ ] `AppPaths`: veri klasörü (ProgramData ya da `portable.flag` ile `<exe>\data`), alt klasörler `logs/`, `state/`, `cache/`.
- [ ] `SettingsStore`: `settings.json`, şema sürümü alanı, atomik yazma (geçici dosya + değiştir), bozuk dosyada yedeğe alıp varsayılana dönme. İlk alanlar: dil, tema, dış istek izinleri (`allowAsnLookup`, ileride `allowUpdateCheck`), ilk açılış tamamlandı mı, kapatma davranışı.
- [ ] Loglama: Serilog, `logs/ferrydpi-.log` günlük dönen, 7 dosya / 10 MB sınırı. Seviyeler: Bilgi / Uyarı / Hata (+ geliştirmede Debug).
- [ ] `LogMasker` enricher/formatter: IPv4/IPv6 (son okteti değil tamamını maskeler, yerel 127.x ve özel ağlar hariç), Windows kullanıcı adı, makine adı, kullanıcı profil yolu (`C:\Users\<ad>` → `C:\Users\***`).
- [ ] Bellek içi log halkası (son 2000 kayıt). Log ekranı (faz 7) ve tanı raporu (faz 6) bunu kullanacak.
- [ ] Yerelleştirme: resx tabanlı `Loc` servisi + XAML markup extension (`{loc:Str Key}`), çalışırken dil değişimi (yeniden başlatmadan). Varsayılan dil `CultureInfo.InstalledUICulture` Türkçe ise `tr`, değilse `en`.
- [ ] Global hata yakalayıcı (`DispatcherUnhandledException`, `AppDomain.UnhandledException`, `TaskScheduler.UnobservedTaskException`): log + kullanıcıya sade hata penceresi + "Tanı raporu oluştur" yönlendirmesi (faz 6'da bağlanır).
- [ ] Testler: `LogMasker`, `SettingsStore` (bozuk dosya, şema yükseltme), `AppPaths` (portable).
- [ ] CI: `windows-latest`, `dotnet build -c Release` + `dotnet test`.

## Kabul kriterleri
- Uygulama UAC onayıyla açılıyor; ikinci kez açılınca mevcut pencere öne geliyor.
- Dil değişimi anında uygulanıyor ve ayarlarda kalıcı oluyor.
- Log dosyasında kullanıcı adı, makine adı ve genel IP görünmüyor (testle doğrulanmış).
- CI yeşil.

## Notlar
- 
