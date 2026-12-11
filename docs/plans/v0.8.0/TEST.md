# v0.8.0 — Test Listesi

> Bu dosya kullanıcının (senin) okuması içindir. Sürüm sonunda ajan doldurur.
> **Kritik:** Kesinlikle test edilmeli, bozulursa uygulama kullanılamaz.
> **Önemli:** Test edilmeli, bozulursa ciddi rahatsızlık yaratır.
> **Opsiyonel:** Vakit olursa bakılır.

**Not:** Denetleyici, depo ve doğrulama birim testleriyle (sahte motorla) doğrulandı; gerçek motorla denenmedi. Panelin görüntüsü açık ve koyu temada kontrol edildi.

## Bu sürümde eklenen / değişenler
| # | Sistem | Özet | Önem |
|---|--------|------|------|
| 1 | Gelişmiş mod anahtarı | Ayarlar'da; kapalıyken hiçbir ekran değişmez | Önemli |
| 2 | Ham komut | Çalışan winws/ciadpi komutu, kişisel yollar gizli, kopyalanabilir | Opsiyonel |
| 3 | Geçici dene | Protokol başına argüman düzenleme; izin listesi; kaydedilmez | Önemli |
| 4 | Kendi stratejilerim | Kaydet, sil, aramada önce dene | Önemli |
| 5 | Paylaşma / içe aktarma | Panoya kopyala (ASN, IP yok), `.ferrystrategy` dışa/içe aktar, sorun şablonu | Opsiyonel |

## Test adımları

### 1. Gelişmiş mod anahtarı — Önemli
- [ ] Ayarlar > Gelişmiş mod kapalı → Strateji bulucu eskisi gibi. Aç → altta "Gelişmiş" kartı belirir.

### 2. Ham komut — Opsiyonel
- [ ] Bağlan → kartta `winws.exe --wf-tcp=...` komutu; içinde kullanıcı adın ya da `C:\Users\...` yok. "Kopyala" panoya alır.
- [ ] Gelişmiş modda denenen bir adayın üzerine gelince test türü, sonuç ve süre (ms) görünür.

### 3. Geçici dene — Önemli
- [ ] TCP / TLS seçiliyken kutuda bağlı stratejinin argümanları var. Bir değeri değiştirip "Geçici dene" → "Deneniyor...", ardından sonuç.
- [ ] `--wf-tcp=1-65535` ya da `--dpi-desync-fake-tls=C:x.bin` yaz → "Geçmedi ya da parametreler reddedildi"; motor çalışmaz.
- [ ] Uygulamayı yeniden başlat → kayıtlı strateji değişmemiş.

### 4. Kendi stratejilerim — Önemli
- [ ] Geçen bir denemeden sonra ad yazıp "Kendi stratejim olarak kaydet" → listede görünür ve seçili strateji olur (yeniden başlatınca da).
- [ ] "Ararken kendi stratejilerimi de dene" açıkken "Strateji bul" → ilk denenen senin stratejin. Gelişmiş mod kapalıyken denenmez.
- [ ] Servis kuruluyken aynı adımlar çalışıyor (yazma servis üzerinden).
- [ ] "Sil" → listeden kalkar.

### 5. Paylaşma / içe aktarma — Opsiyonel
- [ ] "Kopyala" → panoda JSON + `testedOn: ASxxxx`, IP adresi yok.
- [ ] "Dışa aktar" → `.ferrystrategy` dosyası; başka bir kopyada "İçe aktar" → "1 strateji eklendi".
- [ ] Bozuk ya da `--debug` içeren bir dosya içe aktar → "Hiçbir şey eklenmedi".
- [ ] "Çalışan strateji bildir" GitHub'da strateji şablonunu açıyor.

## Bulunan sorunlar
| # | Sorun | Önem | Durum |
|---|-------|------|-------|
