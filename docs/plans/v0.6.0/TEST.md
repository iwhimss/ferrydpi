# v0.6.0 — Test Listesi

> Bu dosya kullanıcının (senin) okuması içindir. Sürüm sonunda ajan doldurur.
> **Kritik:** Kesinlikle test edilmeli, bozulursa uygulama kullanılamaz.
> **Önemli:** Test edilmeli, bozulursa ciddi rahatsızlık yaratır.
> **Opsiyonel:** Vakit olursa bakılır.

**Not:** DNS koruması bilgisayarın tüm DNS ayarını değiştirir. Testten önce PowerShell'de `Get-DnsClientServerAddress` çıktısını bir yere kaydet; her adımdan sonra karşılaştır. Bu sürüm geliştirme makinesinde gerçek adaptörlerle denenmedi (yalnızca sahte adaptörlerle birim testleri).

## Bu sürümde eklenen / değişenler
| # | Sistem | Özet | Önem |
|---|--------|------|------|
| 1 | Geri yükleme | Kapatınca, uygulama kapanınca, çökme sonrası açılışta, Onar'da ve kaldırmada adaptör DNS'i birebir eski haline döner | Kritik |
| 2 | DNS koruması (Windows 11) | Windows'un kendi DoH'u; adaptörler Cloudflare + Quad9 IP'lerine yönlenir | Kritik |
| 3 | DNS koruması (Windows 10) | Ferrydpi içinde 127.0.0.1:53 yönlendirici → DoH | Kritik |
| 4 | Ağ değişimi | Yeni Wi-Fi / hotspot da korunur, VPN'e dokunulmaz | Önemli |
| 5 | Zehirleme algılama | Bulucu yanlış DNS cevabı görürse korumayı önerir | Önemli |
| 6 | Arayüz | Ayarlar > DNS koruması (anahtar, sağlayıcı, durum, geri yükle); Ana ekranda "DNS korunuyor" satırı | Önemli |
| 7 | Port çakışması | 53. port doluysa (Windows 10) hiçbir şey değişmeden açıklama | Opsiyonel |

## Test adımları

### 1. Geri yükleme — Kritik
- [ ] Bir adaptör DHCP, bir adaptör statik DNS (ör. 192.168.1.1) iken korumayı aç → kapat → `Get-DnsClientServerAddress` ilk kayıtla aynı; DHCP olan yine DHCP (`Get-NetIPInterface`/`netsh interface ipv4 show dnsservers` "DHCP ile yapılandırıldı").
- [ ] Koruma açıkken Ferrydpi'yi tepsiden çıkar → DNS eski haline döner; yeniden açınca koruma tekrar açılır.
- [ ] Koruma açıkken Görev Yöneticisi'nden Ferrydpi'yi zorla sonlandır → Windows 10'da internet kesilebilir (yönlendirici öldü); Ferrydpi'yi aç → DNS onarılır, internet geri gelir, sonra koruma yeniden açılır.
- [ ] Koruma açıkken Ayarlar > Onar ve temizle → DNS eski haline döner, koruma kapalı görünür.
- [ ] (Kurulu sürüm) Koruma açıkken programı kaldır → DNS eski haline döner.

### 2. DNS koruması (Windows 11) — Kritik
- [ ] Ayarlar > DNS'i koru → onay penceresi → "Korunuyor: Cloudflare". `Get-DnsClientDohServerAddress` içinde 1.0.0.1 / 9.9.9.9 gibi kayıtlar var; `Resolve-DnsName discord.com` çalışıyor.
- [ ] Sağlayıcıyı Quad9 yap → durum "Korunuyor: Quad9", DNS sunucusu 9.9.9.9 olur.

### 3. DNS koruması (Windows 10) — Kritik
- [ ] DNS'i koru → adaptör DNS'i 127.0.0.1; `nslookup discord.com` yanıt veriyor; tarayıcı açılıyor.
- [ ] Cloudflare'e erişim engelliyken (ör. hosts dosyası değil, ağ seviyesinde) Quad9 yedeğine geçiş: loglarda "DoH cloudflare failed" ve sonra yanıtlar sürüyor.

### 4. Ağ değişimi — Önemli
- [ ] Koruma açıkken başka Wi-Fi'ye ya da telefon hotspot'una bağlan → birkaç saniye içinde yeni adaptörün DNS'i de değişir; korumayı kapatınca o da eski haline döner.
- [ ] VPN (WireGuard/OpenVPN vb.) açıkken VPN adaptörünün DNS'i değişmez.

### 5. Zehirleme algılama — Önemli
- [ ] DNS zehirlemesi olan bir ağda strateji bulucu → sonuçta "Ağının DNS'i bu siteler için yanlış yanıt veriyor" ve "DNS ayarlarını aç" düğmesi Ayarlar'a götürür.
- [ ] Ayarlar > Gizlilik > "Ararken DNS'i DoH ile denetle" kapalıyken bulucu Cloudflare'e DoH isteği göndermez (loglarda DoH satırı yok).

### 6. Arayüz — Önemli
- [ ] Koruma açıkken Ana ekranda Discord kartında "DNS korunuyor: Cloudflare" satırı.
- [ ] Onay penceresinde "Vazgeç" → anahtar kapalı kalır, hiçbir şey değişmez.

### 7. Port çakışması — Opsiyonel
- [ ] (Windows 10) 53. portu kullanan bir program (ör. Acrylic DNS, Pi-hole istemcisi) çalışırken açınca "başka bir program zaten DNS sunucusu çalıştırıyor" ve DNS değişmez.

## Bulunan sorunlar
| # | Sorun | Önem | Durum |
|---|-------|------|-------|
