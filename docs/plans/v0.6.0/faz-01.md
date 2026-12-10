# Faz 1 — DoH çekirdeği

**Sürüm:** v0.6.0
**Durum:** Bekliyor

## Amaç
Windows sürümüne göre en az müdahaleli DoH yolu seçilir. Windows 11 kendi DoH desteğini kullanır. Windows 10'da (yerel DoH yok) Ferrydpi'nin içindeki küçük bir yönlendirici `127.0.0.1:53` üzerinden DoH'a köprü kurar.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/Dns/DohProvider.cs`, `Providers.json`
- `src/Ferrydpi.Core/Dns/Win11NativeDoh.cs` — `Set-DnsClientDohServerAddress` karşılığı API/WMI
- `src/Ferrydpi.Core/Dns/LocalDohForwarder.cs` — UDP/TCP 53 dinleyici → DoH (RFC 8484)
- `tests/Ferrydpi.Core.Tests/Dns/`

## Adımlar
- [ ] Sağlayıcı tanımı: ad, DoH şablonu, bootstrap IP'leri (DNS'e ihtiyaç duymadan bağlanmak için).
- [ ] Windows 11 yolu: sağlayıcı IP'lerini DoH sunucusu olarak kaydet (`AutoUpgrade`, `AllowFallbackToUdp=false`), adaptör DNS'ini bu IP'lere ayarla.
- [ ] Windows 10 yolu: `LocalDohForwarder` yalnızca `127.0.0.1` ve `::1` üzerinde dinler. Gelen sorguları DoH ile çözer, TTL'e uygun önbellek tutar. Hata durumunda SERVFAIL döner; düz DNS'e sessizce düşmez (zehirlemeyi geri getirmemek için).
- [ ] 53. port doluysa (başka DNS yazılımı) kullanıcıya açıklama yapılır ve özellik açılmaz.
- [ ] Yönlendirici v0.3 sonrası servisin içinde çalışır; servis yoksa uygulama süreciyle yaşar. Uygulama kapanırsa DNS ayarı mutlaka geri alınır, aksi halde internet kopar. Bunun için defter + açılışta onarım.
- [ ] Testler: DoH paket biçimi, önbellek TTL, sağlayıcı yedeğine geçiş, port çakışması.

## Kabul kriterleri
- Zehirlenmiş bir DNS ortamında (test ortamında sahte DNS) koruma açıkken Discord alan adları doğru çözülüyor.
- Ferrydpi zorla kapatılıp açıldığında DNS ayarı otomatik onarılıyor; internet erişimi kesilmiyor.

## Notlar
- 
