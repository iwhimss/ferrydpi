# Faz 8 — Sistem tepsisi ve yaşam döngüsü

**Sürüm:** v0.1.0
**Durum:** Bitti

## Amaç
Ferrydpi pencere kapalıyken tepside yaşar: durum ikonu, hızlı aç/kapa. Uygulama çökse, elektrik gitse ya da yarıda kapansa bile bir sonraki açılışta sistemi temiz bir hale getirir.

## Etkilenecek dosyalar
- `src/Ferrydpi.App/Tray/TrayIconService.cs`, `Tray/Icons/` (3 hal × açık/koyu görev çubuğu)
- `src/Ferrydpi.Core/Lifecycle/SessionState.cs`, `StartupRecovery.cs`
- `src/Ferrydpi.App/App.xaml.cs`

## Adımlar
- [x] Tepsi ikonu (H.NotifyIcon.Wpf): Çalışıyor / Durdu / Hata halleri, feribot silüetinden türetilmiş. Görev çubuğu temasına göre açık/koyu varyant. İpucu metni: "Ferrydpi — Bağlandı (Discord)".
- [x] Sol tık pencereyi açar. Sağ tık menüsü: Başlat/Durdur, Pencereyi aç, Strateji ara, Çıkış.
- [x] Kapatma davranışı (ayar): Tepsiye küçült (varsayılan, ilk seferde bir kez bildirim) / Çık.
- [x] Çıkış: motor durdurulur, Job Object kapanır, durum dosyası "temiz kapanış" olarak işaretlenir.
- [x] `SessionState`: `state/session.json` → motor çalışıyor mu, PID, başlangıç zamanı, temiz kapanış bayrağı.
- [x] `StartupRecovery`: açılışta temiz kapanış bayrağı yoksa yetim `winws.exe` (bizim yolumuzdan çalışan) aranıp kapatılır. WinDivert servisi açık ama kullanan süreç yoksa kullanıcıya bilgi verilir; "Sürücüyü temizle" önerilir.
- [x] Windows oturumu kapanırken ya da kapanırken (`SessionEnding`) motor düzgün durdurulur.
- [x] Ağ değişimi (Wi-Fi değişti, kablo takıldı): ASN yenilenir. Operatör değiştiyse ve kayıtlı strateji o operatöre ait değilse kullanıcıya bildirim gösterilir.
- [x] Bildirimler (Windows toast): yalnızca önemli olaylarda (bağlantı koptu, strateji bozuldu, hata). Ayardan kapatılabilir.

## Kabul kriterleri
- Pencere kapatılınca uygulama tepside kalıyor; menüden Durdur/Başlat çalışıyor.
- Görev Yöneticisi'nden Ferrydpi öldürülüp yeniden açıldığında arkada winws kalmıyor ve kullanıcı bilgilendiriliyor.
- Çıkış sonrası hiçbir Ferrydpi ya da winws süreci kalmıyor.

## Notlar
- Windows açılışında otomatik başlama v0.3'te (servis ya da zamanlanmış görev ile) gelecek.
- Tepsi ikonu çalışma anında Lucide gemi silüeti + durum noktasıyla çizilir (ek görsel dosyası yok). H.NotifyIcon.Wpf 2.3.2 (2.4.x net8 hedeflemiyor). Kapatınca tepsiye küçülme, oturum dosyası ve çökme tespiti elle denendi (WM_CLOSE sonrası süreç yaşıyor; zorla kapatma sonrası 'unclean=True' loglandı; normal çıkışta cleanExit=true). Bildirimler pencere öndeyken gösterilmez. Gerçek winws yetim süreci ve sürücü kurtarma TEST.md'de motorlu ortamda doğrulanacak.
