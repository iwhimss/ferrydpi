# v0.3.0 — Test Listesi

> Bu dosya kullanıcının (senin) okuması içindir. Sürüm sonunda ajan doldurur.
> **Kritik:** Kesinlikle test edilmeli, bozulursa uygulama kullanılamaz.
> **Önemli:** Test edilmeli, bozulursa ciddi rahatsızlık yaratır.
> **Opsiyonel:** Vakit olursa bakılır.

**Not:** Kurulum dosyası geliştirme makinesinde derlendi ama çalıştırılmadı (sisteme kurulum yapardı). Kurulum, servis ve kaldırma maddelerinin hepsi ilk kez senin testinde çalışacak; mümkünse temiz bir sanal makinede dene. Bu makinede GoodbyeDPI çalıştığı için WinDivert sürücüsü onun tarafından kullanılıyor; Ferrydpi bu durumda sürücüye dokunmuyor.

## Bu sürümde eklenen / değişenler
| # | Sistem | Özet | Önem |
|---|--------|------|------|
| 1 | Kurulum dosyası | `Ferrydpi-X.Y.Z-win-x64-setup.exe`: Program Files, Başlat menüsü (+ "onar ve temizle"), TR/EN, lisans ve antivirüs bilgi sayfası | Kritik |
| 2 | Kaldırıcı | Servisi, oturum açılışı görevini ve sürücüyü kaldırır, defteri geri oynatır; isteğe bağlı veri silme | Kritik |
| 3 | Arka plan servisi | Windows açılınca kayıtlı stratejiyle bağlanır; UI kapalıyken de çalışır | Kritik |
| 4 | Servis ile UI iletişimi | Yalnızca SYSTEM/Yöneticiler; iki taraf da karşısını süreç yolundan doğrular | Önemli |
| 5 | Oturum açılışında başlatma | Görev Zamanlayıcı kaydı; tepside açılır, UAC sormaz | Önemli |
| 6 | Değişiklik defteri | Ayarlar'da liste + "Tüm değişiklikleri geri al"; yarım kalan işlem açılışta geri alınır | Önemli |
| 7 | Onar ve temizle | Yetim süreçler, yarım kayıtlar, bozuk/karantinadaki motor dosyaları, sahipsiz sürücü | Önemli |
| 8 | Yükseltme | Kurulum çalışan servisi durdurup dosyaları değiştirir ve yeniden başlatır | Önemli |
| 9 | Geri yükleme noktası | Kurulumda isteğe bağlı (varsayılan kapalı) | Opsiyonel |
| 10 | Taşınabilir temizlik | Ayarlar → "Ferrydpi'yi sistemden temizle" | Opsiyonel |

## Test adımları

### 1. Kurulum dosyası — Kritik
- [ ] Temiz Windows 10 22H2 / 11'de kurulum: dil seçimi, lisans, antivirüs bilgi sayfası (Türkçe karakterler düzgün), klasör `C:\Program Files\Ferrydpi`.
- [ ] Başlat menüsünde "Ferrydpi" ve "Ferrydpi onar ve temizle" var; masaüstü kısayolu yalnızca seçilince.
- [ ] Kurulumdan sonra uygulama açılır, ayarlar `C:\ProgramData\Ferrydpi` altında (portable.flag yok).
- [ ] Windows 10 1809'dan eski ya da 32 bit Windows'ta kurulum başlamaz.

### 2. Kaldırıcı — Kritik
- [ ] Servis + oturum açılışı görevi açıkken ve en az bir kez bağlanılmışken kaldır.
- [ ] Sonrasında: `sc query FerrydpiService` → yok; `schtasks /Query /TN Ferrydpi` → yok; `sc query WinDivert` → yok (başka bir DPI aracı çalışmıyorsa); `C:\Program Files\Ferrydpi` yok; Başlat menüsü kısayolları yok.
- [ ] "Ayarları da sil" sorusuna Evet → `C:\ProgramData\Ferrydpi` silinir; Hayır → kalır.

### 3. Arka plan servisi — Kritik
- [ ] Ayarlar → Başlangıç → "Windows açılınca bağlan (servis)" → onay → Ferrydpi yeniden açılır. `services.msc`'de "Ferrydpi" Otomatik (Gecikmeli).
- [ ] Bilgisayarı yeniden başlat; oturum açtığında (Ferrydpi'yi açmadan) Discord mesajları açılıyor.
- [ ] Ferrydpi penceresinden Çıkış → bağlantı sürer. Ferrydpi'yi tekrar aç → durum doğru (Bağlandı).
- [ ] Servis kuruluyken Durdur / Başlat / Strateji bulucu / ses onayı ana ekrandan çalışır.
- [ ] Görev Yöneticisi'nden `Ferrydpi.Service.exe`'yi öldür → Windows servisi yeniden başlatır; açık UI "servis yanıt vermiyor" → "Ferrydpi'yi yeniden aç".
- [ ] Ayarlar'dan servisi kapat → servis kaldırılır, Ferrydpi yeniden açılır ve kendi başına çalışır.

### 4. Servis ile UI iletişimi — Önemli
- [ ] Yönetici olmayan başka bir yerel kullanıcıyla oturum aç; Ferrydpi'yi o kullanıcıyla çalıştırmadan, bağlantının durdurulamadığını gör (pipe'a erişim yok).

### 5. Oturum açılışında başlatma — Önemli
- [ ] Ayarlar → "Oturum açınca Ferrydpi'yi başlat" → oturumu kapatıp aç → UAC sormadan tepside açılır ve kayıtlı stratejiyle bağlanır.
- [ ] Taşınabilir sürümde de çalışır. Kapatınca görev silinir.

### 6. Değişiklik defteri — Önemli
- [ ] Servis/görev/bağlantı sonrası Ayarlar → Sorun giderme listesinde ilgili satırlar görünür.
- [ ] "Tüm değişiklikleri geri al" → liste gösterilir → onay → hepsi kaldırılır, liste boşalır.

### 7. Onar ve temizle — Önemli
- [ ] Başlat menüsü → "Ferrydpi onar ve temizle" → özet penceresi. Motor dosyalarından birini sil → onarım "kurulumu yeniden çalıştır" der.

### 8. Yükseltme — Önemli
- [ ] Servis çalışırken aynı sürümün kurulumunu yeniden çalıştır → kurulum bitince servis yine çalışıyor; bağlantı kesintisi 10 sn'yi geçmiyor.

### 9. Geri yükleme noktası — Opsiyonel
- [ ] Kurulumda seçenek işaretli → Sistem Koruması açıksa "Ferrydpi" adlı geri yükleme noktası oluşur; kapalıysa kurulum yine biter.

### 10. Taşınabilir temizlik — Opsiyonel
- [ ] Taşınabilir sürümde Ayarlar → "Ferrydpi'yi sistemden temizle" → görev ve sürücü kaldırılır, özet gösterilir.

## Bulunan sorunlar
| # | Sorun | Önem | Durum |
|---|-------|------|-------|
