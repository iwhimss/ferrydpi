# Faz 1 — Çoklu profil motoru ve Roblox

**Sürüm:** v0.5.0
**Durum:** Bekliyor

## Amaç
Tek bir winws süreci, her açık profili kendi stratejisiyle ayrı ayrı işler. Profiller birbirinin trafiğine dokunmaz.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/Engines/Zapret/WinwsArgumentBuilder.cs` — çoklu profil (`--new` ile ayrılmış bölümler)
- `src/Ferrydpi.Core/Profiles/` — `ProfileStore` (gömülü + kullanıcı profilleri), `ProfileState` (açık/kapalı, strateji)
- `src/Ferrydpi.Core/Finder/StrategyFinder.cs` — profil bazlı çalışma
- `src/Ferrydpi.Core/Data/profiles/roblox.json`

## Adımlar
- [ ] Argüman üretici, her profil için ayrı bir filtre bölümü üretir (hostlist/ipset + port filtresi + strateji argümanları). Çakışan alan adı iki profilde varsa ilk açık profil kazanır ve kullanıcı uyarılır.
- [ ] Profil değiştirme (aç/kapa) motoru kısa bir yeniden başlatmayla uygular; kesinti ölçülüp 2 saniyenin altında tutulur.
- [ ] Bulucu profil başına çalışır. "Hepsini ara" seçeneği profilleri sırayla tarar, ortak çalışan stratejileri öne alır.
- [ ] `StrategyMemory` → ASN × profil anahtarı (şema yükseltmesiyle).
- [ ] Roblox profili: Roblox alan adları + oyun sunucusu UDP aralığı. Testler: `www.roblox.com` TLS/HTTPS, API ucu, UDP için araştırma (Discord sesi gibi; doğrulanamazsa manuel onay).
- [ ] Uzak strateji listesi profillere `profiles` etiketiyle bağlanabilir hale gelir (şema `schemaVersion` artışı, eski istemciler yeni alanı yok sayar).
- [ ] Testler: çoklu profil argümanları, çakışan alan adı, profil aç/kapa durum makinesi.

## Kabul kriterleri
- Discord ve Roblox aynı anda farklı stratejilerle açılıyor; ikisi de kendi testlerini geçiyor.
- Kapalı bir profilin alan adlarına hiç müdahale edilmiyor (paket yakalamayla doğrulanır).

## Notlar
- 
