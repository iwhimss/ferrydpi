# Faz 2 — İmzalı uzak strateji listesi

**Sürüm:** v0.2.0
**Durum:** Bitti

## Amaç
`strategies/strategies.json`, repodaki imzalı haliyle uygulamaya ulaşır. İmza tutmazsa liste reddedilir. Ağ yoksa ya da kaynaklar engelliyse önbellekteki ya da gömülü liste kullanılır.

## Etkilenecek dosyalar
- `tools/Ferrydpi.Sign/` — imzalama CLI'ı (anahtar üret, imzala, doğrula)
- `strategies/strategies.json`, `strategies/strategies.json.sig`
- `src/Ferrydpi.Core/Security/SignatureVerifier.cs` — Ed25519 (BouncyCastle.Cryptography, MIT), gömülü açık anahtar
- `src/Ferrydpi.Core/Strategies/RemoteStrategySource.cs`, `StrategyCatalog.cs`
- `docs/strategies.md` — liste güncelleme ve imzalama süreci

## Adımlar
- [x] `Ferrydpi.Sign keygen`: anahtar çifti üretir. Özel anahtar repo dışında saklanır (kullanıcının makinesinde, parola korumalı). Açık anahtar `SignatureVerifier`'a gömülür. Anahtar kaybı ve döndürme süreci `docs/strategies.md`'ye yazılır.
- [x] Liste zarfı: `{ schemaVersion, listVersion (artan tamsayı), publishedAt, minAppVersion, strategies[], operators? }`. İmza, dosyanın tam baytları üzerinden ayrı `.sig` dosyasında.
- [x] `RemoteStrategySource`: açılışta ve 12 saatte bir (ayar: `allowStrategyUpdates`, varsayılan açık, ilk açılışta açıklanır) `.json` ve `.sig` indirilir. Doğrulama sırası: imza → şema → `listVersion` mevcuttan büyük mü (geri alma saldırısına karşı) → `minAppVersion`.
- [x] Önbellek: `cache/strategies.json` + `.sig`. Açılışta da yeniden doğrulanır.
- [x] Geri düşüş sırası: geçerli uzak liste → geçerli önbellek → gömülü liste. Hangisinin kullanıldığı Hakkında ekranında ve tanı raporunda yazılır.
- [x] Liste değiştiğinde kayıtlı strateji yeni listede yoksa ya da `deprecated` işaretliyse kullanıcıya "Yeniden ara" önerilir.
- [x] Release imzası da aynı anahtar ve araçla yapılacak (v0.4); araç buna göre genel tutulur.
- [x] Testler: geçerli/geçersiz imza, eski `listVersion`, bozuk JSON, iki kaynağın da çökmesi.

## Kabul kriterleri
- İmzası bozuk bir liste reddediliyor ve log'a yazılıyor; uygulama önbellekle çalışmaya devam ediyor.
- Repodaki listeye yeni strateji eklenip imzalandığında, uygulama yeniden başlatılmadan ya da en geç 12 saat içinde onu görüyor.

## Notlar
- Özel anahtar DPAPI ile korunuyor (parola yerine; kullanıcı Windows hesabına bağlı), yedek ve döndürme süreci docs/strategies.md'de. Ayar adı mevcut 'AllowStrategyUpdates'. İstekler ilk açılış gizlilik adımından sonra başlar. Zarfta 'operators' alanı henüz kullanılmıyor. Liste v2 imzalandı; repo listesinin imzasını CI'da bir test doğruluyor.
