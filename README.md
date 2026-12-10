# Ferrydpi

Türkiye'de erişim engeli olan Discord'u (mesajlar **ve** sesli kanallar) ve diğer engelli siteleri, teknik bilgi gerektirmeden açmak için bir Windows aracı.

> **Durum:** Planlama aşamasında. Henüz indirilebilir bir sürüm yok.

*English summary below.*

## Ne yapar?
Ferrydpi bir DPI motoru yazmaz. Olgun ve test edilmiş motorları ([zapret](https://github.com/bol-van/zapret) / winws ve [ByeDPI](https://github.com/hufrea/byedpi)) kullanır ve üstüne şunları ekler:

- **Otomatik strateji bulucu:** Hazır strateji listesini senin bağlantında sırayla dener. Discord web, gateway ve ses sunucusu erişimini ayrı ayrı test eder, çalışan en hafif stratejiyi seçer. Sonucu "Mesajlar çalışıyor / Ses çalışıyor" diye anlaşılır gösterir.
- **Tek tuş:** Normal kullanıcı yalnızca Başlat/Durdur butonunu görür.
- **Yalnızca seçili trafik:** Sadece seçili profillerin (Discord, Roblox, kendi listen) trafiğine dokunur.
- **İz bırakmadan kaldırma:** Değiştirilen her şey yedeklenir, kaldırırken geri yüklenir.
- **İyi log ve tanı raporu:** Sorun bildirirken GitHub issue'ya eklenebilecek, kişisel bilgileri maskelenmiş bir zip.
- **Telemetri yok.** Her dış istek (güncelleme kontrolü, operatör algılama) Ayarlar'dan kapatılabilir.

## İlk sürüm (v0.1) kapsamı
zapret motoru, Discord profili, strateji bulucu, Başlat/Durdur, log ekranı, Türkçe + İngilizce arayüz, sistem tepsisi, "Sürücüyü temizle", tanı raporu ve operatör algılama.

Sonraki sürümler: ByeDPI (sürücüsüz) modu, servis kurulumu, tam kaldırıcı, otomatik güncelleme, uzaktan güncellenen strateji listesi, çoklu profil, DoH, oyun uyumluluk modu. Ayrıntılı yol haritası: [docs/GDD.md](docs/GDD.md).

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
Ferrydpi is a Windows tool that unblocks Discord (text **and** voice) and other sites blocked in Turkey, without requiring any technical knowledge. It does not implement its own DPI bypass. It wraps zapret (winws) and ByeDPI with an automatic strategy finder, a one-button UI, good logging, and a clean uninstall. There is no telemetry. The UI is available in Turkish and English. Requires Windows 10 1809+ / 11 x64. Licensed under GPLv3. **Status:** planning, no release yet.
