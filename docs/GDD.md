# Ferrydpi — Yol Haritası

> Projede olacak sistemlerin listesi. Aşırı detaya girilmez; detay, sürümün plan dosyasında yazılır.
> Her sürümde bu listeden uygun bir sistem seçilir. İstenildiği zaman ekleme ve çıkarma yapılabilir.

## Vizyon
Türkiye'de erişim engeli olan Discord'u (mesaj + ses) ve diğer engelli siteleri, teknik bilgisi olmayan bir Windows kullanıcısının kurup tek tuşla açabileceği bir DPI aşma aracı. Motor sıfırdan yazılmaz: zapret (winws) ve ByeDPI motor olarak kullanılır; Ferrydpi bunların üstüne çalışan stratejiyi otomatik bulan, iyi log tutan, kolay kurulup iz bırakmadan kaldırılan bir arayüz koyar. Var olan araçların (GoodbyeDPI, SplitWire-Turkey, zapret) "herkeste çalışmıyor / ses açılmıyor / kurulumu teknik" sorunlarını çözmeyi hedefler.

## Hedef kullanıcı
- Türkiye'deki, Discord'a (özellikle sesli kanallara) erişemeyen, teknik bilgisi olmayan Windows 10/11 kullanıcıları.
- Roblox gibi diğer engelli servislere erişmek isteyen oyuncular.
- İkincil: Stratejiyi elle ayarlamak isteyen ileri kullanıcılar (Gelişmiş mod).

## Platform ve teknoloji
- **Platform:** Windows 10 (1809+) ve Windows 11, sadece x64. ARM64'te WinDivert sürücüsü olmadığı için ileride yalnızca ByeDPI moduyla düşünülebilir.
- **Dil / UI:** C# .NET 8 + WPF. Uygulama yönetici izniyle çalışır (manifest).
- **Arayüz dili:** Türkçe + İngilizce (resx kaynakları). Varsayılan: Windows dili Türkçe ise Türkçe, değilse İngilizce; Ayarlar'dan değiştirilebilir.
- **Motorlar:** zapret/winws (WinDivert sürücüsü, TCP + UDP/QUIC) varsayılan; ByeDPI (sürücüsüz yerel SOCKS proxy) güvenli mod. İkili dosyalar resmi release'lerden alınır, hash ile doğrulanır, lisans bildirimleri `THIRD_PARTY_NOTICES` dosyasında tutulur.
- **Dağıtım:** GitHub Releases. Inno Setup kurulum `.exe` + taşınabilir zip. .NET 8 self-contained (kullanıcı runtime kurmaz).
- **Lisans:** GPLv3 (zapret MIT, ByeDPI MIT, WinDivert LGPLv3/GPLv2 — değiştirilmeden ayrı dosya olarak dağıtılır).
- **Gizlilik:** Telemetri yok. Dış istekler (güncelleme kontrolü, ASN sorgusu, DoH) ilk açılışta açıklanır, her biri Ayarlar'dan kapatılabilir. Tanı raporu yalnızca kullanıcı isterse oluşturulur.

