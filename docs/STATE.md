# Proje Durumu

> Her oturumun sonunda güncellenir. 30 satırı geçmesin; eski bilgiler CHANGELOG'da ve git geçmişinde durur.
> Bu dosya, yeni açılan bir oturumun "nerede kalmıştık" sorusuna cevap verir.

**Son güncelleme:** 2026-12-11 — claude
**Yayındaki sürüm:** yok (henüz yayın yapılmadı)
**Aktif sürüm:** v0.1.0 → `docs/plans/v0.1.0/plan.md` (Uygulanıyor)
**Aktif faz:** Faz 9 — Paketleme ve sürüm sonu

## Son oturumda yapılanlar
- Faz 1 bitti: çözüm (Core / App / Tests), ayarlar, maskeli log + log halkası, TR/EN yerelleştirme, tek örnek, global hata yakalama, CI.
- Faz 2 bitti: `deps.lock.json` + `build/fetch-deps.ps1` (motor + font, SHA256 sabit), çalışma zamanı bütünlük kontrolü, LICENSE, THIRD_PARTY_NOTICES.
- Faz 3 bitti: ProcessEngine durum makinesi, ZapretEngine, Job Object, WinDivert servis yönetimi, çakışma algılama.
- Faz 4 bitti: Discord profili, 20 stratejilik liste, StrategyCatalog, HostlistWriter, `docs/strategies.md`.
- Faz 5 bitti: prob'lar, StrategyFinder (ASN hafızası, erken çıkış, kısmi sonuç, iptal), ses için kullanıcı onayı.
- Faz 6 bitti: RIPEstat ASN çözümleyici (IP saklanmaz), operatör kataloğu, maskeli tanı zip'i, issue şablonu.
- Faz 7 bitti: WPF arayüzü (Frekans teması, feribot sahnesi, adlandırılmış hareketler, 5 ekran + ilk açılış + diyaloglar), ConnectionController. Debug'da `Ferrydpi.exe --snap <klasör>` tüm ekranları PNG'ye alır.
- Faz 8 bitti: tepsi ikonu (çalışma anında çizilir) ve menüsü, tepsiye küçültme + tek seferlik bildirim, SessionState/StartupRecovery, oturum kapanışında motor durdurma, önemli olay bildirimleri, operatör değişimi bildirimi.

## Yarım kalanlar
- Faz 9.

## Sıradaki adım
- Faz 9: package.ps1, release.yml, TEST.md, CHANGELOG, ARCHITECTURE/GDD/README.

## Bilinen sorunlar / dikkat edilecekler
- Bu makinede Defender zapret arşivini karantinaya alıyor; motorlar yerelde yok. Gerçek motor testi için kullanıcı kendi isteğiyle `artifacts` klasörüne istisna ekleyip `build/fetch-deps.ps1` çalıştırmalı.
- Makinede yalnızca .NET SDK 10 var; projeler net8.0 hedefliyor (global.json rollForward).
- Debug derlemesi yönetici izni istemez (UI geliştirmesi için); motor işlemleri için Release ya da yönetici gerekir.
- Discord ses testinin oturum açmadan yapılıp yapılamayacağı belirsiz (Faz 5 araştırma adımı).
- Metin eklerken `src/Ferrydpi.App/Resources/strings.tsv` düzenlenir, sonra `python tools/gen_resx.py`.
