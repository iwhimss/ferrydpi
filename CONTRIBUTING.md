# Katkı rehberi / Contributing

## Türkçe

Ferrydpi'ye katkı vermenin en kolay yolları:

- **Sorun bildirmek:** Uygulamada Ayarlar > **Tanı raporu oluştur**, ardından GitHub'da "Sorun bildirimi" şablonu. Rapor IP adresi, kullanıcı adı ve makine adı içermez.
- **Çalışan strateji paylaşmak:** Gelişmiş mod > Kendi stratejilerim > **Kopyala**, ardından "Çalışan strateji" şablonu. Süreç: [docs/strategies.md](docs/strategies.md).
- **Çeviri düzeltmek:** Tüm arayüz metinleri tek dosyada: `src/Ferrydpi.App/Resources/strings.tsv` (anahtar, İngilizce, Türkçe). Değiştirdikten sonra `python tools/gen_resx.py`. Yardım metinleri değiştiyse `python tools/gen_faq.py` de çalıştır.

### Kod

- Gereken: Windows 10 1809+ / 11, .NET 8 SDK. Motorları ve fontları indirmek için `./build/fetch-deps.ps1` (hash ile doğrulanır).
- Derleme ve test: `dotnet build`, `dotnet test`. Uygulama yönetici olarak çalışır: `dotnet run --project src/Ferrydpi.App`.
- Arayüz görüntüleri: `Ferrydpi.exe --snap <klasör>` tüm sayfaları açık, koyu ve yüksek karşıtlıkta kaydeder.
- Önce `docs/ARCHITECTURE.md`, arayüz işinde `docs/DESIGN.md`. Kalıcı kararlar `docs/DECISIONS.md` içinde.
- Kod yorumları ve commit mesajları İngilizce. Arayüze gömülü metin yazma, `strings.tsv`'ye ekle. Emoji kullanma; ikonlar Lucide (outline).

### Kırmızı çizgiler

Bu kurallara uymayan katkılar kabul edilmez:

- Telemetri yok. Yeni bir dış ağ isteği Ayarlar'dan kapatılabilir olmalı.
- Sistemi değiştiren her işlem (sürücü, servis, DNS, proxy) önce yedeklenir, açık onay ister ve kaldırmada geri alınır.
- Dışarıdan inen her dosya hash ya da imza ile doğrulanmadan kullanılmaz.
- Loglarda ve raporlarda IP, kullanıcı adı ve makine adı maskelenir.
- Ferrydpi Defender'ı ya da başka bir güvenlik ayarını asla kapatmaz, istisna eklemez.
- Motor ikilileri (winws, WinDivert, ByeDPI) elle değiştirilmez; yalnızca resmi release'ten, hash güncellenerek.

## English

- **Bug reports:** Settings > **Create diagnostic report**, then the "Bug report" issue template. The report contains no IP address, user name or machine name.
- **Working strategies:** Advanced mode > My strategies > **Copy**, then the "Working strategy" template. Process: [docs/strategies.md](docs/strategies.md) (Turkish).
- **Translations:** every UI string is in `src/Ferrydpi.App/Resources/strings.tsv` (key, English, Turkish); run `python tools/gen_resx.py` afterwards (and `python tools/gen_faq.py` for help texts).
- **Code:** Windows 10 1809+ / 11 and the .NET 8 SDK; `dotnet build`, `dotnet test`; the app runs elevated. Read `docs/ARCHITECTURE.md` first and `docs/DESIGN.md` for UI work. Comments and commit messages in English.
- **Hard rules:** no telemetry (any new network request must be optional), every system change is backed up, confirmed and undone on uninstall, every download is verified, personal data is masked in logs, security software is never disabled, engine binaries come only from official releases.
