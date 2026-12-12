# Proje Durumu

> Her oturumun sonunda güncellenir. 30 satırı geçmesin; eski bilgiler CHANGELOG'da ve git geçmişinde durur.
> Bu dosya, yeni açılan bir oturumun "nerede kalmıştık" sorusuna cevap verir.

**Son güncelleme:** 2026-12-12 — claude
**Yayındaki sürüm:** v1.0.1 (2026-12-12, GitHub Releases, kararlı kanal; uygulama içi güncellemeyle dağıtılıyor)
**Aktif sürüm:** v1.0.0 → `docs/plans/v1.0.0/plan.md` (v0.9.0 planı yok)
**Aktif faz:** Faz 3 — Yayın (ajan tarafı bitti; kullanıcı testi ve yayın bekliyor)

## Son oturumda yapılanlar
- v0.3.0–v0.8.0 bitti (Test bekliyor). v1.0.0: kararlı/beta kanalı (imzalı manifestte kanal denetimi), `%ProgramData%` izin sıkılaştırması, https-only bağlantı açma, yüksek karşıtlık, CONTRIBUTING/SECURITY, sürüm belgeleri. 204 test geçiyor. Tüm planlanan ajan işleri bitti.

- Kullanıcının ilk gerçek testinden (2026-12-11) 3 hata düzeltildi (v1.0.0 TEST.md "Bulunan sorunlar"): Vanguard tetikleyicisi, DNS zehirlenmesinde erken durma + Ana ekran yönlendirmesi, DNS değişince aramanın yeniden başlaması; oyun modunda arama ByeDPI ile. 206 test.
- 2026-12-12: servis açılış kilitlenmesi, uygulama simgesi, kurulum sonu 740 hatası. Arkadaş makinesinin tanı raporundan (Superonline): servis kurulumu zaman aşımı (servis kendi kurulum kaydını geri almaya çalışıyordu) ve servisin DNS korumasını geri alması düzeltildi; değişiklik kaydı artık sahip süreci tutuyor ve her işlemde diskten okunuyor. 211 test.

## Yarım kalanlar
- v0.1.0 ve v0.2.0 TEST.md maddeleri kullanıcı testinde; motorla ilgili (★) maddeler gerçek engelli bağlantıda ilk kez orada çalışacak.

## Sıradaki adım
- Kullanıcı: `docs/plans/v*/TEST.md` dosyalarını temiz Windows 10/11'de koş (önce Kritik), bulunan sorunları ilgili TEST.md'ye yaz. Ardından v1.0.0 faz 3 yayın adımları (`docs/RELEASING.md`), GitHub'da özel güvenlik bildirimi ayarı, SignPath başvurusu. Ajan: bulunan sorunları düzeltmek.

## Bilinen sorunlar / dikkat edilecekler
- Defender zapret arşivini (`Trojan:Win32/Suschil!rfn`, sezgisel) işaretliyor; kullanıcı kendi makinesinde bu tespite izin verdi, motorlu paket yerelde derlendi. Defender ayarlarına uygulama/ajan dokunmaz.
- Kullanıcının hattında engel DNS zehirlemesi: DNS koruması (Cloudflare) tek başına yetiyor. Makinede Riot Vanguard kurulu (vgk/vgc/vgtray) ve GoodbyeDPI servisi var (testte durduruluyor).
- `gh` kullanıcı kapsamında kurulu (winget, `%LOCALAPPDATA%\Microsoft\WinGet\Packages\GitHub.cli_*\bin\gh.exe`), `iwhimss` ile giriş yapılmış. Sürüm adımları `docs/RELEASING.md`.
- Inno Setup 6 kullanıcı kapsamında kurulu (`%LOCALAPPDATA%\Programs\Inno Setup 6`); `package.ps1` kurulum dosyasını da üretir.
- Strateji listesini düzenledikten sonra `dotnet run --project tools/Ferrydpi.Sign -- sign strategies/strategies.json` şart; test imzayı doğrular. İmza anahtarı `%APPDATA%\Ferrydpi-signing\ed25519.key` (DPAPI) — kullanıcı yedeklemeli.
- Makinede yalnızca .NET SDK 10 var; projeler net8.0 hedefliyor (global.json rollForward).
- Debug derlemesi yönetici izni istemez; `Ferrydpi.exe --snap <klasör>` tüm ekranları ve tepsi ikonlarını PNG'ye alır. Gerçek ByeDPI testi: `FERRYDPI_LIVE=1 dotnet test`.
- Metin eklerken `src/Ferrydpi.App/Resources/strings.tsv`, sonra `python tools/gen_resx.py`. İkon: `tools/icons.txt` + `tools/lucide2xaml.py`.
