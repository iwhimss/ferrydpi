# v0.1.0 — Test Listesi

> Bu dosya kullanıcının (senin) okuması içindir. Sürüm sonunda ajan doldurur.
> **Kritik:** Kesinlikle test edilmeli, bozulursa uygulama kullanılamaz.
> **Önemli:** Test edilmeli, bozulursa ciddi rahatsızlık yaratır.
> **Opsiyonel:** Vakit olursa bakılır.

**Önemli not:** Geliştirme makinesinde Defender, zapret arşivini (`Trojan:Win32/Suschil!rfn`) karantinaya aldığı için motor yerelde hiç çalıştırılamadı. Motorla ilgili her madde (★) ilk kez senin testinde gerçek winws ile çalışacak. Paketi CI'dan (etiket → taslak release) ya da motorların indirilebildiği bir makinede `build/package.ps1` ile üret.

## Bu sürümde eklenen / değişenler
| # | Sistem | Özet | Önem |
|---|--------|------|------|
| 1 | Taşınabilir paket | Self-contained zip; .NET kurulu olmadan çalışır, ayarlar ve loglar `data/` klasöründe | Kritik |
| 2 | zapret motoru ★ | winws'i Job Object içinde başlatır/durdurur; bütünlük, yönetici, çakışma kontrolü | Kritik |
| 3 | Strateji bulucu ★ | Motorsuz temel ölçüm, sonra en hafiften başlayarak adayları Discord'a karşı test eder | Kritik |
| 4 | Ana ekran ve Başlat/Durdur ★ | Kayıtlı stratejiyle hızlı başlatma + hızlı doğrulama; bozulursa yeniden arama | Kritik |
| 5 | Ses onayı ★ | Ses giriş olmadan test edilemez; "Çalışıyor / Başkasını dene" ile onay | Kritik |
| 6 | Sistem tepsisi ve kapatma | Tepsiye küçülme, menü, tek seferlik bildirim, Çıkış | Önemli |
| 7 | Çökme sonrası kurtarma ★ | Yetim winws'i durdurur; kullanılmayan sürücüyü bildirir | Önemli |
| 8 | Sürücüyü temizle ★ | Onayla WinDivert servisini kaldırır | Önemli |
| 9 | Tanı raporu | Maskeli zip; içerik önceden gösterilir | Önemli |
| 10 | Operatör algılama | RIPEstat ile ASN; IP saklanmaz; kapatılabilir | Önemli |
| 11 | Arayüz, tema, dil | Açık/koyu tema (Windows'u izler), TR/EN, hareketler, klavye | Önemli |
| 12 | Loglar ekranı | Filtre, arama, kopyala, klasörü aç; maskeli | Opsiyonel |
| 13 | Bildirimler | Bağlantı koptu / strateji bozuldu / operatör değişti; kapatılabilir | Opsiyonel |

## Test adımları

### 1. Taşınabilir paket — Kritik
- [ ] .NET kurulu olmayan temiz Windows 10 22H2 ve Windows 11'de zip'i çıkar → `Ferrydpi.exe` → UAC sorar → pencere açılır.
- [ ] `SHA256SUMS.txt` ile dosyaları karşılaştır (`Get-FileHash`), hepsi uyuşmalı; zip'in hash'i `.sha256` dosyasıyla aynı olmalı.
- [ ] Ayarlar ve loglar exe'nin yanındaki `data/` klasörüne yazılmalı, `%ProgramData%` altına hiçbir şey yazılmamalı.
- [ ] Hakkında ekranında sürüm `0.1.0` görünmeli.

### 2. zapret motoru ★ — Kritik
- [ ] Başlat → Görev Yöneticisi'nde `winws.exe` görünür; Durdur → kaybolur.
- [ ] `engines/zapret/winws.exe` dosyasını sil ya da değiştir → Başlat → "Motor dosyaları eksik ya da değişmiş" hatası, motor çalışmaz.
- [ ] GoodbyeDPI açıkken Başlat → "Başka bir DPI aracı çalışıyor: goodbyedpi" hatası.
- [ ] Görev Yöneticisi'nden `winws.exe`'yi bir kez öldür → kendiliğinden bir kez yeniden başlar; iki kez öldür → "Motor iki kez beklenmedik şekilde durdu".

### 3. Strateji bulucu ★ — Kritik
- [ ] Engelli bağlantıda (TT, Superonline, Turkcell, Vodafone hangisi varsa) ilk Başlat → arama başlar, sayaç ve denenen liste ilerler, toplam süre yaklaşık 3 dakikanın altında olmalı. Süreyi ve operatörü not et.
- [ ] Bulunan stratejiyle Discord masaüstü uygulaması ve tarayıcıda discord.com açılmalı, mesaj gönderilebilmeli.
- [ ] Arama sırasında "Aramayı iptal et" → motor durur, "Arama iptal edildi".
- [ ] Engelsiz bağlantıda (ör. mobil hotspot + VPN değil, başka ülke) "Engel yok" ekranı ve "Ses için yine de başlat".
- [ ] "Daha iyisini ara" tüm listeyi tarar; bulunan sonuç kaydedilir.

### 4. Ana ekran ve Başlat/Durdur ★ — Kritik
- [ ] Strateji bulunduktan sonra uygulamayı kapat-aç → Başlat birkaç saniyede "Bağlandı" olmalı (arama yapmadan).
- [ ] Kayıtlı stratejiyi bozmak için başka operatöre geç (hotspot) → Başlat → "Kayıtlı strateji artık çalışmıyor" + "Yeniden ara".
- [ ] Yönetici olmadan çalıştır (`__COMPAT_LAYER=RunAsInvoker`) → Başlat → "Yönetici izni gerekiyor" + "Yönetici olarak yeniden başlat" çalışır.

### 5. Ses onayı ★ — Kritik
- [ ] Bağlandıktan sonra "Ses çalışıyor mu?" sorusu çıkar → Discord'da bir sesli kanala gir.
- [ ] Ses çalışıyorsa "Çalışıyor" → rozet "Ses çalışıyor"; bir sonraki açılışta soru tekrar çıkmaz.
- [ ] Çalışmıyorsa "Başkasını dene" → motor sıradaki ses stratejisiyle yeniden başlar; 3 ses stratejisi bitince "Ses çalışmıyor".

### 6. Sistem tepsisi ve kapatma — Önemli
- [ ] Pencereyi kapat → tepsi ikonu kalır, ilk seferde "Ferrydpi çalışmaya devam ediyor" bildirimi çıkar (ikinci kapatmada çıkmaz).
- [ ] Tepsi ikonuna sol tık → pencere açılır. Sağ tık → Başlat/Durdur, Pencereyi aç, Strateji ara, Çıkış çalışır.
- [ ] İpucu metni durumla değişir ("Ferrydpi — Bağlandı (Discord)"); ikon noktası: bağlı yeşil, arama mor, hata kırmızı, durdu noktasız.
- [ ] Görev çubuğu açık/koyu temasını değiştir → ikon rengi uyum sağlar.
- [ ] Ayarlar → "Ferrydpi'den çık" seçiliyken pencereyi kapat → uygulama ve `winws.exe` tamamen kapanır.
- [ ] Çıkış sonrası Görev Yöneticisi'nde Ferrydpi ve winws kalmamalı.

### 7. Çökme sonrası kurtarma ★ — Önemli
- [ ] Bağlıyken Görev Yöneticisi'nden `Ferrydpi.exe`'yi sonlandır → `winws.exe` de kapanmalı (Job Object).
- [ ] Tekrar aç → log'da "previous run unclean=True"; arkada süreç kaldıysa "Ferrydpi geçen sefer düzgün kapanmamış" diyaloğu.
- [ ] Windows'tan oturumu kapat/yeniden başlat bağlıyken → bir sonraki açılışta kurtarma diyaloğu çıkmamalı (temiz kapanış).

### 8. Sürücüyü temizle ★ — Önemli
- [ ] Ayarlar → Sürücüyü temizle → onay diyaloğu → "Sürücü temizlendi"; `sc query WinDivert` servis yok demeli.
- [ ] Sonra Başlat → sürücü yeniden yüklenir, bağlantı çalışır.

### 9. Tanı raporu — Önemli
- [ ] Ayarlar → Tanı raporu oluştur → içerik listesi → Masaüstüne kaydet → zip'i aç: kullanıcı adın, bilgisayar adın ve IP adresin hiçbir dosyada geçmemeli.
- [ ] "GitHub'da sorun bildir" sorun şablonunu açar.

### 10. Operatör algılama — Önemli
- [ ] Ana ekranda "Operatör: Türk Telekom" gibi doğru ad görünmeli.
- [ ] Ayarlar'dan kapat → "Operatör: bilinmiyor", ağ isteği yapılmaz; `state/asn-cache.json` içinde IP olmamalı.
- [ ] İlk açılış adımları bitmeden RIPEstat'a istek gitmemeli.

### 11. Arayüz, tema, dil — Önemli
- [ ] Windows açık/koyu tema değiştir → uygulama anında uyar. Ayarlar'dan Açık/Koyu zorla.
- [ ] Dil İngilizce ↔ Türkçe → tüm metinler anında değişir; Türkçe karakterler düzgün.
- [ ] Yalnızca klavyeyle (Tab, Enter, Esc) Başlat, sekme değiştirme ve diyalog kapatma yapılabilmeli; odak halkası görünmeli.
- [ ] Windows'ta "Animasyon efektleri" kapalıyken hareketler anında son haline geçmeli.
- [ ] Pencereyi en küçük boyuta (720×520) getir → taşma, kesik metin olmamalı. Maksimize düğmesinde Snap Layouts açılmalı.

### 12. Loglar ekranı — Opsiyonel
- [ ] Filtre (Uyarılar/Hatalar), arama, Kopyala, Klasörü aç çalışır; yeni satır kısa vurguyla girer.

### 13. Bildirimler — Opsiyonel
- [ ] Pencere arka plandayken bağlantı kopar (winws'i iki kez öldür) → "Bağlantı koptu" bildirimi; tıklayınca pencere açılır.
- [ ] Ayarlar → Bildirimler kapalı → bildirim gelmez.

## Etkilenmiş olabilecek eski sistemler
- İlk sürüm; eski sistem yok.

## Test sonucu
- **Tarih:** 
- **Bulunan sorunlar:** <!-- Bir sonraki sürümün "Sorunlar" kısmına aktarılır -->
- 
