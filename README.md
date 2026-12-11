# Ferrydpi

Türkiye'de erişim engeli olan Discord'u (mesajlar **ve** sesli kanallar) ve diğer engelli siteleri, teknik bilgi gerektirmeden açmak için bir Windows aracı.

> **Durum:** v0.1.0 beta. Taşınabilir zip [Releases](https://github.com/iwhimss/ferrydpi/releases) sayfasında.

*English summary below.*

## Ne yapar?
Ferrydpi bir DPI motoru yazmaz. Olgun ve test edilmiş motorları ([zapret](https://github.com/bol-van/zapret) / winws ve [ByeDPI](https://github.com/hufrea/byedpi)) kullanır ve üstüne şunları ekler:

- **Otomatik strateji bulucu:** Hazır strateji listesini senin bağlantında sırayla dener. Discord web, gateway ve ses sunucusu erişimini ayrı ayrı test eder, çalışan en hafif stratejiyi seçer. Sonucu "Mesajlar çalışıyor / Ses çalışıyor" diye anlaşılır gösterir.
- **Tek tuş:** Normal kullanıcı yalnızca Başlat/Durdur butonunu görür.
- **Yalnızca seçili trafik:** Sadece seçili profillerin (Discord, Roblox, kendi listen) trafiğine dokunur.
- **İz bırakmadan kaldırma:** Değiştirilen her şey yedeklenir, kaldırırken geri yüklenir.
- **İyi log ve tanı raporu:** Sorun bildirirken GitHub issue'ya eklenebilecek, kişisel bilgileri maskelenmiş bir zip.
- **Telemetri yok.** Her dış istek (güncelleme kontrolü, operatör algılama) Ayarlar'dan kapatılabilir.

## Kullanım
1. Releases sayfasından `Ferrydpi-X.Y.Z-win-x64-setup.exe` kurulum dosyasını indirip kur. Kurmadan kullanmak istersen `...-portable.zip` dosyasını bir klasöre çıkar.
2. Ferrydpi'yi Başlat menüsünden ya da `Ferrydpi.exe` ile aç (yönetici izni ister). Her açılışta izin istemesin diye Ayarlar → Başlangıç → "Oturum açınca Ferrydpi'yi başlat" seçeneğini açabilirsin.
3. **Başlat**'a bas. İlk seferde Ferrydpi senin bağlantında çalışan stratejiyi arar (birkaç dakika sürebilir) ve kaydeder; sonraki açılışlarda birkaç saniyede bağlanır.
4. Ses için Discord'da bir sesli kanala gir ve Ferrydpi'nin "Ses çalışıyor mu?" sorusunu yanıtla.

Pencereyi kapatınca Ferrydpi tepside çalışmaya devam eder; tamamen çıkmak için tepsi ikonuna sağ tıklayıp **Çıkış**'ı seç. Kurulu sürümde ayarlar ve loglar `C:\ProgramData\Ferrydpi` altındadır; Windows'un "Uygulamalar" ekranından kaldırmak Ferrydpi'nin yaptığı her değişikliği geri alır. Taşınabilir sürümde veriler `data/` klasöründedir; klasörü silmeden önce Ayarlar → "Ferrydpi'yi sistemden temizle".

Windows açılınca (oturum açmadan da) bağlanmak için kurulu sürümde Ayarlar → Başlangıç → "Windows açılınca bağlan (servis)".

## Derleme
```powershell
./build/fetch-deps.ps1      # motorlar ve fontlar, hash doğrulamalı
dotnet build Ferrydpi.sln
dotnet test Ferrydpi.sln
./build/package.ps1         # taşınabilir zip + kurulum dosyası (Inno Setup 6 gerekir): artifacts/release/
```

## Şu anki kapsam (v1.0)
İlk kararlı sürüm. İleri kullanıcılar için Gelişmiş mod (ham komut, parametre deneme, kendi stratejilerini kaydetme ve paylaşma). Sağlık kontrolü, oyun uyumluluk modu (anti-cheat açılınca güvenli moda geçiş) ve uygulama içi yardım ([SSS](docs/SSS.md)). İsteğe bağlı DNS koruması (DoH): DNS zehirlemesi olan ağlarda sorgular şifreli gider, eski ayarlar her zaman geri yüklenir. Birden çok profil: Discord, Roblox ve kendi alan adı listelerin (içe/dışa aktarılabilir), her biri kendi stratejisiyle. Uygulama içinden imzalı otomatik güncelleme (kurulu ve taşınabilir sürüm). Kurulum dosyası ve tam kaldırıcı, isteğe bağlı arka plan servisi, oturum açılışında başlatma, değişiklik defteri, "Onar ve temizle".

zapret motoru ve sürücüsüz güvenli mod (ByeDPI), Discord profili, iki motoru da deneyen strateji bulucu, Başlat/Durdur, güvenli modda "Discord'u aç", imzalı ve uzaktan güncellenen strateji listesi, log ekranı, Türkçe + İngilizce arayüz, sistem tepsisi, "Sürücüyü temizle", tanı raporu ve operatör algılama.

Sonraki sürümler: DoH, oyun uyumluluk modu. Ayrıntılı yol haritası: [docs/GDD.md](docs/GDD.md).

## Gereksinimler
- Windows 10 (1809 ve üstü) veya Windows 11, 64-bit (x64)
- Yönetici izni (WinDivert sürücüsü için)

## Güvenlik notları
- WinDivert sürücüsü bazı antivirüslerde yanlış alarm verebilir. Ferrydpi Windows Defender'ı veya başka bir güvenlik ayarını **asla** kendisi kapatmaz.
- WinDivert bazı anti-cheat yazılımlarıyla (Vanguard, FACEIT, EAC vb.) çakışabilir. Bu oyunları oynarken motoru durdur.
- İndirilen tüm motor ve güncelleme dosyaları hash ile doğrulanır.

## Teknoloji
C# .NET 8 + WPF. Dağıtım GitHub Releases üzerinden: kurulum dosyası (.exe) ve taşınabilir zip. .NET çalışma zamanı uygulamayla birlikte gelir.

## Katkı
Katkı rehberi: [CONTRIBUTING.md](CONTRIBUTING.md). Güvenlik açıkları için: [SECURITY.md](SECURITY.md) (lütfen herkese açık issue açma). Proje belgeleri `docs/` altında: mimari, kararlar, tasarım dili ve sürüm planları.

## Lisans
GPLv3. Üçüncü taraf bileşenler: zapret (MIT), ByeDPI (MIT), WinDivert (LGPLv3 / GPLv2), Rubik ve DM Mono fontları (SIL OFL), Lucide ikonları (ISC).

---

## English summary
Ferrydpi is a Windows tool that unblocks Discord (text **and** voice) and other sites blocked in Turkey, without requiring any technical knowledge. It does not implement its own DPI bypass. It wraps zapret (winws) and ByeDPI with an automatic strategy finder, a one-button UI, good logging, and a clean uninstall. There is no telemetry. The UI is available in Turkish and English. Requires Windows 10 1809+ / 11 x64. Licensed under GPLv3. **Status:** v1.0.0 (first stable release): advanced mode (raw engine command, parameter trials, own strategies with sharing), health check, game compatibility mode, built-in help ([FAQ](docs/FAQ.md)), optional DNS protection (DoH, with full restore), multiple profiles (Discord, Roblox, custom domain lists), signed in-app updates, installer with full uninstall, optional Windows service, driver-free safe mode (ByeDPI), signed remote strategy list. Installer and portable zip on the Releases page.
