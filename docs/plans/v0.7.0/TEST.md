# v0.7.0 — Test Listesi

> Bu dosya kullanıcının (senin) okuması içindir. Sürüm sonunda ajan doldurur.
> **Kritik:** Kesinlikle test edilmeli, bozulursa uygulama kullanılamaz.
> **Önemli:** Test edilmeli, bozulursa ciddi rahatsızlık yaratır.
> **Opsiyonel:** Vakit olursa bakılır.

**Not:** Sağlık kontrolü ve oyun modu birim testleriyle (sahte motor/süreçlerle) doğrulandı; gerçek bağlantıda ve gerçek oyunlarla denenmedi. Bu bilgisayarda Riot Vanguard ve FACEIT sürücüleri kurulu görünüyor (Ayarlar'daki uyarı gerçek algılama).

## Bu sürümde eklenen / değişenler
| # | Sistem | Özet | Önem |
|---|--------|------|------|
| 1 | Sağlık kontrolü | Bağlıyken 5/10/30 dk'da bir hafif test; 3 ardışık hata + internet var → "strateji bozuldu" | Önemli |
| 2 | Oyun uyumluluk modu | Anti-cheat açılınca güvenli mod / durdur / bildir; kapanınca eski duruma dönüş | Kritik |
| 3 | Defender karantina tespiti | Motor dosyası eksikse Defender geçmişine (salt okunur) bakıp açıklama | Önemli |
| 4 | Yardım / SSS | Uygulama içinde 8 başlık, çevrimdışı, TR/EN; repoda `docs/SSS.md`, `docs/FAQ.md` | Önemli |

## Test adımları

### 1. Sağlık kontrolü — Önemli
- [ ] Ayarlar > Bağlantı modu > Sağlık kontrolü "5 dakikada bir". Bağlan → Ana ekranda "HH:mm denetimi: çalışıyor" satırı birkaç dakika içinde görünür.
- [ ] Bağlıyken Wi-Fi'yi kapat → "Şu an internet yok; strateji suçlanmıyor"; "Discord bağlantısı koptu" bildirimi GELMEZ. Wi-Fi'yi aç → birkaç saniye içinde yeniden denetlenir.
- [ ] Stratejiyi bozmak için: bağlıyken Görev Yöneticisi'nden winws.exe'yi kapatmak yerine (motor kendini yeniden başlatır) `docs/` dışında bir test yapılamıyorsa, Ayarlar > Strateji listesi ile çalışmayan bir strateji seçip bağlan → en geç ~11 dk (5 dk + 2×30 sn) içinde "Discord bağlantısı koptu" bildirimi; tıklayınca Strateji bulucu açılıp arama başlar ve ilk denenen strateji öncekinden farklıdır.
- [ ] Tanı raporu oluştur → summary.txt içinde "Health" ve "Health checks (24h)" satırları.

### 2. Oyun uyumluluk modu — Kritik
- [ ] Bağlıyken (normal mod) FACEIT istemcisini ya da Valorant'ı aç → 5 sn içinde "FACEIT açıldı" bildirimi; Ana ekranda "Oyun modu: FACEIT açık, güvenli mod"; `sc query WinDivert` → hizmet yok; Discord mesajları açılıyor.
- [ ] Oyunu/istemciyi kapat → ~10 sn sonra "kapandı" bildirimi, normal moda (zapret) dönüş; ses yeniden çalışıyor.
- [ ] Ayarlar'da "Durdur ve sürücüyü kaldır" → oyun açıkken Ferrydpi durur, Başlat'a basınca da başlamaz; oyun kapanınca eski haline döner.
- [ ] "Diğer oyunlarım" kutusuna `notepad` yaz → Not Defteri'ni aç/kapat → aynı davranış.
- [ ] Sahte exe ile: herhangi bir küçük exe'yi `faceit.exe` adıyla kopyalayıp çalıştır → aynı davranış.

### 3. Defender karantina tespiti — Önemli
- [ ] (Taşınabilir kopyada) `engines\zapret\winws.exe` dosyasını sil ya da adını değiştir → Ana ekranda motor dosyası hatası ve "Ne yapabilirim?" → Yardım'da antivirüs başlığı vurgulu açılır.
- [ ] Defender gerçekten karantinaya aldıysa metin "Windows Defender bir motor dosyasını karantinaya aldı" olur.

### 4. Yardım / SSS — Önemli
- [ ] İnternet kapalıyken Yardım sayfası açılıyor; dil İngilizce'ye çevrilince metinler değişiyor.
- [ ] "Sürümler ve özetler" ve "Sorun bildir" GitHub sayfalarını açıyor.

## Bulunan sorunlar
| # | Sorun | Önem | Durum |
|---|-------|------|-------|