## Sistemler
| Sistem | Kısa açıklama | Öncelik | Durum | Sürüm |
|--------|---------------|---------|-------|-------|
| zapret motor yönetimi | winws'i stratejiyle başlat/durdur, süreç ve WinDivert durumunu izle | Yüksek | Bitti | v0.1.0 |
| Discord profili | Discord host listesi (web, gateway, CDN, ses UDP aralıkları); sadece bu trafiğe dokunulur | Yüksek | Bitti | v0.1.0 |
| Strateji bulucu | Hazır listeyi sırayla dener; web (TCP/TLS), gateway (websocket), ses (UDP) ayrı test (ses giriş gerektirdiği için kullanıcı onayıyla); çalışan en hafif stratejiyi seçer; "Mesajlar / Ses çalışıyor" gösterir | Yüksek | Bitti | v0.1.0 |
| Ana ekran | Büyük durum göstergesi + tek Başlat/Durdur + profil kartı | Yüksek | Bitti | v0.1.0 |
| Loglama + log ekranı | Seviyeli log (bilgi/uyarı/hata), dosya döndürme, uygulama içi görüntüleme | Yüksek | Bitti | v0.1.0 |
| Çoklu dil (TR/EN) | resx altyapısı, sistem diline göre varsayılan, Ayarlar'dan seçim | Yüksek | Bitti | v0.1.0 |
| Sistem tepsisi (temel) | Durum ikonu (çalışıyor/durdu/hata), hızlı aç-kapa | Yüksek | Bitti | v0.1.0 |
| Sürücü temizleme | WinDivert servisini durdurup silen "Sürücüyü temizle" (tam kaldırıcının ön adımı) | Yüksek | Bitti | v0.1.0 |
| Operatör (ASN) algılama | Operatörü ASN ile bulur; o operatörde çalışmış stratejiler önce denenir | Orta | Bitti | v0.1.0 |
| Tanı raporu | Windows sürümü, operatör, strateji, test sonuçları ve son loglar tek zip'te; kişisel bilgiler maskelenir | Orta | Bitti | v0.1.0 |
| ByeDPI modu | Sürücüsüz güvenli mod; zapret çalışmazsa geçiş; strateji bulucu iki motoru da test eder | Yüksek | Planlandı | v0.2.0 |
| Uzak strateji listesi | Strateji listesi repodaki JSON'dan, uygulamadan bağımsız ve Ed25519 imzalı güncellenir | Yüksek | Planlandı | v0.2.0 |
| Tam kaldırma + geri dönüş | Değişiklik defteri; kaldırıcı her şeyi geri yükler; "Onar / temizle"; Inno Setup kurulum | Yüksek | Planlandı | v0.3.0 |
| Servis olarak kurulum | İsteğe bağlı, Windows açılışında otomatik başlayan servis (+ zamanlanmış görev seçeneği) | Orta | Planlandı | v0.3.0 |
| Sistem geri yükleme noktası | İlk kurulumda isteğe bağlı geri yükleme noktası | Düşük | Planlandı | v0.3.0 |
| Otomatik güncelleme | GitHub Releases kontrolü, onay, indirme, imza/hash doğrulama, kurulum | Yüksek | Planlandı | v0.4.0 |
| Çoklu profil arayüzü | Discord, Roblox ve kullanıcı tanımlı alan adı listeleri; profil başına strateji | Orta | Planlandı | v0.5.0 |
| DNS koruması (DoH) | DNS zehirlemesine karşı DoH; eski ayarlar yedeklenir, kaldırmada geri yüklenir | Orta | Planlandı | v0.6.0 |
| Sağlık kontrolü | Çalışırken periyodik erişim testi; bozulursa bildirim + tek tıkla yeniden arama | Orta | Planlandı | v0.7.0 |
| Oyun uyumluluk modu | Bilinen anti-cheat süreçleri (Vanguard, FACEIT, EAC...) açılınca motoru durdur ya da ByeDPI'a geç | Orta | Planlandı | v0.7.0 |
| Defender bilgi ekranı + SSS | WinDivert yanlış alarmını açıklar; uygulama Defender'ı asla kapatmaz | Orta | Planlandı | v0.7.0 |
| Gelişmiş mod | Strateji parametrelerini elle düzenleme, ham motor komutu, özel strateji | Düşük | Planlandı | v0.8.0 |

<!-- Durum: Fikir / Planlandı / Yapılıyor / Bitti / İptal -->

## Sürüm yol haritası
Her sürüm GitHub'da public pre-release olarak çıkar; v1.0.0 ilk kararlı sürümdür. Planlar: `docs/plans/v{X.Y.Z}/`.

| Sürüm | Başlık |
|-------|--------|
| v0.1.0 | Çekirdek: zapret ile Discord (taşınabilir zip) |
| v0.2.0 | ByeDPI modu ve uzak strateji listesi |
| v0.3.0 | Kurulum, tam kaldırma ve servis |
| v0.4.0 | Otomatik güncelleme |
| v0.5.0 | Çoklu profil |
| v0.6.0 | DNS koruması (DoH) |
| v0.7.0 | Sağlık kontrolü, oyun uyumluluğu, Defender rehberi |
| v0.8.0 | Gelişmiş mod |
| v1.0.0 | Kararlı sürüm |

## Arayüz
- Sekmeler: Ana Ekran, Profiller, Strateji Bulucu, Ayarlar, Loglar, Hakkında/Güncelleme (v0.1'de olmayan sekmeler gizli kalır).
- Emoji yok, Lucide outline ikonlar. Tasarım dili "Frekans" (açık lila-gri + patlıcan + mandalina, Rubik), imza hareket "Feribot seferi"; ayrıntılar `docs/DESIGN.md`.

## Güvenlik ilkeleri
- Servis ve sürücü işlemleri yalnızca açık kullanıcı onayıyla yapılır.
- İndirilen tüm motor, strateji listesi ve güncelleme dosyaları hash (ve mümkünse imza) ile doğrulanır.
- Uygulama Defender'ı veya başka bir güvenlik ayarını asla kendisi değiştirmez.

## Bilinen riskler
- Hiçbir strateji %100 garanti değil; operatörler DPI ayarını değiştirebilir → uzak strateji listesi kritik.
- WinDivert bazı anti-cheat ve antivirüslerle çakışabilir (mavi ekran, yanlış alarm).
- Gerçek test için birden fazla operatörde deneme gerekir (arkadaş ağıyla beta).

## Fikir havuzu
- ARM64 desteği (yalnızca ByeDPI modu ile).
- Operatör bazlı anonim olmayan, kullanıcının isteyerek paylaştığı "çalışan strateji" raporlarının issue şablonu ile toplanması.
