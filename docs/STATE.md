# Proje Durumu

> Her oturumun sonunda güncellenir. 30 satırı geçmesin; eski bilgiler CHANGELOG'da ve git geçmişinde durur.
> Bu dosya, yeni açılan bir oturumun "nerede kalmıştık" sorusuna cevap verir.

**Son güncelleme:** 2026-12-10 — claude
**Yayındaki sürüm:** yok (henüz yayın yapılmadı)
**Aktif sürüm:** v0.1.0 → `docs/plans/v0.1.0/plan.md` (durum: Planlanıyor, onay bekliyor)
**Aktif faz:** — (onaydan sonra Faz 1 — Çözüm iskeleti ve altyapı)

## Son oturumda yapılanlar
- v0.1.0 – v1.0.0 arası tüm sürüm planları yazıldı (`docs/plans/`); yol haritası GDD'de.
- Dağıtım, imzalama, sürüm sırası ve mimari kararları DECISIONS.md'ye eklendi.

## Yarım kalanlar
- Henüz kod yok. Kodlamaya kullanıcı onayı olmadan başlanmayacak.
- Plan dosyalarındaki "Açık sorular" cevap bekliyor (önce v0.1.0'dakiler).
- `LICENSE` ve `THIRD_PARTY_NOTICES` v0.1 Faz 2'de eklenecek.

## Sıradaki adım
- v0.1.0 açık sorularını cevapla → planı "Onaylandı" yap → Faz 1'e başla.

## Bilinen sorunlar / dikkat edilecekler
- Discord ses testinin oturum açmadan yapılıp yapılamayacağı belirsiz (v0.1 Faz 5 araştırma adımı).
- WinDivert bazı anti-cheat/antivirüslerle çakışabilir; test makinelerinde dikkat.
- Motor ikilileri ve fontlar indirilirken kullanıcı onayı alınacak.
- WPF'te taşan easing'ler `KeySpline` ile değil `BackEase` ile yapılmalı (DESIGN.md → Hareket).
