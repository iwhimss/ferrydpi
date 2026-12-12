# Sürüm çıkarma

> İmza anahtarı yalnızca yerelde (`%APPDATA%\Ferrydpi-signing\ed25519.key`, DPAPI). CI hiçbir şey imzalamaz.

## 1. Hazırlık
1. `Directory.Build.props` içindeki `<Version>` ve `CHANGELOG.md` bölümü (`## [vX.Y.Z] — tarih`) güncel olsun. Sürüm notları bu bölümden alınır.
2. `dotnet test Ferrydpi.sln` geçsin. Strateji listesi değiştiyse önce `docs/strategies.md` adımları.

## 2. CI derlemesi
1. `git tag vX.Y.Z && git push origin vX.Y.Z`
2. `release.yml` etiketin sürümle aynı olduğunu denetler, `build/package.ps1` ile taşınabilir zip + kurulum dosyası + `SHA256SUMS.txt` üretir ve **taslak** pre-release açar. Derleme `Deterministic` + `ContinuousIntegrationBuild` ile yapılır.

## 3. Yerelde imzalama
1. Taslak release'teki dosyaları indir: `gh release download vX.Y.Z -D artifacts/download/vX.Y.Z`
2. `./build/make-update-manifest.ps1 -Version X.Y.Z -AssetsDir artifacts/download/vX.Y.Z` (her dosyanın `.sha256` ile uyuştuğunu denetler, `update.json` yazar). Doğrudan güncellenemeyecek eski sürümler varsa `-MinUpgradeFrom`.
3. `dotnet run --project tools/Ferrydpi.Sign -- sign artifacts/download/vX.Y.Z/update.json` → `update.json.sig`
4. `gh release upload vX.Y.Z artifacts/download/vX.Y.Z/update.json artifacts/download/vX.Y.Z/update.json.sig`
5. Release notlarını `.github/RELEASE_TEMPLATE.md`'den doldur ve yayınla. CI taslağı "pre-release" açar; kararlı sürümde bu işaret kaldırılmalı, yoksa beta kapalı kullanıcılar güncellemeyi görmez: `gh release edit vX.Y.Z --notes-file <notlar> --draft=false --prerelease=false --latest`. Beta sürümde (`X.Y.Z-beta.N`) işaret kalır.

## 4. Yayın sonrası doğrulama
- `./build/verify-release.ps1 -Version X.Y.Z`: yayındaki `update.json` + `.sig` + dosyaları indirir; imzayı gömülü anahtarla, boyutu ve SHA256'yı uygulamanın yaptığı gibi denetler. Hata verirse release'i taslağa geri al.

## Tekrarlanabilirlik
- .NET ikilileri aynı etiketten aynı SDK ile derlenince aynı olmalı. Inno Setup kurulum dosyası zaman damgası taşıdığı için bayt bayt aynı olmaz; içindeki dosyalar aynıdır. Kullanıcı tarafında güven, CI'a değil imzalı `update.json` içindeki SHA256 değerlerine dayanır.
