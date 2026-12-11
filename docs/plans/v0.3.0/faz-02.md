# Faz 2 — Windows servisi ve IPC

**Sürüm:** v0.3.0
**Durum:** Bitti

## Amaç
İsteğe bağlı `FerrydpiService`, Windows açılışında seçili stratejiyle motoru başlatır. UI açıkken servisi yönetir. Servis kurulu değilse uygulama v0.2'deki gibi kendi içinde çalışır.

## Etkilenecek dosyalar
- `src/Ferrydpi.Service/` — Worker Service (`Microsoft.Extensions.Hosting.WindowsServices`), Core'u barındırır
- `src/Ferrydpi.Core/Ipc/` — sözleşme (komutlar, durum olayları), `NamedPipeServer`, `NamedPipeClient`
- `src/Ferrydpi.App/Services/EngineHostSelector.cs` — "yerel motor" ya da "servis üzerinden" seçimi

## Adımlar
- [x] IPC sözleşmesi: `GetStatus`, `Start(profil)`, `Stop`, `RunFinder`, `CancelFinder`, `SubscribeEvents` (durum, ilerleme, log). Mesajlar sürümlenmiş JSON.
- [x] Named pipe güvenliği: ACL yalnızca SYSTEM, Administrators ve etkileşimli kullanıcılar. İstemci süreç yolu doğrulanır (Ferrydpi kurulum klasöründen mi). Komutlar beyaz listededir; servis dışarıdan argüman, yol ya da komut satırı kabul etmez.
- [x] Servis kurulumu UI'dan yapılır, açık onayla, `ChangeLedger` üzerinden. Başlangıç türü Otomatik (Gecikmeli). Hata kurtarma: 1. ve 2. hatada yeniden başlat.
- [x] Servis yalnızca kurulu sürümde var; ikili dosyaları `Program Files` altından çalışır (yazma izni yalnızca yöneticilerde).
- [x] Zamanlanmış görev seçeneği (servis yerine ya da taşınabilir mod için): oturum açılınca, en yüksek ayrıcalıkla, Ferrydpi'yi tepside başlatır.
- [x] UI `EngineHostSelector`: servis varsa ve çalışıyorsa her şey IPC ile yapılır; yoksa yerel motor. Arayüz kodu bu farkı bilmez.
- [x] Servis ve UI aynı anda motor başlatmaya çalışırsa çakışma olmaması için tek sahiplik kuralı: servis kuruluysa motoru yalnızca servis başlatır.
- [x] Testler: IPC sözleşmesi serileştirme, yetkisiz istemci reddi, servis yokken yerel moda düşüş.

## Kabul kriterleri
- Servis kurulu ve "açılışta başlat" seçiliyken yeniden başlatma sonrası, kullanıcı oturum açtığında Discord açık oluyor.
- UI kapalıyken servis çalışmaya devam ediyor; UI açılınca durumu doğru gösteriyor.
- Yönetici olmayan başka bir yerel kullanıcı pipe'a bağlanıp motoru durduramıyor.

## Notlar
- Arayüz artık IConnection üzerinden konuşuyor (yerel ConnectionController ya da servise giden RemoteConnection); host seçimi açılışta EngineHostSelector ile. Pipe ACL'si yalnızca SYSTEM + Administrators (UI zaten yönetici olarak çalıştığı için 'etkileşimli kullanıcılar' eklenmedi; yönetici olmayan istemcinin reddi gerçek pipe'ta doğrulandı). İki uç da karşı tarafın kurulum klasöründeki kendi ikilimiz olduğunu süreç yolundan doğruluyor (sahte pipe sunucusuna karşı da). Ayarlar dosyası iki süreç arasında makine genelinde kilitle okunup yazılıyor ve dışarıdan değişince yeniden yükleniyor. Servis kurulu ama ulaşılamıyorsa UI 'Ferrydpi'yi yeniden aç' hatası gösteriyor. Manifest şimdilik requireAdministrator kaldı: asInvoker, kurulumun ProgramData klasörüne izin vermesini gerektiriyor, Faz 3'te kurulumla birlikte yapılacak. Servis logları ayrı dosyada (ferrydpi-service-*.log); Loglar ekranı şimdilik yalnızca uygulamanın loglarını canlı gösteriyor (tanı raporu ikisini de içeriyor). Kabul kriterleri (yeniden başlatma, oturum açmadan bağlantı) gerçek kurulumla kullanıcı testine kaldı.
