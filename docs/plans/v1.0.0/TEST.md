# v1.0.0 — Test Listesi

> Bu dosya kullanıcının (senin) okuması içindir. Sürüm sonunda ajan doldurur.
> **Kritik:** Kesinlikle test edilmeli, bozulursa uygulama kullanılamaz.
> **Önemli:** Test edilmeli, bozulursa ciddi rahatsızlık yaratır.
> **Opsiyonel:** Vakit olursa bakılır.

**Not:** v1.0.0 yeni özellik getirmez; kararlılık, güvenlik ve yayın sürümüdür. Kararlı yayından önce **v0.1.0–v0.8.0 TEST.md dosyalarındaki tüm Kritik maddeler** temiz bir Windows 10 ve Windows 11'de (GoodbyeDPI vb. kurulu olmayan) baştan koşulmalı.

## Bu sürümde eklenen / değişenler
| # | Sistem | Özet | Önem |
|---|--------|------|------|
| 1 | Kararlı / beta kanalı | Yeni kurulumda beta kapalı; kararlı kanal imzalı manifestte "stable" ister | Kritik |
| 2 | Veri klasörü izinleri | `%ProgramData%\Ferrydpi`: SYSTEM/Yöneticiler tam, Users yalnızca okuma | Kritik |
| 3 | Yüksek karşıtlık | Windows yüksek karşıtlıkta sistem renkleri | Önemli |
| 4 | Belgeler | CONTRIBUTING.md, SECURITY.md, issue şablonları | Opsiyonel |
| 5 | İlk kullanıcı testinden düzeltmeler | Vanguard tetikleyicisi, oyun modunda arama, DNS zehirlenmesinde erken durma, DNS değişince aramanın yeniden başlaması | Kritik |

## Test adımları

### 1. Kararlı / beta kanalı — Kritik
- [ ] Temiz kurulum → Ayarlar > "Beta sürümleri de al" kapalı ve değiştirilebilir.
- [ ] v0.8.0 kuruluyken v1.0.0'a yükselt → anahtar açık kalır (beta testçisi); kapatılabilir.
- [ ] (Yayından sonra) v1.0.0'dan, yalnızca beta olan bir v1.0.1-beta.1 sunulmaz; kararlı v1.0.1 sunulur.

### 2. Veri klasörü izinleri — Kritik
- [ ] Kurulu sürümü bir kez aç (ya da servisi başlat) → `icacls C:\ProgramData\Ferrydpi` çıktısında yalnızca SYSTEM (F), Administrators (F), Users (RX).
- [ ] Standart (yönetici olmayan) bir kullanıcıyla `echo x > C:\ProgramData\Ferrydpi\state\deneme.txt` → "Erişim engellendi".
- [ ] Ayarlar, profiller, kendi stratejilerim, DNS koruması ve servis eskisi gibi çalışıyor (izin sorunu yok).
- [ ] Taşınabilir sürümde klasör izinleri değişmiyor.

### 3. Yüksek karşıtlık — Önemli
- [ ] Windows Ayarlar > Erişilebilirlik > Karşıtlık temaları → bir tema seç → Ferrydpi açıkken anında sistem renklerine geçer; tüm metinler okunur, düğmeler ve odak halkası görünür. Kapatınca seçili temaya döner.
- [ ] Narrator (Ctrl+Win+Enter) ile: Ana ekran, Başlat, Strateji bulucu, Ayarlar anahtarları adlarıyla okunuyor; tüm akış yalnızca klavyeyle (Tab / Boşluk / Enter) yapılabiliyor.

