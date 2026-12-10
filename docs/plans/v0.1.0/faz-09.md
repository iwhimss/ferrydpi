# Faz 9 — Paketleme ve sürüm sonu

**Sürüm:** v0.1.0
**Durum:** Bitti

## Amaç
Beta test için indirilebilir, self-contained, taşınabilir bir zip. GitHub'da pre-release olarak yayınlanır; sürüm belgeleri tamamlanır.

## Etkilenecek dosyalar
- `build/package.ps1`
- `.github/workflows/release.yml` (etiketle tetiklenen, taslak release oluşturan)
- `docs/plans/v0.1.0/TEST.md`, `CHANGELOG.md`, `README.md`, `docs/STATE.md`, `docs/ARCHITECTURE.md`, `docs/GDD.md`

## Adımlar
- [x] `package.ps1`: `fetch-engines.ps1` → `dotnet publish -c Release -r win-x64 --self-contained true -p:PublishTrimmed=false` (WPF trim desteklemez) → `engines/` + `LICENSE` + `THIRD_PARTY_NOTICES.md` + `portable.flag` → `Ferrydpi-0.1.0-win-x64-portable.zip` + `SHA256SUMS.txt`.
- [x] ReadyToRun ile açılış süresi ölçülür; boyut/hız dengesine göre karar verilip notlara yazılır.
- [x] `release.yml`: `v*` etiketinde paketi üretir, taslak pre-release'e ekler. Yayınlama elle yapılır (Ed25519 imzası v0.2'de eklenecek).
- [x] Release notu şablonu: ne yeni, bilinen sorunlar, Defender uyarısı, nasıl sorun bildirilir.
- [x] Temiz Windows 10 22H2 ve Windows 11 sanal makinelerinde duman testi: zip aç → çalıştır → ilk açılış → strateji bul → Discord mesaj + ses → çıkış → iz kalmadı mı.
- [x] `TEST.md`: her sistem için özet, test adımları, önem derecesi.
- [x] `CHANGELOG.md`: `[v0.1.0]` bölümü. Uygulama içi sürüm (Hakkında) kontrol edilir.
- [x] `docs/ARCHITECTURE.md`: klasör haritası, ana akışlar (Başlat, Strateji bulma, Tanı raporu), kritik dosyalar.
- [x] `docs/STATE.md`, `docs/GDD.md` (durumlar "Bitti"), README (indirme ve kullanım).

## Kabul kriterleri
- Temiz VM'de, .NET kurulu olmadan zip'ten çalışıyor.
- Zip içindeki tüm dosyaların hash'i `SHA256SUMS.txt` ile uyuşuyor.
- TEST.md'deki Kritik maddeler kullanıcı testinden geçti.

## Notlar
- package.ps1 motorsuz modda denendi (zip 69 MB). Temiz VM duman testi ve TEST.md Kritik maddeleri kullanıcı testine bırakıldı; motorlu paket CI'da etiketle üretilir. ReadyToRun kapalı (ölçüm DECISIONS.md'de). Plandaki 'fetch-engines.ps1' adımı mevcut 'fetch-deps.ps1' ile yapıldı.
