# v0.2.0 — Test Listesi

> Bu dosya kullanıcının (senin) okuması içindir. Sürüm sonunda ajan doldurur.
> **Kritik:** Kesinlikle test edilmeli, bozulursa uygulama kullanılamaz.
> **Önemli:** Test edilmeli, bozulursa ciddi rahatsızlık yaratır.
> **Opsiyonel:** Vakit olursa bakılır.

**Not:** ByeDPI geliştirme makinesinde gerçek `ciadpi.exe` ile denendi (TLS + HTTPS + Gateway proxy üzerinden geçti). Bu makinede Discord engelli olmadığı için engel aşma etkisi ve zapret → ByeDPI geçişi (★) ilk kez senin testinde gerçek bağlantıda çalışacak.

## Bu sürümde eklenen / değişenler
| # | Sistem | Özet | Önem |
|---|--------|------|------|
| 1 | ByeDPI motoru ★ | Sürücüsüz yerel SOCKS5 proxy (127.0.0.1); port meşgulse 10800–10899 arası denenir | Kritik |
| 2 | Çift motorlu bulucu ★ | Önce zapret; zapret çalışamazsa ya da hiçbir aday geçmezse ByeDPI adayları | Kritik |
| 3 | Bağlantı modu | Ayarlar: Otomatik / Önce güvenli mod / Yalnızca güvenli mod; ana ekranda kısayol | Kritik |
| 4 | "Discord'u aç" ★ | Güvenli modda Discord'u proxy ile başlatır; açıksa onay alıp yeniden başlatır | Kritik |
| 5 | Güvenli mod önerisi ★ | Sürücü yüklenemez ya da motor art arda çökerse nedenini anlatıp güvenli modu önerir | Önemli |
| 6 | İmzalı uzak strateji listesi | GitHub (yedek: jsDelivr) üzerinden 12 saatte bir; Ed25519 imzası, sürüm ve şema kontrolü | Önemli |
| 7 | v0.1'den yükseltme | Kayıtlı zapret stratejisi ve ayarlar korunur | Önemli |
| 8 | Proxy adresi | Ayarlar'da güvenli mod çalışırken SOCKS5 adresi ve Kopyala | Opsiyonel |
| 9 | Hakkında / rapor | Strateji listesi sürümü ve kaynağı; raporda bağlantı modu | Opsiyonel |

## Test adımları

### 1. ByeDPI motoru — Kritik
- [ ] Ayarlar → Bağlantı modu → "Yalnızca güvenli mod" → Ana ekran → Başlat → "Bağlandı", altta "Mod: Yalnızca güvenli mod · ByeDPI".
- [ ] Görev Yöneticisi'nde `ciadpi.exe` görünür; Durdur'a basınca kaybolur. Uygulamayı Görev Yöneticisi'nden öldür → `ciadpi.exe` de kapanır.
- [ ] 1080 portunu başka bir programla meşgul et (ör. başka bir proxy) → Başlat yine çalışır (10800–10899 arası bir port).

### 2. Çift motorlu bulucu — Kritik
- [ ] "Otomatik" modda Discord engelli bağlantıda Başlat → önce zapret adayları denenir (Strateji bulucu ekranında listelenir).
- [ ] zapret çalışamayan bir makinede (ör. sürücü engelli sanal makine, ya da WinDivert'i engelleyen anti-cheat açıkken) bulucu ByeDPI ile mesaj erişimi bulur ve ana ekranda "Sürücülü mod bu bilgisayarda çalışamadı…" yazar.
- [ ] Hiçbir zapret adayı geçmezse ByeDPI adayları da denenir.

### 3. Bağlantı modu — Kritik
- [ ] Üç seçenek Ayarlar'da değiştirilebilir; seçim uygulama yeniden açılınca korunur.
- [ ] "Yalnızca güvenli mod"dayken hiçbir aşamada WinDivert yüklenmez (`sc query WinDivert` → servis yok ya da durdurulmuş).
- [ ] Ana ekrandaki "Güvenli modu kullan / Güvenli moddan çık" düğmesi yalnızca Durdu ve Hata ekranlarında görünür.
- [ ] Mod değiştirilince, başka motora ait kayıtlı strateji kullanılmaz; Başlat yeniden arar.

### 4. "Discord'u aç" — Kritik
- [ ] Güvenli modda bağlanınca ana düğme "Discord'u aç" olur; Durdur ikincil düğmeye iner.
- [ ] Discord kapalıyken → Discord açılır ve mesajlar yüklenir.
- [ ] Discord açıkken → "Discord yeniden başlatılsın mı?" diyaloğu; Vazgeç'te hiçbir şey olmaz, onayda Discord kapanıp proxy ile açılır.
- [ ] Discord kurulu değilken → "Discord bulunamadı" + proxy adresi.
- [ ] Ses rozetinde "Ses: güvenli modda çalışmayabilir" yazar. Ses kanalına girip gerçekten çalışıp çalışmadığını not et (bilgi amaçlı).

### 5. Güvenli mod önerisi — Önemli
- [ ] "Otomatik" modda zapret sürücü hatasıyla durunca (ve ByeDPI de bulamazsa) "Güvenli moda geçilsin mi?" diyaloğu çıkar; neden sade dille anlatılır. Oturum başına bir kez çıkar.
- [ ] Onaylayınca mod "Yalnızca güvenli mod" olur ve arama başlar.

### 6. İmzalı uzak strateji listesi — Önemli
- [ ] İlk açılış bitip "Strateji listesini güncelle" açıkken log'da `Strategy list` satırı görünür (güncel ya da güncellendi).
- [ ] Ayarlar → Gizlilik'te seçeneği kapat → yeniden açılışta listeye istek yapılmaz (log).
- [ ] `data/cache/strategies.json` dosyasında bir harfi değiştir → uygulama açılışta önbelleği reddeder (log) ve gömülü listeyi kullanır.
- [ ] Hakkında ekranında "Strateji listesi v2" yazar.

### 7. v0.1'den yükseltme — Önemli
- [ ] v0.1 ile strateji bulunmuş bir `data/` klasörünü v0.2'ye kopyala → Başlat aramadan aynı zapret stratejisiyle bağlanır.

### 8. Proxy adresi — Opsiyonel
- [ ] Güvenli modda bağlıyken Ayarlar → Bağlantı modu kartında `socks5://127.0.0.1:<port>` ve Kopyala; bir tarayıcıda SOCKS5 proxy olarak ayarlayınca engelli site açılır.

### 9. Hakkında / rapor — Opsiyonel
- [ ] Tanı raporunda "Engine mode" ve "Strategy list" satırları bulunur.

## Bulunan sorunlar
| # | Sorun | Önem | Durum |
|---|-------|------|-------|
