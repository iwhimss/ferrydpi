# Faz 3 — Defender rehberi, SSS ve sürüm sonu

**Sürüm:** v0.7.0
**Durum:** Bekliyor

## Amaç
Antivirüs yanlış alarm verdiğinde kullanıcı ne olduğunu ve ne yapabileceğini uygulamanın içinden öğrenir. Ferrydpi hiçbir güvenlik ayarını kendisi değiştirmez.

## Etkilenecek dosyalar
- `docs/SSS.md` (TR) ve `docs/FAQ.md` (EN)
- `src/Ferrydpi.App/Views/HelpView` — uygulama içi SSS (gömülü, çevrimdışı)
- `src/Ferrydpi.Core/Engines/EngineIntegrity.cs` — karantina tespiti iyileştirmesi
- Sürüm sonu dosyaları

## Adımlar
- [ ] Karantina tespiti: motor dosyası eksikse ya da erişim reddediliyorsa, Defender'ın tehdit geçmişinde (`MSFT_MpThreatDetection`, salt okunur) ilgili kayıt aranır. Varsa kullanıcıya "Windows Defender bu dosyayı karantinaya aldı" denir ve rehbere yönlendirilir.
- [ ] Bilgi ekranı: neden yanlış alarm olduğu (WinDivert paket yakalama sürücüsü), dosyaların resmi kaynaktan geldiği ve hash'lerinin nasıl doğrulanacağı, Defender'da istisna ekleme adımları (kullanıcı kendisi yapar; Ferrydpi istisna eklemez, Defender'ı kapatmaz). Ayrıca VirusTotal sonuç bağlantısı ve sorun bildirme.
- [ ] SSS içeriği: Discord ses neden çalışmıyor, güvenli mod nedir, anti-cheat ve mavi ekran, DNS koruması tüm sistemi etkiler mi, verilerim nereye gidiyor (telemetri yok), nasıl tamamen kaldırırım, operatör değişince ne olur.
- [ ] SSS'teki her başlık hata ekranlarından doğrudan bağlanabilir (derin bağlantı).
- [ ] Sürüm sonu: TEST.md, CHANGELOG, sürüm, STATE, GDD, ARCHITECTURE, README (SSS bağlantısı).

## Kabul kriterleri
- `winws.exe` karantinaya alınmış gibi taklit edildiğinde kullanıcı doğru açıklamayı ve rehber bağlantısını görüyor.
- SSS tamamen çevrimdışı açılıyor, TR ve EN eksiksiz.

## Notlar
- 
