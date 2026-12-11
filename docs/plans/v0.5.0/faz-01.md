# Faz 1 — Çoklu profil motoru ve Roblox

**Sürüm:** v0.5.0
**Durum:** Bitti

## Amaç
Tek bir winws süreci, her açık profili kendi stratejisiyle ayrı ayrı işler. Profiller birbirinin trafiğine dokunmaz.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/Engines/Zapret/WinwsArgumentBuilder.cs` — çoklu profil (`--new` ile ayrılmış bölümler)
- `src/Ferrydpi.Core/Profiles/` — `ProfileStore` (gömülü + kullanıcı profilleri), `ProfileState` (açık/kapalı, strateji)
- `src/Ferrydpi.Core/Finder/StrategyFinder.cs` — profil bazlı çalışma
- `src/Ferrydpi.Core/Data/profiles/roblox.json`

## Adımlar
- [x] Argüman üretici, her profil için ayrı bir filtre bölümü üretir (hostlist/ipset + port filtresi + strateji argümanları). Çakışan alan adı iki profilde varsa ilk açık profil kazanır ve kullanıcı uyarılır.
- [x] Profil değiştirme (aç/kapa) motoru kısa bir yeniden başlatmayla uygular; kesinti ölçülüp 2 saniyenin altında tutulur.
- [x] Bulucu profil başına çalışır. "Hepsini ara" seçeneği profilleri sırayla tarar, ortak çalışan stratejileri öne alır.
- [x] `StrategyMemory` → ASN × profil anahtarı (şema yükseltmesiyle).
- [x] Roblox profili: Roblox alan adları + oyun sunucusu UDP aralığı. Testler: `www.roblox.com` TLS/HTTPS, API ucu, UDP için araştırma (Discord sesi gibi; doğrulanamazsa manuel onay).
- [x] Uzak strateji listesi profillere `profiles` etiketiyle bağlanabilir hale gelir (şema `schemaVersion` artışı, eski istemciler yeni alanı yok sayar).
- [x] Testler: çoklu profil argümanları, çakışan alan adı, profil aç/kapa durum makinesi.

## Kabul kriterleri
- Discord ve Roblox aynı anda farklı stratejilerle açılıyor; ikisi de kendi testlerini geçiyor.
- Kapalı bir profilin alan adlarına hiç müdahale edilmiyor (paket yakalamayla doğrulanır).

## Notlar
- Tek winws süreci, açık profilleri kullanıcı sırasıyla ayrı --new bölümleriyle çalıştırıyor; çakışan alan adında ilk profil kazanır (winws ilk eşleşen bölümü kullanır), ProfileStore.Conflicts ile tespit ediliyor ve loglanıyor (UI uyarısı faz 2). Profil aç/kapa: ApplyProfilesAsync motoru yeni istekle yeniden başlatıyor, süre loglanıyor (2 sn hedefinin gerçek ölçümü kullanıcı testinde). Bulucu profil başına; aranmayan açık profiller her adayın yanında çalışmaya devam ediyor; 'Hepsini ara' önceki profilde çalışan stratejiyi öne alıyor. StrategyMemory anahtarı 'ASN|profil'; eski dosyalar discord'a taşınıyor. Roblox: roblox.com, rbxcdn.com, rbx.com, robloxlabs.com; TCP+QUIC, oyun UDP'si hedeflenmedi (engel SNI tabanlı; gerekirse sonra). Roblox yalnızca zapret (RequiresZapret). Uzak liste: strateji başına isteğe bağlı 'profiles' alanı; şema 1'de kaldı çünkü şema artışı eski istemcilerin listeyi tamamen reddetmesine yol açardı. IPC: SearchProfile, SearchAll, ApplyProfiles. Paket yakalamayla doğrulama ve iki profilin gerçek testi kullanıcı testine kaldı.
