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
1. Releases sayfasından `Ferrydpi-X.Y.Z-win-x64-portable.zip` dosyasını indir ve bir klasöre çıkar.
2. `Ferrydpi.exe` dosyasını çalıştır (yönetici izni ister).
3. **Başlat**'a bas. İlk seferde Ferrydpi senin bağlantında çalışan stratejiyi arar (birkaç dakika sürebilir) ve kaydeder; sonraki açılışlarda birkaç saniyede bağlanır.
4. Ses için Discord'da bir sesli kanala gir ve Ferrydpi'nin "Ses çalışıyor mu?" sorusunu yanıtla.

Pencereyi kapatınca Ferrydpi tepside çalışmaya devam eder; tamamen çıkmak için tepsi ikonuna sağ tıklayıp **Çıkış**'ı seç. Ayarlar ve loglar zip'in çıktığı klasördeki `data/` altında tutulur; klasörü silmek uygulamayı tamamen kaldırır (önce Ayarlar → Sürücüyü temizle).

## Derleme
```powershell
./build/fetch-deps.ps1      # motorlar ve fontlar, hash doğrulamalı
dotnet build Ferrydpi.sln
dotnet test Ferrydpi.sln
./build/package.ps1         # taşınabilir zip: artifacts/release/
```

## Şu anki kapsam (v0.2)
zapret motoru ve sürücüsüz güvenli mod (ByeDPI), Discord profili, iki motoru da deneyen strateji bulucu, Başlat/Durdur, güvenli modda "Discord'u aç", imzalı ve uzaktan güncellenen strateji listesi, log ekranı, Türkçe + İngilizce arayüz, sistem tepsisi, "Sürücüyü temizle", tanı raporu ve operatör algılama.

Sonraki sürümler: servis kurulumu, tam kaldırıcı, otomatik güncelleme, çoklu profil, DoH, oyun uyumluluk modu. Ayrıntılı yol haritası: [docs/GDD.md](docs/GDD.md).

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
Proje belgeleri `docs/` altında: mimari, kararlar, tasarım dili ve sürüm planları. Kod yorumları ve commit mesajları İngilizce.

## Lisans
GPLv3. Üçüncü taraf bileşenler: zapret (MIT), ByeDPI (MIT), WinDivert (LGPLv3 / GPLv2), Rubik ve DM Mono fontları (SIL OFL), Lucide ikonları (ISC).

---

## English summary
Ferrydpi is a Windows tool that unblocks Discord (text **and** voice) and other sites blocked in Turkey, without requiring any technical knowledge. It does not implement its own DPI bypass. It wraps zapret (winws) and ByeDPI with an automatic strategy finder, a one-button UI, good logging, and a clean uninstall. There is no telemetry. The UI is available in Turkish and English. Requires Windows 10 1809+ / 11 x64. Licensed under GPLv3. **Status:** v0.2.0 beta (adds a driver-free safe mode via ByeDPI and a signed, remotely updated strategy list), portable zip on the Releases page.
