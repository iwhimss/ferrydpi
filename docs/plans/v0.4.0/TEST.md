# v0.4.0 — Test Listesi

> Bu dosya kullanıcının (senin) okuması içindir. Sürüm sonunda ajan doldurur.
> **Kritik:** Kesinlikle test edilmeli, bozulursa uygulama kullanılamaz.
> **Önemli:** Test edilmeli, bozulursa ciddi rahatsızlık yaratır.
> **Opsiyonel:** Vakit olursa bakılır.

**Not:** Gerçek bir güncelleme için GitHub'da yayınlanmış, senin anahtarınla imzalanmış iki sürüm gerekir (ör. v0.4.0 kurulu, v0.4.1-test yayında). Adımlar `docs/RELEASING.md` dosyasında. Bu makinede yalnızca birim testleri, ekran görüntüleri ve taşınabilir güncelleyicinin geri dönüş testi çalıştırıldı.

## Bu sürümde eklenen / değişenler
| # | Sistem | Özet | Önem |
|---|--------|------|------|
| 1 | Release hattı | CI taslak release (zip, kurulum, SHA256SUMS); `update.json` yerelde üretilip imzalanır; yayın sonrası doğrulama betiği | Kritik |
| 2 | Güncelleme denetimi | Günde bir GitHub'a sorar; yalnızca imzalı ve kendi sürümüne bağlı manifest kabul edilir | Kritik |
| 3 | Kurulu sürüm güncellemesi | İndir, doğrula, sessiz kur, yeniden aç, önceki bağlantıyı geri getir | Kritik |
| 4 | Taşınabilir güncelleme | Yeni sürümün güncelleyicisi dosyaları değiştirir; açılmazsa eskiye döner | Önemli |
| 5 | Hakkında / Güncellemeler | Durum, sürüm notları, Şimdi güncelle / Sonra / Bu sürümü atla / Şimdi denetle | Önemli |
| 6 | Ayarlar | "Yeni sürümleri denetle" (kapatılabilir) ve "Beta sürümleri de al" (1.0'a kadar kilitli açık) | Önemli |
| 7 | Tepsi bildirimi | Pencere öndeyken değilse yeni sürüm bildirimi; tıklayınca Hakkında açılır | Opsiyonel |

## Test adımları

### 1. Release hattı — Kritik
- [ ] `docs/RELEASING.md` adımlarıyla v0.4.0 etiketini çıkar: taslak release'te zip, setup.exe, `.sha256` dosyaları ve `SHA256SUMS.txt` var.
- [ ] `make-update-manifest.ps1` + `Ferrydpi.Sign sign` → `update.json` ve `.sig` yüklendi; `verify-release.ps1 -Version 0.4.0` "verified" der.

### 2. Güncelleme denetimi — Kritik
- [ ] v0.4.0 kurulu, v0.4.1-test yayında: Hakkında → "Şimdi denetle" → "Yeni sürüm: 0.4.1-test" ve Türkçe notlar.
- [ ] `update.json`'da tek bir harfi değiştirip yeniden yükle → "imzası doğrulanamadı" der, güncelleme önerilmez.
- [ ] Ayarlar → "Yeni sürümleri denetle" kapalı → Hakkında "denetim kapalı" der; (isteğe bağlı) Fiddler/Wireshark ile api.github.com'a istek gitmediğini gör.

### 3. Kurulu sürüm güncellemesi — Kritik
- [ ] Bağlıyken "Şimdi güncelle" → indirme yüzdesi → Ferrydpi kapanır, kurulum sessiz çalışır, Ferrydpi kendiliğinden açılır ve yeniden bağlanır. Hakkında 0.4.1-test gösterir.
- [ ] Servis kuruluyken aynısı: kurulumdan sonra servis çalışıyor, bağlantı sürüyor.
- [ ] İndirme sırasında interneti kes → "İndirme tamamlanmadı"; yeniden bağlanıp tekrar dene → kaldığı yerden devam eder.

### 4. Taşınabilir güncelleme — Önemli
- [ ] Taşınabilir v0.4.0'dan "Şimdi güncelle" → yeni sürüm açılır; `data/` (ayarlar, kayıtlı strateji) korunmuş; eski dosyalar `previous/` içinde.
- [ ] (Geri dönüş otomatik testte doğrulandı.) Elle denemek istersen: yeni sürümün `Ferrydpi.exe`'si açılmazsa eski sürüm "Güncelleme olmadı" mesajıyla geri gelir.

### 5. Hakkında / Güncellemeler — Önemli
- [ ] "Bu sürümü atla" → otomatik denetim bir daha önermez; "Şimdi denetle" yine gösterir. "Sonra" kartı yalnızca bu oturum için kapatır.

### 6. Ayarlar — Önemli
- [ ] Gizlilik kartında iki yeni anahtar; "Beta sürümleri de al" açık ve değiştirilemez.

### 7. Tepsi bildirimi — Opsiyonel
- [ ] Pencere kapalıyken yeni sürüm bulununca bildirim gelir; tıklayınca Hakkında açılır.

## Bulunan sorunlar
| # | Sorun | Önem | Durum |
|---|-------|------|-------|