### 4. Yayın — Kritik
- [ ] v0.x'ten v1.0'a yükseltme: kurulu (uygulama içi güncelleme) ve taşınabilir (zip'i üzerine aç) → ayarlar, profiller, kayıtlı strateji korunuyor.
- [ ] `./build/verify-release.ps1 -Version 1.0.0` temiz geçiyor; release "pre-release" işaretsiz.
- [ ] GitHub'da Settings > Security > "Private vulnerability reporting" açık (SECURITY.md buna dayanıyor).

### 5. İlk kullanıcı testinden düzeltmeler — Kritik
- [ ] Riot Vanguard kurulu, oyun kapalı (yalnızca tepsi simgesi) → oyun modu açılmıyor, arama normal çalışıyor. Valorant ya da League of Legends açılınca oyun modu başlıyor.
- [ ] Oyun modu "güvenli mod"dayken Strateji bulucu > Ara → yalnızca ByeDPI stratejileri deneniyor, sürücü yüklenmiyor; oyun kapanınca eski zapret stratejisi geri geliyor.
- [ ] Oyun modu "Ferrydpi'yi durdur"dayken Ara → bulucuda "Oyun modu açık…" yazıyor (sessizce atlamıyor).
- [ ] DNS koruması kapalı, sağlayıcı DNS'i engelliyor → arama ilk testten sonra duruyor; Ana ekranda "DNS'in yanlış yanıt veriyor" ve "DNS ayarlarını aç" düğmesi Ayarlar'a götürüyor.
- [ ] Kurulum sonunda "Ferrydpi'yi başlat" seçili → hata yok, UAC sorulup uygulama açılıyor.
- [ ] Servisi kur (Ayarlar > servis) → uygulama kapanıp yeniden açılıyor, pencere geliyor, log'da `engine host=service`. Bilgisayarı yeniden başlat → uygulama yine açılıyor.
- [ ] Başlat menüsünden "Onar" ve kaldırma → takılmadan bitiyor.
- [ ] Uygulama simgesi: kurulum dosyası, Başlat menüsü, masaüstü kısayolu, pencere başlığı, görev çubuğu ve "Uygulamalar" listesinde turuncu feribot; 100 % ve 150 % ölçekte bulanık değil.
- [ ] Arama sürerken DNS korumasını aç ya da sağlayıcıyı değiştir → arama iptal edilip bir kez baştan başlıyor (log: "DNS changed during the search").
- [ ] DNS koruması açıkken (Cloudflare) Ayarlar > servisi kur → servis kuruluyor, zaman aşımı yok; servis log'unda "Interrupted change found" ve "DNS changes from an earlier run" yok. Yeniden açılan uygulamada `nslookup discord.com` Cloudflare'den yanıt veriyor.
- [ ] Uygulama içi güncelleme (v1.0.1 → v1.0.2): güncelleme bulununca her sayfanın üstünde şerit ve Hakkında yanında nokta çıkıyor; "Şimdi güncelle" kurup yeniden açıyor, "Sonra" şeridi gizliyor.
- [ ] Servis kurulumu başarısız olursa (ör. servis dosyası silinmiş) → uygulama DNS korumasını geri açıyor.
- [ ] DNS koruması açıkken ağ bağdaştırıcısının DNS'ini elle operatörünkine çevir, Ara → log'da "applying it again", koruma yeniden uygulanıyor ve arama bir kez baştan başlıyor; yine zehirliyse 20 strateji denenmeden "DNS'in yanlış yanıt veriyor" hatası çıkıyor.

## Bulunan sorunlar
| # | Sorun | Önem | Durum |
|---|-------|------|-------|
| 1 | Vanguard'ın sürekli açık tepsi uygulaması (`vgtray`) oyun modunu hep açık tutuyordu; arama sessizce atlanıyordu | Kritik | Düzeltildi |
| 2 | Sağlayıcı DNS'i zehirliyken bulucu 20+ stratejiyi boşuna deniyordu | Önemli | Düzeltildi |
| 3 | Arama ortasında DNS değişince sonuç yanıltıcıydı (strateji DNS sayesinde "geçti") | Önemli | Düzeltildi |
| 4 | Uzak strateji listesi 404 (repo henüz push edilmedi) | Opsiyonel | Beklenen; yayında düzelir |
| 5 | Servis kuruluyken uygulama açılmıyordu: açılışta servise bağlanırken arayüz iş parçacığı kilitleniyordu (deadlock; süreç açık, pencere yok, log yok). Kaldırma/onarma komutlarında da aynı risk vardı | Kritik | Düzeltildi |
| 6 | `exe` ve kurulum dosyasının simgesi yok (yalnızca tepsi simgesi çiziliyor) | Önemli | Düzeltildi (turuncu zemin, `tools/make-icon.ps1`) |
| 7 | Kurulum sonunda "Ferrydpi'yi başlat" seçiliyken "CreateProcess kod 740, yükseltme gerekiyor" hatası | Önemli | Düzeltildi (`shellexec`, UAC sorar) |
| 8 | Servis kurulumu zaman aşımına uğruyordu: açılan servis, uygulamanın yarım kurulum kaydını çökme artığı sanıp kendini kaldırmaya çalışıyordu (iki süreç aynı değişiklik kaydını bayat kopyayla yazıyordu) | Kritik | Düzeltildi (kayda sahip süreç yazılıyor, canlıysa geri alınmıyor; her okuma/yazma diskten) |
| 10 | Pencere açıkken bulunan güncelleme hiçbir yerde haber verilmiyordu (yalnızca Hakkında sayfasında) | Önemli | Düzeltildi (şerit + menü noktası, v1.0.2) |
| 9 | Servis kurulurken uygulamanın DNS koruması servis tarafından geri alındı; uygulama korumayı "açık" gösterirken DNS operatöre döndü ve sonraki bütün aramalar zehirli DNS yüzünden başarısız oldu | Kritik | Düzeltildi (DNS koruması servise devrediliyor; koruma açıkken DNS zehirliyse yeniden uygulanıyor) |
