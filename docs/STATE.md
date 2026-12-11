# Proje Durumu

> Her oturumun sonunda güncellenir. 30 satırı geçmesin; eski bilgiler CHANGELOG'da ve git geçmişinde durur.
> Bu dosya, yeni açılan bir oturumun "nerede kalmıştık" sorusuna cevap verir.

**Son güncelleme:** 2026-12-11 — claude
**Yayındaki sürüm:** yok (v0.1.0–v0.6.0 kullanıcı testi bekliyor; etiket atılmadı)
**Aktif sürüm:** v0.7.0 → `docs/plans/v0.7.0/plan.md`
**Aktif faz:** Faz 2 — Oyun uyumluluk modu (başlanmadı)

## Son oturumda yapılanlar
- v0.3.0–v0.6.0 bitti (Test bekliyor). v0.7.0 faz 1 (sağlık kontrolü: 3 ardışık başarısızlık kuralı, internet yok ayrımı, uyanma/ağ değişimi tetikleyicisi, bildirim + yeniden arama, 24 saatlik geçmiş tanı raporunda) bitti. 188 test geçiyor. Oturum 5 saatlik kullanım limitinin %75'ine yaklaştığı için burada durdu.

## Yarım kalanlar
- v0.1.0 ve v0.2.0 TEST.md maddeleri kullanıcı testinde; motorla ilgili (★) maddeler gerçek engelli bağlantıda ilk kez orada çalışacak.

## Sıradaki adım
- v0.7.0 faz 2: oyun uyumluluk modu (`docs/plans/v0.7.0/faz-02.md`). Açık sorular (Vanguard, varsayılan eylem) için plandaki öneriler: güvenli moda geç.

## Bilinen sorunlar / dikkat edilecekler
- Bu makinede Defender zapret arşivini (`Trojan:Win32/Suschil!rfn`, sezgisel tespit) karantinaya alıyor; kullanıcıya anlatıldı, karar onda; zapret yerelde yok. ByeDPI var (`artifacts/engines/byedpi`). Motorlu paket CI'da (`v*` etiketi) üretilir. Defender ayarlarına dokunulmaz.
- Bu makinede GoodbyeDPI çalışıyor (WinDivert'i o kullanıyor); bulucunun "Engel yok" demesinin nedeni büyük olasılıkla bu. Engel aşma etkisi burada ölçülemez.
- Inno Setup 6 kullanıcı kapsamında kurulu (`%LOCALAPPDATA%\Programs\Inno Setup 6`); `package.ps1` kurulum dosyasını da üretir.
- Strateji listesini düzenledikten sonra `dotnet run --project tools/Ferrydpi.Sign -- sign strategies/strategies.json` şart; test imzayı doğrular. İmza anahtarı `%APPDATA%\Ferrydpi-signing\ed25519.key` (DPAPI) — kullanıcı yedeklemeli.
- Makinede yalnızca .NET SDK 10 var; projeler net8.0 hedefliyor (global.json rollForward).
- Debug derlemesi yönetici izni istemez; `Ferrydpi.exe --snap <klasör>` tüm ekranları ve tepsi ikonlarını PNG'ye alır. Gerçek ByeDPI testi: `FERRYDPI_LIVE=1 dotnet test`.
- Metin eklerken `src/Ferrydpi.App/Resources/strings.tsv`, sonra `python tools/gen_resx.py`. İkon: `tools/icons.txt` + `tools/lucide2xaml.py`.
