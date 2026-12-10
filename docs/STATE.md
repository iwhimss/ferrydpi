# Proje Durumu

> Her oturumun sonunda güncellenir. 30 satırı geçmesin; eski bilgiler CHANGELOG'da ve git geçmişinde durur.
> Bu dosya, yeni açılan bir oturumun "nerede kalmıştık" sorusuna cevap verir.

**Son güncelleme:** 2026-12-11 — claude
**Yayındaki sürüm:** yok (henüz yayın yapılmadı)
**Aktif sürüm:** v0.1.0 → `docs/plans/v0.1.0/plan.md` (Uygulanıyor)
**Aktif faz:** Faz 5 — Erişim testleri ve strateji bulucu

## Son oturumda yapılanlar
- Faz 1 bitti: çözüm (Core / App / Tests), ayarlar, maskeli log + log halkası, TR/EN yerelleştirme, tek örnek, global hata yakalama, CI.
- Faz 2 bitti: `deps.lock.json` + `build/fetch-deps.ps1` (motor + font, SHA256 sabit), çalışma zamanı bütünlük kontrolü, LICENSE, THIRD_PARTY_NOTICES.
- Faz 3 bitti: ProcessEngine durum makinesi, ZapretEngine, Job Object, WinDivert servis yönetimi, çakışma algılama.
- Faz 4 bitti: Discord profili, 20 stratejilik liste, StrategyCatalog, HostlistWriter, `docs/strategies.md`.

## Yarım kalanlar
- Faz 5–9.

## Sıradaki adım
- Faz 5: prob'lar (DNS/TLS/HTTPS/gateway/ses), StrategyFinder, StrategyMemory.

## Bilinen sorunlar / dikkat edilecekler
- Bu makinede Defender zapret arşivini karantinaya alıyor; motorlar yerelde yok. Gerçek motor testi için kullanıcı kendi isteğiyle `artifacts` klasörüne istisna ekleyip `build/fetch-deps.ps1` çalıştırmalı.
- Makinede yalnızca .NET SDK 10 var; projeler net8.0 hedefliyor (global.json rollForward).
- Debug derlemesi yönetici izni istemez (UI geliştirmesi için); motor işlemleri için Release ya da yönetici gerekir.
- Discord ses testinin oturum açmadan yapılıp yapılamayacağı belirsiz (Faz 5 araştırma adımı).
- Metin eklerken `src/Ferrydpi.App/Resources/strings.tsv` düzenlenir, sonra `python tools/gen_resx.py`.
