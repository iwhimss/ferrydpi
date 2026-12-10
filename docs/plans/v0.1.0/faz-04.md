# Faz 4 — Profil ve strateji modeli

**Sürüm:** v0.1.0
**Durum:** Bitti

## Amaç
Profiller (hangi trafiğe dokunulacağı) ve stratejiler (nasıl dokunulacağı) veri olarak tanımlanır, koddan ayrılır. Discord profili ve ilk strateji listesi uygulamaya gömülür. Bu şemalar v0.2'deki uzaktan güncellenen liste ve v0.5'teki çoklu profil için temel olur.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/Profiles/Profile.cs`, `ProfileStore.cs`, `HostlistWriter.cs`
- `src/Ferrydpi.Core/Strategies/Strategy.cs`, `StrategyCatalog.cs`
- `src/Ferrydpi.Core/Data/profiles/discord.json` (gömülü kaynak)
- `strategies/strategies.json` (repo kökünde; v0.1'de derleme anında gömülür, v0.2'de uzaktan da çekilir)
- `docs/strategies.md` — şema belgesi

## Adımlar
- [x] Profil şeması: `id`, `name` (tr/en), `hosts` (alan adları, alt alan adları dahil), `ipsets` (CIDR, ses sunucuları için), `tcpPorts`, `udpPorts`, `tests` (faz 5'teki testlerin bu profil için hedefleri), `schemaVersion`.
- [x] Discord profili: `discord.com`, `discordapp.com`, `discord.gg`, `discord.media`, `discordapp.net`, `discord.co`, `discordcdn.com`, `gateway.discord.gg`, `cdn.discordapp.com` ve benzerleri. Ses için UDP 50000–65535 ve bilinen ses sunucusu IP aralıkları. Liste, güncel zapret topluluk listeleriyle karşılaştırılarak hazırlanır.
- [x] `HostlistWriter`: profilden `state/hostlists/<profil>.txt` ve `ipset-<profil>.txt` üretir (winws `--hostlist` / `--ipset`). Dosya değişmediyse yeniden yazmaz.
- [x] Strateji şeması: `id` (kalıcı, ör. `tls-fake-split2-v1`), `engine` (`zapret`), `protocols` (`tcp-tls`, `tcp-http`, `udp-quic`, `udp-discord`), `args` (protokol başına argüman şablonu dizisi, `{hostlist}`, `{ipset}`, `{fake:quic}` gibi yer tutucularla), `cost` (hafiflik puanı: düşük = daha az müdahale, daha az CPU), `tags` (ör. `ttnet`, `superonline`), `minAppVersion`, `notes`.
- [x] Hafiflik ilkesi: `cost` elle verilir ve belgelenir. Örneğin yalnızca split, fake + split'ten hafiftir; yalnızca TCP, TCP + UDP'den hafiftir. Bulucu bu puana göre sıralar.
- [x] İlk strateji listesi: Türkiye'de bilinen çalışan zapret stratejilerinden 15–25 aday. TLS için split/disorder/fake varyantları, QUIC ve Discord ses UDP için fake varyantları. Her birine kaynak notu düşülür.
- [x] `StrategyCatalog`: gömülü listeyi yükler, şema doğrular, `minAppVersion` uymayanları eler. Bozuk girdi tüm listeyi düşürmez, sadece o girdi atlanır ve loga yazılır.
- [x] Testler: şema doğrulama, yer tutucu çözme, hostlist üretimi, `cost` sıralaması.

## Kabul kriterleri
- Katalogdaki her strateji Discord profiliyle geçerli bir winws argüman listesine dönüşüyor (test).
- Bozuk bir strateji girdisi atlanıyor, diğerleri yükleniyor.
- `docs/strategies.md` şemayı ve yeni strateji ekleme adımlarını anlatıyor.

## Notlar
- Strateji listesi en sık değişecek veri. Bu yüzden v0.2'de uygulama sürümünden bağımsız güncellenecek.
- Şema farkı: her strateji tek bir 'protocol' taşır (tcpTls / udpQuic / udpVoice); yer tutucu yerine filtreler ve dosyalar tamamen WinwsArgumentBuilder'da üretilir, strateji yalnızca desync argümanı verir. Fake .bin dosyaları kullanılmadığı için yer tutucu gerekmedi. Operatör etiketleri boş; gerçek sonuçlar geldikçe uzak listede doldurulacak.
