# Proje Durumu

> Her oturumun sonunda güncellenir. 30 satırı geçmesin; eski bilgiler CHANGELOG'da ve git geçmişinde durur.
> Bu dosya, yeni açılan bir oturumun "nerede kalmıştık" sorusuna cevap verir.

**Son güncelleme:** 2026-12-10 — claude
**Yayındaki sürüm:** yok (henüz yayın yapılmadı)
**Aktif sürüm:** v0.1.0 → `docs/plans/v0.1.0/plan.md` (Uygulanıyor)
**Aktif faz:** Faz 2 — Motor ikilisi hattı ve lisanslar

## Son oturumda yapılanlar
- Faz 1 bitti: çözüm (Core / App / Tests), ayarlar, maskeli log + log halkası, TR/EN yerelleştirme, tek örnek, global hata yakalama, CI.

## Yarım kalanlar
- Faz 2–9.

## Sıradaki adım
- Faz 2: `engines.lock.json` + `build/fetch-deps.ps1`, motor bütünlük kontrolü, LICENSE ve THIRD_PARTY_NOTICES.

## Bilinen sorunlar / dikkat edilecekler
- Makinede yalnızca .NET SDK 10 var; projeler net8.0 hedefliyor (global.json rollForward).
- Debug derlemesi yönetici izni istemez (UI geliştirmesi için); motor işlemleri için Release ya da yönetici gerekir.
- Discord ses testinin oturum açmadan yapılıp yapılamayacağı belirsiz (Faz 5 araştırma adımı).
- Metin eklerken `src/Ferrydpi.App/Resources/strings.tsv` düzenlenir, sonra `python tools/gen_resx.py`.
