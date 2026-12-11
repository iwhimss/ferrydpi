# Faz 1 — İmzalı release hattı

**Sürüm:** v0.4.0
**Durum:** Bitti

## Amaç
Her release; kurulum dosyası, taşınabilir zip, `SHA256SUMS.txt` ve imzalı `update.json` ile çıkar. Özel anahtar CI'a girmez.

## Etkilenecek dosyalar
- `.github/workflows/release.yml`
- `build/package.ps1`, `build/make-update-manifest.ps1`
- `tools/Ferrydpi.Sign` — dosya imzalama komutu
- `docs/RELEASING.md` — sürüm çıkarma adımları

## Adımlar
- [x] CI, `v*` etiketinde tekrarlanabilir build alır (`Deterministic`, `ContinuousIntegrationBuild`), paketleri ve `SHA256SUMS.txt`'yi taslak release'e ekler.
- [x] `update.json`: `{ version, channel, publishedAt, minUpgradeFrom, notes: {tr, en}, assets: [{kind: installer|portable, url, size, sha256}] }`.
- [x] İmzalama yerelde yapılır: `docs/RELEASING.md` adımları → CI artefaktlarını indir → hash'leri doğrula → `update.json`'ı üret → `Ferrydpi.Sign sign` → `update.json` + `update.json.sig` release'e yüklenir → release yayınlanır.
- [x] Yayın sonrası doğrulama betiği: yayındaki dosyaları indirip imza ve hash kontrolü yapar.

## Kabul kriterleri
- Aynı etiket iki kez build edildiğinde ikililer aynı hash'i veriyor (ya da fark notlara yazılmış).
- İmzasız ya da hash'i uymayan bir release, faz 2'deki istemci tarafından reddediliyor.

## Notlar
- update.json, strateji listesiyle aynı Ed25519 anahtarıyla imzalanıyor. İstemci tarafı model (UpdateManifest + SemVersion) bu fazda yazıldı ve testli: imza, URL yalnızca bu reponun releases/download yolu, şema/sürüm/kanal/boyut/SHA256 kontrolü. Betik çıktısı istemci doğrulayıcısından geçiyor (FERRYDPI_MANIFEST testi). Kanal: 0.x ve '-' içeren sürümler beta. İngilizce sürüm notu şimdilik release sayfasına bağlantı (CHANGELOG yalnızca Türkçe). Tekrarlanabilir build kabul kriteri: .NET tarafı Deterministic + ContinuousIntegrationBuild; Inno kurulum dosyası zaman damgası yüzünden bayt bayt aynı değil, RELEASING.md'ye yazıldı. İki CI derlemesinin karşılaştırılması ilk gerçek etikette yapılacak.
