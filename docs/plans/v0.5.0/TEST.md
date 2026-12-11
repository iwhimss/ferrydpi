# v0.5.0 — Test Listesi

> Bu dosya kullanıcının (senin) okuması içindir. Sürüm sonunda ajan doldurur.
> **Kritik:** Kesinlikle test edilmeli, bozulursa uygulama kullanılamaz.
> **Önemli:** Test edilmeli, bozulursa ciddi rahatsızlık yaratır.
> **Opsiyonel:** Vakit olursa bakılır.

**Not:** Engel aşma etkisi bu geliştirme makinesinde ölçülemedi (GoodbyeDPI çalışıyor, zapret karantinada). Aşağıdaki ★ maddeler gerçek engelli bağlantıda ve GoodbyeDPI kapalıyken ilk kez çalışacak.

## Bu sürümde eklenen / değişenler
| # | Sistem | Özet | Önem |
|---|--------|------|------|
| 1 | Çoklu profil motoru | Tek winws, her açık profil kendi stratejisiyle; kapalı profillere dokunulmaz | Kritik |
| 2 | Roblox profili | Gömülü; yalnızca zapret (güvenli modda çalışmaz) | Önemli |
| 3 | Profiller sekmesi | Aç/kapa, profil başına ve "hepsi için" strateji bulma, çakışma uyarısı | Önemli |
| 4 | Özel profil düzenleyici | Alan adı / IP listesi, satır satır hata, özet | Önemli |
| 5 | İçe / dışa aktarma | `.ferryprofile`; yalnızca ad ve listeler okunur | Önemli |
| 6 | Ana ekran ve tepsi | Diğer açık profiller rozetle; tepside profil aç/kapa | Opsiyonel |
| 7 | Hafıza ve strateji listesi | Çalışan stratejiler operatör × profil olarak saklanır; uzak listede `profiles` etiketi | Opsiyonel |

## Test adımları

### 1. Çoklu profil motoru — Kritik
- [ ] ★ Profiller → Roblox'u aç → strateji bulunur; Discord bu sırada kesilmez (mesajlar akmaya devam eder).
- [ ] ★ Discord ve Roblox ikisi de "Çalışıyor"; roblox.com ve discord.com tarayıcıda açılıyor.
- [ ] ★ Roblox'u kapat → kısa yeniden başlatma (loglarda "Profiles applied in N ms", N < 2000); Discord sürüyor; roblox.com yine engelli.
- [ ] (İsteğe bağlı) Wireshark: kapalı profilin alan adına giden TLS paketleri değiştirilmeden gidiyor.

### 2. Roblox profili — Önemli
- [ ] Ayarlar'da motor "yalnızca güvenli mod" iken Roblox kartı "Güvenli modda çalışmaz" der ve strateji araması başlamaz.

### 3. Profiller sekmesi — Önemli
- [ ] "Hepsi için strateji bul" profilleri sırayla tarar; ikinci profil, birincide çalışan stratejiyle başlar (Strateji bulucu ekranında ilk denenen).
- [ ] Discord'daki bir alan adını özel bir profile de yaz → özel profil kartında "zaten Discord tarafından işleniyor" uyarısı.

### 4. Özel profil düzenleyici — Önemli
- [ ] Yeni profil → ad + `ornek.com`, `*.oyun.com`, `bücher.de`, `yanlis alan`, tekrar eden satır → hatalı satırlar numarasıyla görünür, "Profili kaydet" kapalı; hataları silince açılır.
- [ ] Kaydet → kart görünür; aç → strateji aranır; Düzenle ile liste değişir; Sil → onay → kart küçülerek kaybolur.

### 5. İçe / dışa aktarma — Önemli
- [ ] Dışa aktar → `.ferryprofile` dosyası; başka bir bilgisayarda (ya da sildikten sonra) İçe aktar → düzenleyici dolu açılır → Kaydet.
- [ ] Dosyaya elle `"args": ["--wf-tcp=1"]` ekle → içe aktarma reddedilir.

### 6. Ana ekran ve tepsi — Opsiyonel
- [ ] Roblox açıkken Ana ekranda Discord kartının altında Roblox kartı ve rozeti.
- [ ] Tepsi menüsünde profil satırları; tıklayınca açılır/kapanır.

### 7. Hafıza ve strateji listesi — Opsiyonel
- [ ] v0.4'ten yükseltmeden sonra Discord'un kayıtlı stratejisi ve "ses çalışıyor" cevapları korunuyor.

## Bulunan sorunlar
| # | Sorun | Önem | Durum |
|---|-------|------|-------|
