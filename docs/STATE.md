# Proje Durumu

> Her oturumun sonunda güncellenir. 30 satırı geçmesin; eski bilgiler CHANGELOG'da ve git geçmişinde durur.
> Bu dosya, yeni açılan bir oturumun "nerede kalmıştık" sorusuna cevap verir.

**Son güncelleme:** 2026-12-10 — claude
**Yayındaki sürüm:** yok (henüz yayın yapılmadı)
**Aktif sürüm:** v0.1.0 → plan henüz yazılmadı (`docs/plans/v0.1.0/plan.md` açılacak)
**Aktif faz:** — (planlama öncesi)

## Son oturumda yapılanlar
- Proje netleştirildi; GDD, AGENTS.md, DECISIONS.md dolduruldu.
- Tasarım dili belirlendi (`docs/DESIGN.md`): Frekans görsel dili + `ferryCrossing` imza hareketi, mikro hareketler seçildi.
- README, CHANGELOG, `.gitignore` eklendi; git deposu kuruldu ve GitHub'a (iwhimss/ferrydpi) pushlandı.

## Yarım kalanlar
- Henüz kod yok. `docs/ARCHITECTURE.md` boş; kod iskeletiyle doldurulacak.
- `LICENSE` (GPLv3 tam metni) ve `THIRD_PARTY_NOTICES` dosyaları henüz yok.

## Sıradaki adım
- v0.1.0 planını yaz (`docs/plans/v0.1.0/`), açık soruları kullanıcıyla netleştir, onay al.

## Bilinen sorunlar / dikkat edilecekler
- WinDivert bazı anti-cheat/antivirüslerle çakışabilir; test makinelerinde dikkat.
- Strateji testleri birden fazla operatörde yapılmalı (beta test ağı).
- WPF'te taşan easing'ler `KeySpline` ile değil `BackEase` ile yapılmalı (DESIGN.md → Hareket).
