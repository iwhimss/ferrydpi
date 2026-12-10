# Faz 2 — Motor ikilisi hattı ve lisanslar

**Sürüm:** v0.1.0
**Durum:** Bitti

## Amaç
Motor ikilileri repoya hiç girmeden, resmi release'lerden sabit sürüm ve sabit hash ile indirilip build çıktısına konur. Uygulama her başlatmada dosyaların bütünlüğünü doğrular. Lisans dosyaları tamamlanır.

## Etkilenecek dosyalar
- `engines.lock.json` — motor adı, sürüm, indirme URL'si, arşiv SHA256'sı, arşiv içinden alınacak dosyalar ve her birinin SHA256'sı
- `build/fetch-engines.ps1` — kilide göre indirir, doğrular, `artifacts/engines/` altına açar
- `src/Ferrydpi.App/Ferrydpi.App.csproj` — `artifacts/engines/**` dosyalarını çıktıda `engines/` altına kopyalama
- `src/Ferrydpi.Core/Engines/EngineIntegrity.cs`
- `LICENSE` (GPLv3 tam metni), `THIRD_PARTY_NOTICES.md`
- `.github/workflows/ci.yml` — build'den önce `fetch-engines.ps1`

## Adımlar
- [x] zapret'in güncel Windows release'ini incele: `winws.exe`, `cygwin1.dll`, `WinDivert.dll`, `WinDivert64.sys` ve hazır `fake/*.bin` dosyaları. Lisanslarını doğrula (zapret MIT, WinDivert LGPLv3/GPLv2, Cygwin LGPLv3).
- [x] `engines.lock.json` şemasını yaz. Bu sürümde sadece zapret var; ByeDPI v0.2'de eklenecek.
- [x] `fetch-engines.ps1`: idempotent; dosyalar zaten doğruysa indirmez. Hash uyuşmazsa build'i kırar. Proxy/engel durumunda anlaşılır hata verir.
- [x] Çıktı yerleşimi: `engines/zapret/{winws.exe, cygwin1.dll, WinDivert.dll, WinDivert64.sys}`, `engines/zapret/fake/*.bin`.
- [x] `EngineIntegrity`: çalışma zamanında, kilit dosyasından derleme anında üretilen gömülü hash tablosuyla karşılaştırır. Uyuşmazlıkta motor başlatılmaz; kullanıcıya "motor dosyaları bozulmuş ya da değiştirilmiş, yeniden indir" denir. Antivirüs karantinası ihtimali de ayrıca belirtilir.
- [x] `LICENSE`: GPLv3 tam metni (gnu.org'dan; indirmeden önce kullanıcı onayı).
- [x] `THIRD_PARTY_NOTICES.md`: zapret, WinDivert, Cygwin, Rubik, DM Mono, Lucide ve NuGet paketlerinin lisans adı, telif satırı ve kaynak bağlantısı. LGPL gereği WinDivert ve Cygwin için kaynak koduna erişim bağlantısı.
- [x] Hakkında ekranında (faz 7) gösterilmek üzere lisans metinlerini gömülü kaynak yap.

## Kabul kriterleri
- Temiz bir klonda `build/fetch-engines.ps1` + `dotnet build` ile motorlar çıktıda doğru yerde oluyor.
- Tek bir baytı değiştirilmiş `winws.exe` ile uygulama motoru başlatmayı reddedip anlaşılır mesaj veriyor.
- CI'da motorlar indirilip doğrulanıyor.

## Notlar
- WinDivert sürücüsü (`WinDivert64.sys`) imzalı geliyor; kendimiz değiştirmeyiz, yeniden imzalamayız.
- Kilit dosyası adı deps.lock.json oldu (motorlar + fontlar). Betik build/fetch-deps.ps1. Bu geliştirme makinesinde Defender zapret arşivini 'Trojan:Win32/Suschil!rfn' diye karantinaya aldı; motorlar burada yok, CI'da indirilip doğrulanacak. Yerelde -SkipEngines ile yalnızca fontlar alınır. Fake .bin dosyaları kullanılmıyor (bkz. DECISIONS).
