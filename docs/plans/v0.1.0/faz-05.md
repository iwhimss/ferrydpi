# Faz 5 — Erişim testleri ve strateji bulucu

**Sürüm:** v0.1.0
**Durum:** Devam ediyor

## Amaç
Uygulama, Discord'un web, gateway ve ses erişimini ayrı ayrı ölçer. Strateji listesini kullanıcının bağlantısında sırayla dener ve hepsini geçen en hafif stratejiyi seçer. Sonucu "Mesajlar çalışıyor / Ses çalışıyor" diliyle raporlar ve operatör bazında hatırlar.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/Probes/` — `IProbe`, `TlsProbe`, `HttpsProbe`, `GatewayProbe`, `VoiceProbe`, `DnsProbe`, `ProbeResult`
- `src/Ferrydpi.Core/Finder/StrategyFinder.cs`, `FinderProgress.cs`, `StrategyMemory.cs`
- `tests/Ferrydpi.Core.Tests/Finder/`

## Adımlar
- [ ] **Araştırma (ilk iş):** Discord ses erişimini oturum açmadan doğrulamanın yolu. Denenecekler: (a) ses sunucusuna IP discovery paketi göndermek, (b) `*.discord.media` uçlarına UDP/QUIC erişimi, (c) Discord'un ses bölgesi uçları. Sonuç bu dosyanın Notlar kısmına yazılır. Güvenilir bir yol yoksa yedek plan uygulanır: ses "doğrulanamadı" gösterilir ve Discord'da kısa bir manuel onay istenir.
- [ ] `DnsProbe`: sistem DNS'i ile çözülen IP'ler, bilinen engelleme/zehirleme cevaplarıyla karşılaştırılır. Yalnızca bilgi verir; DoH v0.6'da gelecek. Zehirleme varsa tanı raporuna ve log'a not düşülür.
- [ ] `TlsProbe`: `discord.com:443` için TCP bağlantısı + TLS el sıkışması (doğru SNI ile). Sıfırlama (RST), zaman aşımı ve sertifika hatası ayrı ayrı sınıflandırılır.
- [ ] `HttpsProbe`: `https://discord.com/api/v10/gateway` için GET; 200 ve beklenen JSON gelirse geçer.
- [ ] `GatewayProbe`: `wss://gateway.discord.gg/?v=10&encoding=json` bağlantısı; oturum açmadan gelen ilk `Hello` (op 10) mesajı beklenir, sonra bağlantı kapatılır.
- [ ] `VoiceProbe`: araştırma sonucuna göre.
- [ ] Ortak: her test 5 sn zaman aşımı, iptal edilebilir, sonuç `Geçti / Kaldı / Doğrulanamadı` + süre + sebep kodu.
- [ ] **Bulucu akışı:**
  1. Temel ölçüm: motor kapalıyken tüm testler. Hepsi geçerse "Engel yok" (bkz. plan.md açık sorular).
  2. Aday sıralaması: bu operatörde (ASN) daha önce çalışan stratejiler önce, sonra `tags` eşleşenler, sonra `cost` küçükten büyüğe.
  3. Her aday için: motoru başlat → 1,5 sn ısınma → testler (paralel) → motoru durdur.
  4. Tüm testleri geçen ilk aday seçilir. Hiçbiri tümünü geçmezse en çok testi geçen aday "kısmi" olarak önerilir (ör. mesaj var, ses yok) ve kullanıcıya bu açıkça söylenir.
  5. Erken çıkış: seçim yapılınca kalan adaylar denenmez. "Daha iyisini ara" seçeneği ile tam tarama yapılabilir.
- [ ] Protokol ayrımı: TCP ve UDP stratejileri ayrı denenip birleştirilebilir. Örneğin TCP için en hafif çalışan + UDP için en hafif çalışan tek bir winws argüman setinde birleşir. Bu, deneme sayısını çarpım yerine toplam olarak tutar.
- [ ] İlerleme olayları: aday sırası, aktif test, geçen süre, tahmini kalan süre. UI ve ileride sağlık kontrolü bunu kullanır.
- [ ] İptal: kullanıcı iptal edince motor kesin durur, sistem başlangıç durumuna döner.
- [ ] `StrategyMemory`: `state/strategy-memory.json` → ASN başına `{stratejiId, sonuç, tarih, başarı sayısı}`. Seçilen strateji ayarlara yazılır; sonraki Başlat'ta doğrudan kullanılır.
- [ ] Hızlı doğrulama: Başlat'ta kayıtlı strateji hafif bir testle (yalnızca TLS + gateway) kontrol edilir. Başarısızsa kullanıcıya "Strateji artık çalışmıyor, yeniden ara?" sorulur.
- [ ] Testler: sahte prob'larla sıralama, erken çıkış, kısmi sonuç, iptal, hafıza okuma/yazma.

## Kabul kriterleri
- Engelli bir bağlantıda bulucu en fazla ~3 dakikada çalışan bir strateji seçiyor (aday sayısına göre ölçülüp notlara yazılır).
- Sonuç ekranında web, gateway ve ses için ayrı durum var.
- İptal her aşamada motoru kapatıyor; Görev Yöneticisi'nde winws kalmıyor.
- İkinci açılışta kayıtlı strateji arama yapılmadan kullanılıyor.

## Notlar
- Testler yalnızca Discord'un kendi uçlarına gider; üçüncü taraf "bağlantı testi" servisi kullanılmaz.
