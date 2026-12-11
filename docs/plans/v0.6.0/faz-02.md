# Faz 2 — Adaptör yönetimi, arayüz ve sürüm sonu

**Sürüm:** v0.6.0
**Durum:** Bitti

## Amaç
DNS değişiklikleri adaptör bazında yedeklenir ve geri yüklenir. Yeni bağlanan ağlar (başka Wi-Fi, VPN) doğru yönetilir. Kullanıcı DNS korumasını anlaşılır bir ekrandan yönetir.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/Dns/AdapterDnsManager.cs`, `Changes/DnsChanged.cs`
- `src/Ferrydpi.Core/Probes/DnsProbe.cs` — zehirleme algılamanın DoH karşılaştırmasıyla güçlendirilmesi
- `src/Ferrydpi.App/Views/SettingsView` — DNS bölümü
- Sürüm sonu dosyaları

## Adımlar
- [x] Değiştirmeden önce her aktif adaptörün DNS ayarı (statik ya da DHCP, IPv4/IPv6 sunucuları) `DnsChanged` olarak deftere yazılır. Geri yüklemede DHCP olan adaptör yine DHCP'ye döner.
- [x] Ağ değişimi: yeni adaptör geldiğinde koruma ona da uygulanır ve deftere eklenir. VPN adaptörlerine dokunulmaz (ad ve tür listesiyle tespit edilir).
- [x] `DnsProbe`: sistem DNS cevabı ile DoH cevabı karşılaştırılır. Fark varsa ve bilinen engelleme IP'leri dönüyorsa "DNS zehirlemesi tespit edildi" olarak işaretlenir. Bulucu sonucunda DNS koruması önerilir.
- [x] Arayüz: anahtar, sağlayıcı seçimi, durum ("Korunuyor: Cloudflare"), "Ayarları eski haline getir" butonu. Açıklama metni tüm sistemin DNS'inin değiştiğini açıkça söyler.
- [x] Kaldırıcı ve "Onar / temizle" DNS geri yüklemesini kapsar (defter sayesinde ek kod gerekmez; testle doğrulanır).
- [x] Sürüm sonu: TEST.md (DHCP/statik, Wi-Fi değişimi, zorla kapatma senaryoları), CHANGELOG, sürüm, STATE, GDD, ARCHITECTURE, README.

## Kabul kriterleri
- Koruma aç → kapat sonrası her adaptörün DNS ayarı birebir eskisi gibi.
- Koruma açıkken Wi-Fi değiştirildiğinde yeni ağ da korunuyor; kaldırmada o da geri yükleniyor.

## Notlar
- Dosya adları plandan farklı: `WindowsAdapterDns.cs` (okuma: TCP/IP kayıt defteri `NameServer`, boşsa DHCP; yazma: arayüz numarasıyla netsh; kaybolmuş adaptörün değeri doğrudan kayıt defterine yazılıyor) ve `DnsProtection.cs` (aç/kapa, ağ değişimi, açılışta onarım). Ayrı `DnsChanged` yerine faz 1'deki `DnsLedger` kullanıldı (dns-ledger.json); genel ChangeLedger'a eklenmedi çünkü geri yükleme adaptör başına ve kısmi olabiliyor.
- Koruma motoru çalıştıran süreçte yaşıyor: servis kuruluysa serviste, değilse uygulamada (IPC komutu `SetDns`, durum `IpcSnapshot.Dns`). Süreç kapanırken DNS geri yükleniyor, tercih kayıtlı kalıyor; sonraki açılışta önce kalıntı onarılıyor, sonra koruma yeniden açılıyor.
- Windows 11: adaptörler sağlayıcının ve yedeğin IP'lerine (ör. 1.1.1.1, 9.9.9.9) yönlendiriliyor, ikisi de DoH olarak kayıtlı. Windows 10: 127.0.0.1 (ve IPv6 açıksa ::1).
- VPN / sanal adaptör tespiti: tür (Tunnel, Ppp, Loopback) + ad/açıklama listesi (WireGuard, Wintun, TAP, OpenVPN, Tailscale, ZeroTier, Hyper-V, VMware, VirtualBox...). Yalnızca ağ geçidi olan, bağlı adaptörler.
- `DnsProbe`: engel sayfası / özel IP cevabı → zehirlenmiş. Sistem hiç cevap vermezse ve DoH cevap veriyorsa → zehirlenmiş (NXDOMAIN engeli). DoH denetimi Ayarlar > Gizlilik'ten kapatılabilir ("Ararken DNS'i DoH ile denetle"). Bulucu sonucunda öneri ve "DNS ayarlarını aç".
- Onar: DNS geri yüklenir ve koruma kapanır (servis çalışıyorsa servis kendi yönetir). Kaldırma: her durumda defterden geri yükleme.
- Ana ekranda rozet yerine Discord kartında "DNS korunuyor: Cloudflare" satırı (diğer satırlarla aynı düzen). 
- Adaptör yönetimi, arayüz ve sürüm sonu tamam
