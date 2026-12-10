# Faz 1 — İmzalı release hattı

**Sürüm:** v0.4.0
**Durum:** Bekliyor

## Amaç
Her release; kurulum dosyası, taşınabilir zip, `SHA256SUMS.txt` ve imzalı `update.json` ile çıkar. Özel anahtar CI'a girmez.

## Etkilenecek dosyalar
- `.github/workflows/release.yml`
- `build/package.ps1`, `build/make-update-manifest.ps1`
- `tools/Ferrydpi.Sign` — dosya imzalama komutu
- `docs/RELEASING.md` — sürüm çıkarma adımları

## Adımlar
- [ ] CI, `v*` etiketinde tekrarlanabilir build alır (`Deterministic`, `ContinuousIntegrationBuild`), paketleri ve `SHA256SUMS.txt`'yi taslak release'e ekler.
- [ ] `update.json`: `{ version, channel, publishedAt, minUpgradeFrom, notes: {tr, en}, assets: [{kind: installer|portable, url, size, sha256}] }`.
- [ ] İmzalama yerelde yapılır: `docs/RELEASING.md` adımları → CI artefaktlarını indir → hash'leri doğrula → `update.json`'ı üret → `Ferrydpi.Sign sign` → `update.json` + `update.json.sig` release'e yüklenir → release yayınlanır.
- [ ] Yayın sonrası doğrulama betiği: yayındaki dosyaları indirip imza ve hash kontrolü yapar.

## Kabul kriterleri
- Aynı etiket iki kez build edildiğinde ikililer aynı hash'i veriyor (ya da fark notlara yazılmış).
- İmzasız ya da hash'i uymayan bir release, faz 2'deki istemci tarafından reddediliyor.

## Notlar
- 
