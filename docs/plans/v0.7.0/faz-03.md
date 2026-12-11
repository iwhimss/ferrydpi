# Faz 3 — Defender rehberi, SSS ve sürüm sonu

**Sürüm:** v0.7.0
**Durum:** Bitti

## Amaç
Antivirüs yanlış alarm verdiğinde kullanıcı ne olduğunu ve ne yapabileceğini uygulamanın içinden öğrenir. Ferrydpi hiçbir güvenlik ayarını kendisi değiştirmez.

## Etkilenecek dosyalar
- `docs/SSS.md` (TR) ve `docs/FAQ.md` (EN)
- `src/Ferrydpi.App/Views/HelpView` — uygulama içi SSS (gömülü, çevrimdışı)
- `src/Ferrydpi.Core/Engines/EngineIntegrity.cs` — karantina tespiti iyileştirmesi
- Sürüm sonu dosyaları

## Adımlar
- [x] Karantina tespiti: motor dosyası eksikse ya da erişim reddediliyorsa, Defender'ın tehdit geçmişinde (`MSFT_MpThreatDetection`, salt okunur) ilgili kayıt aranır. Varsa kullanıcıya "Windows Defender bu dosyayı karantinaya aldı" denir ve rehbere yönlendirilir.
- [x] Bilgi ekranı: neden yanlış alarm olduğu (WinDivert paket yakalama sürücüsü), dosyaların resmi kaynaktan geldiği ve hash'lerinin nasıl doğrulanacağı, Defender'da istisna ekleme adımları (kullanıcı kendisi yapar; Ferrydpi istisna eklemez, Defender'ı kapatmaz). Ayrıca VirusTotal sonuç bağlantısı ve sorun bildirme.
- [x] SSS içeriği: Discord ses neden çalışmıyor, güvenli mod nedir, anti-cheat ve mavi ekran, DNS koruması tüm sistemi etkiler mi, verilerim nereye gidiyor (telemetri yok), nasıl tamamen kaldırırım, operatör değişince ne olur.
- [x] SSS'teki her başlık hata ekranlarından doğrudan bağlanabilir (derin bağlantı).
- [x] Sürüm sonu: TEST.md, CHANGELOG, sürüm, STATE, GDD, ARCHITECTURE, README (SSS bağlantısı).

## Kabul kriterleri
- `winws.exe` karantinaya alınmış gibi taklit edildiğinde kullanıcı doğru açıklamayı ve rehber bağlantısını görüyor.
- SSS tamamen çevrimdışı açılıyor, TR ve EN eksiksiz.

## Notlar
- Karantina tespiti `Platform/DefenderHistory.cs`: `Get-MpThreatDetection` (salt okunur, PowerShell) çıktısında motor klasörü aranıyor; WMI paketi eklenmedi. Motor dosyası hatasında Ana ekran "Windows Defender karantinaya aldı" der ve "Ne yapabilirim?" düğmesi Yardım'daki antivirüs başlığına götürür.
- Yardım sayfası (`HelpView`, menüde Ayarlar ile Hakkında arasında): 8 başlık, metinler resx'te (çevrimdışı, TR/EN). Derin bağlantı `ShellViewModel.OpenHelp(topicId)`; açılan başlık vurgulanır ve görünüme kaydırılır. Şimdilik yalnızca motor dosyası hatası bağlanıyor; diğer hata ekranları mevcut eylemlerini koruyor.
- VirusTotal için sabit bağlantı yerine "dosyayı yükle" ve sürümler sayfasındaki SHA256SUMS.txt; her sürümün hash'i farklı olduğundan sabit bağlantı eskirdi.
- `docs/SSS.md` ve `docs/FAQ.md`, `tools/gen_faq.py` ile aynı metinlerden üretiliyor. 
- Defender rehberi, SSS ve sürüm sonu tamam
