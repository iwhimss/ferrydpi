# Faz 1 — DoH çekirdeği

**Sürüm:** v0.6.0
**Durum:** Bitti

## Amaç
Windows sürümüne göre en az müdahaleli DoH yolu seçilir. Windows 11 kendi DoH desteğini kullanır. Windows 10'da (yerel DoH yok) Ferrydpi'nin içindeki küçük bir yönlendirici `127.0.0.1:53` üzerinden DoH'a köprü kurar.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/Dns/DohProvider.cs`, `Providers.json`
- `src/Ferrydpi.Core/Dns/Win11NativeDoh.cs` — `Set-DnsClientDohServerAddress` karşılığı API/WMI
- `src/Ferrydpi.Core/Dns/LocalDohForwarder.cs` — UDP/TCP 53 dinleyici → DoH (RFC 8484)
- `tests/Ferrydpi.Core.Tests/Dns/`

## Adımlar
- [x] Sağlayıcı tanımı: ad, DoH şablonu, bootstrap IP'leri (DNS'e ihtiyaç duymadan bağlanmak için).
- [x] Windows 11 yolu: sağlayıcı IP'lerini DoH sunucusu olarak kaydet (`AutoUpgrade`, `AllowFallbackToUdp=false`), adaptör DNS'ini bu IP'lere ayarla.
- [x] Windows 10 yolu: `LocalDohForwarder` yalnızca `127.0.0.1` ve `::1` üzerinde dinler. Gelen sorguları DoH ile çözer, TTL'e uygun önbellek tutar. Hata durumunda SERVFAIL döner; düz DNS'e sessizce düşmez (zehirlemeyi geri getirmemek için).
- [x] 53. port doluysa (başka DNS yazılımı) kullanıcıya açıklama yapılır ve özellik açılmaz.
- [x] Yönlendirici v0.3 sonrası servisin içinde çalışır; servis yoksa uygulama süreciyle yaşar. Uygulama kapanırsa DNS ayarı mutlaka geri alınır, aksi halde internet kopar. Bunun için defter + açılışta onarım.
- [x] Testler: DoH paket biçimi, önbellek TTL, sağlayıcı yedeğine geçiş, port çakışması.

## Kabul kriterleri
- Zehirlenmiş bir DNS ortamında (test ortamında sahte DNS) koruma açıkken Discord alan adları doğru çözülüyor.
- Ferrydpi zorla kapatılıp açıldığında DNS ayarı otomatik onarılıyor; internet erişimi kesilmiyor.

## Notlar
- Sağlayıcılar `Data/dns/providers.json` içinde gömülü: Cloudflare (varsayılan), Quad9 (yedek), Google, AdGuard. `DohResolver` bootstrap IP'lerine doğrudan bağlanıyor (sistem DNS'ine sormuyor), TLS yine gerçek ad ile doğrulanıyor; sorgu kimliği kablo üzerinde 0 (RFC 8484), yanıtta geri yazılıyor.
- `CachingResolver`: TTL 30 sn – 1 saat arası, hata yanıtları en fazla 30 sn, 4096 girdi.
- `LocalDohForwarder`: yalnızca 127.0.0.1 ve ::1 (UDP + TCP); 512 bayttan büyük yanıtta EDNS boyutuna bakılıyor, sığmıyorsa TC=1. Soketlerden biri doluysa hiçbiri açık kalmıyor (`DnsPortInUseException`).
- `Win11NativeDoh`: netsh `dns add encryption ... autoupgrade=yes udpfallback=no`; Windows'un hazır kayıtlarına (ör. 1.1.1.1) dokunulmuyor, yalnızca eklenenler geri siliniyor.
- `DnsLedger` + `DnsRestore`: değişiklikten ÖNCE yazılıyor; geri yüklemede her adaptör ayrı, başarısız olan bir sonraki denemeye kalıyor. Adaptör DNS'ini okuyup yazan `IAdapterDns` gerçeklemesi, servis içinde barındırma ve açılışta onarım bağlantısı faz 2'de (adaptör yönetimiyle birlikte).
- Kabul kriterleri gerçek ağda faz 2 sonunda denenecek (koruma henüz arayüzden açılamıyor). 
- DoH çekirdeği hazır; adaptör ve arayüz faz 2
