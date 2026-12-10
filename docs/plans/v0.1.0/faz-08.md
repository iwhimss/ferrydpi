# Faz 8 — Sistem tepsisi ve yaşam döngüsü

**Sürüm:** v0.1.0
**Durum:** Devam ediyor

## Amaç
Ferrydpi pencere kapalıyken tepside yaşar: durum ikonu, hızlı aç/kapa. Uygulama çökse, elektrik gitse ya da yarıda kapansa bile bir sonraki açılışta sistemi temiz bir hale getirir.

## Etkilenecek dosyalar
- `src/Ferrydpi.App/Tray/TrayIconService.cs`, `Tray/Icons/` (3 hal × açık/koyu görev çubuğu)
- `src/Ferrydpi.Core/Lifecycle/SessionState.cs`, `StartupRecovery.cs`
- `src/Ferrydpi.App/App.xaml.cs`

## Adımlar
- [ ] Tepsi ikonu (H.NotifyIcon.Wpf): Çalışıyor / Durdu / Hata halleri, feribot silüetinden türetilmiş. Görev çubuğu temasına göre açık/koyu varyant. İpucu metni: "Ferrydpi — Bağlandı (Discord)".
- [ ] Sol tık pencereyi açar. Sağ tık menüsü: Başlat/Durdur, Pencereyi aç, Strateji ara, Çıkış.
- [ ] Kapatma davranışı (ayar): Tepsiye küçült (varsayılan, ilk seferde bir kez bildirim) / Çık.
- [ ] Çıkış: motor durdurulur, Job Object kapanır, durum dosyası "temiz kapanış" olarak işaretlenir.
- [ ] `SessionState`: `state/session.json` → motor çalışıyor mu, PID, başlangıç zamanı, temiz kapanış bayrağı.
- [ ] `StartupRecovery`: açılışta temiz kapanış bayrağı yoksa yetim `winws.exe` (bizim yolumuzdan çalışan) aranıp kapatılır. WinDivert servisi açık ama kullanan süreç yoksa kullanıcıya bilgi verilir; "Sürücüyü temizle" önerilir.
- [ ] Windows oturumu kapanırken ya da kapanırken (`SessionEnding`) motor düzgün durdurulur.
- [ ] Ağ değişimi (Wi-Fi değişti, kablo takıldı): ASN yenilenir. Operatör değiştiyse ve kayıtlı strateji o operatöre ait değilse kullanıcıya bildirim gösterilir.
- [ ] Bildirimler (Windows toast): yalnızca önemli olaylarda (bağlantı koptu, strateji bozuldu, hata). Ayardan kapatılabilir.

## Kabul kriterleri
- Pencere kapatılınca uygulama tepside kalıyor; menüden Durdur/Başlat çalışıyor.
- Görev Yöneticisi'nden Ferrydpi öldürülüp yeniden açıldığında arkada winws kalmıyor ve kullanıcı bilgilendiriliyor.
- Çıkış sonrası hiçbir Ferrydpi ya da winws süreci kalmıyor.

## Notlar
- Windows açılışında otomatik başlama v0.3'te (servis ya da zamanlanmış görev ile) gelecek.
