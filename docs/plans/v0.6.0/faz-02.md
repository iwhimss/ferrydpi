# Faz 2 — Adaptör yönetimi, arayüz ve sürüm sonu

**Sürüm:** v0.6.0
**Durum:** Bekliyor

## Amaç
DNS değişiklikleri adaptör bazında yedeklenir ve geri yüklenir. Yeni bağlanan ağlar (başka Wi-Fi, VPN) doğru yönetilir. Kullanıcı DNS korumasını anlaşılır bir ekrandan yönetir.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/Dns/AdapterDnsManager.cs`, `Changes/DnsChanged.cs`
- `src/Ferrydpi.Core/Probes/DnsProbe.cs` — zehirleme algılamanın DoH karşılaştırmasıyla güçlendirilmesi
- `src/Ferrydpi.App/Views/SettingsView` — DNS bölümü
- Sürüm sonu dosyaları

## Adımlar
- [ ] Değiştirmeden önce her aktif adaptörün DNS ayarı (statik ya da DHCP, IPv4/IPv6 sunucuları) `DnsChanged` olarak deftere yazılır. Geri yüklemede DHCP olan adaptör yine DHCP'ye döner.
- [ ] Ağ değişimi: yeni adaptör geldiğinde koruma ona da uygulanır ve deftere eklenir. VPN adaptörlerine dokunulmaz (ad ve tür listesiyle tespit edilir).
- [ ] `DnsProbe`: sistem DNS cevabı ile DoH cevabı karşılaştırılır. Fark varsa ve bilinen engelleme IP'leri dönüyorsa "DNS zehirlemesi tespit edildi" olarak işaretlenir. Bulucu sonucunda DNS koruması önerilir.
- [ ] Arayüz: anahtar, sağlayıcı seçimi, durum ("Korunuyor: Cloudflare"), "Ayarları eski haline getir" butonu. Açıklama metni tüm sistemin DNS'inin değiştiğini açıkça söyler.
- [ ] Kaldırıcı ve "Onar / temizle" DNS geri yüklemesini kapsar (defter sayesinde ek kod gerekmez; testle doğrulanır).
- [ ] Sürüm sonu: TEST.md (DHCP/statik, Wi-Fi değişimi, zorla kapatma senaryoları), CHANGELOG, sürüm, STATE, GDD, ARCHITECTURE, README.

## Kabul kriterleri
- Koruma aç → kapat sonrası her adaptörün DNS ayarı birebir eskisi gibi.
- Koruma açıkken Wi-Fi değiştirildiğinde yeni ağ da korunuyor; kaldırmada o da geri yükleniyor.

## Notlar
- 
