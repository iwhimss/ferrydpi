# Proje Durumu

> Her oturumun sonunda güncellenir. 30 satırı geçmesin; eski bilgiler CHANGELOG'da ve git geçmişinde durur.
> Bu dosya, yeni açılan bir oturumun "nerede kalmıştık" sorusuna cevap verir.

**Son güncelleme:** 2026-12-11 — claude
**Yayındaki sürüm:** yok (v0.1.0–v0.4.0 kullanıcı testi bekliyor; etiket atılmadı)
**Aktif sürüm:** v0.5.0 → `docs/plans/v0.5.0/plan.md`
**Aktif faz:** Faz 2 — Profiller arayüzü ve sürüm sonu

## Son oturumda yapılanlar
- v0.3.0 ve v0.4.0 bitti (Test bekliyor). v0.4.0: imzalı release hattı (`docs/RELEASING.md`), `Core/Updates/` (denetim, indirme, uygulama), `Ferrydpi.Updater`, Hakkında → Güncellemeler. Testler: `docs/plans/v0.4.0/TEST.md` (gerçek yükseltme için yayınlanmış iki imzalı sürüm gerekir).

## Yarım kalanlar
- v0.1.0 ve v0.2.0 TEST.md maddeleri kullanıcı testinde; motorla ilgili (★) maddeler gerçek engelli bağlantıda ilk kez orada çalışacak.

## Sıradaki adım
- v0.5.0 Faz 2: Profiller ekranı (aç/kapa → `IConnection.ApplyProfilesAsync`, profil başına ara → `SearchProfileAsync`, "Hepsini ara"), çakışma uyarısı (`ConnectionController.ProfileConflicts`), özel liste düzenleyici + içe/dışa aktarma, ana ekranda profil kartları (`ConnectionStatus.ActiveProfiles`); sürüm sonu. Faz 1 bitti (Core çoklu profil, Roblox, ASN|profil hafızası).

## Bilinen sorunlar / dikkat edilecekler
- Bu makinede Defender zapret arşivini (`Trojan:Win32/Suschil!rfn`, sezgisel tespit) karantinaya alıyor; kullanıcıya anlatıldı, karar onda; zapret yerelde yok. ByeDPI var (`artifacts/engines/byedpi`). Motorlu paket CI'da (`v*` etiketi) üretilir. Defender ayarlarına dokunulmaz.
- Bu makinede GoodbyeDPI çalışıyor (WinDivert'i o kullanıyor); bulucunun "Engel yok" demesinin nedeni büyük olasılıkla bu. Engel aşma etkisi burada ölçülemez.
- Inno Setup 6 kullanıcı kapsamında kurulu (`%LOCALAPPDATA%\Programs\Inno Setup 6`); `package.ps1` kurulum dosyasını da üretir.
- Strateji listesini düzenledikten sonra `dotnet run --project tools/Ferrydpi.Sign -- sign strategies/strategies.json` şart; test imzayı doğrular. İmza anahtarı `%APPDATA%\Ferrydpi-signing\ed25519.key` (DPAPI) — kullanıcı yedeklemeli.
- Makinede yalnızca .NET SDK 10 var; projeler net8.0 hedefliyor (global.json rollForward).
- Debug derlemesi yönetici izni istemez; `Ferrydpi.exe --snap <klasör>` tüm ekranları ve tepsi ikonlarını PNG'ye alır. Gerçek ByeDPI testi: `FERRYDPI_LIVE=1 dotnet test`.
- Metin eklerken `src/Ferrydpi.App/Resources/strings.tsv`, sonra `python tools/gen_resx.py`. İkon: `tools/icons.txt` + `tools/lucide2xaml.py`.
