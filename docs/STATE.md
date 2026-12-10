# Proje Durumu

> Her oturumun sonunda güncellenir. 30 satırı geçmesin; eski bilgiler CHANGELOG'da ve git geçmişinde durur.
> Bu dosya, yeni açılan bir oturumun "nerede kalmıştık" sorusuna cevap verir.

**Son güncelleme:** 2026-12-11 — claude
**Yayındaki sürüm:** yok (v0.1.0 ve v0.2.0 kullanıcı testi bekliyor; etiket atılmadı)
**Aktif sürüm:** v0.3.0 → `docs/plans/v0.3.0/plan.md`
**Aktif faz:** Faz 1 — Değişiklik defteri ve geri alma (yarım)

## Son oturumda yapılanlar
- v0.2.0 tüm fazlar bitti (Test bekliyor): ByeDPI motoru (güvenli mod), çift motorlu bulucu, 3 seçenekli bağlantı modu, "Discord'u aç", güvenli mod önerisi, Ed25519 imzalı uzak strateji listesi + `ferrydpi-sign`. Testler: `docs/plans/v0.2.0/TEST.md`.

## Yarım kalanlar
- v0.1.0 ve v0.2.0 TEST.md maddeleri kullanıcı testinde; motorla ilgili (★) maddeler gerçek engelli bağlantıda ilk kez orada çalışacak.

## Sıradaki adım
- v0.3.0 Faz 1 devam: `Core/Changes/` (ChangeLedger, IChange, DriverChange) yazıldı, testli (6 test), uygulamaya bağlandı (açılışta yarım değişiklik kurtarma + zapret başlayınca sürücü kaydı). Kalan: Ayarlar'da "Sistemde yaptığım değişiklikler" listesi + "Hepsini geri al", CleanDriver sonrası `ledger.Prune()`, plan işaretleri.

## Bilinen sorunlar / dikkat edilecekler
- Bu makinede Defender zapret arşivini karantinaya alıyor; zapret yerelde yok. ByeDPI var (`artifacts/engines/byedpi`). Motorlu paket CI'da (`v*` etiketi) üretilir. Defender ayarlarına dokunulmaz.
- Bu makinede Discord engelli değil: bulucu "Engel yok" der; engel aşma etkisi burada ölçülemez.
- Strateji listesini düzenledikten sonra `dotnet run --project tools/Ferrydpi.Sign -- sign strategies/strategies.json` şart; test imzayı doğrular. İmza anahtarı `%APPDATA%\Ferrydpi-signing\ed25519.key` (DPAPI) — kullanıcı yedeklemeli.
- Makinede yalnızca .NET SDK 10 var; projeler net8.0 hedefliyor (global.json rollForward).
- Debug derlemesi yönetici izni istemez; `Ferrydpi.exe --snap <klasör>` tüm ekranları ve tepsi ikonlarını PNG'ye alır. Gerçek ByeDPI testi: `FERRYDPI_LIVE=1 dotnet test`.
- Metin eklerken `src/Ferrydpi.App/Resources/strings.tsv`, sonra `python tools/gen_resx.py`. İkon: `tools/icons.txt` + `tools/lucide2xaml.py`.
