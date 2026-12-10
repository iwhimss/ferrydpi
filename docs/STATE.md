# Proje Durumu

> Her oturumun sonunda güncellenir. 30 satırı geçmesin; eski bilgiler CHANGELOG'da ve git geçmişinde durur.
> Bu dosya, yeni açılan bir oturumun "nerede kalmıştık" sorusuna cevap verir.

**Son güncelleme:** 2026-12-11 — claude
**Yayındaki sürüm:** yok (v0.1.0 kullanıcı testi bekliyor; etiket atılmadı)
**Aktif sürüm:** v0.2.0 → `docs/plans/v0.2.0/plan.md` (Uygulanıyor)
**Aktif faz:** Faz 1 — ByeDPI motoru ve yönlendirme

## Son oturumda yapılanlar
- v0.1.0 tüm fazlar bitti (Test bekliyor): zapret motoru, strateji bulucu, WPF arayüzü, tepsi + yaşam döngüsü, operatör algılama, tanı raporu, taşınabilir paket (`build/package.ps1`), taslak release iş akışı. Testler: `docs/plans/v0.1.0/TEST.md`.

## Yarım kalanlar
- v0.1.0 TEST.md maddeleri kullanıcı testinde; motorla ilgili (★) maddeler gerçek winws ile ilk kez orada çalışacak.

## Sıradaki adım
- v0.2.0 Faz 1: ByeDPI motoru.

## Bilinen sorunlar / dikkat edilecekler
- Bu makinede Defender zapret arşivini karantinaya alıyor; motorlar yerelde yok (`fetch-deps.ps1 -SkipEngines`). Motorlu paket CI'da (`v*` etiketi) üretilir. Defender ayarlarına dokunulmaz.
- Makinede yalnızca .NET SDK 10 var; projeler net8.0 hedefliyor (global.json rollForward).
- Debug derlemesi yönetici izni istemez; `Ferrydpi.exe --snap <klasör>` tüm ekranları ve tepsi ikonlarını PNG'ye alır.
- Discord sesi oturum açmadan test edilemiyor; kullanıcı onayı akışı kullanılıyor.
- Metin eklerken `src/Ferrydpi.App/Resources/strings.tsv` düzenlenir, sonra `python tools/gen_resx.py`. İkon eklerken `tools/icons.txt` + `tools/lucide2xaml.py`.
