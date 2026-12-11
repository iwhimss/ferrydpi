# Faz 2 — Windows servisi ve IPC

**Sürüm:** v0.3.0
**Durum:** Devam ediyor

## Amaç
İsteğe bağlı `FerrydpiService`, Windows açılışında seçili stratejiyle motoru başlatır. UI açıkken servisi yönetir. Servis kurulu değilse uygulama v0.2'deki gibi kendi içinde çalışır.

## Etkilenecek dosyalar
- `src/Ferrydpi.Service/` — Worker Service (`Microsoft.Extensions.Hosting.WindowsServices`), Core'u barındırır
- `src/Ferrydpi.Core/Ipc/` — sözleşme (komutlar, durum olayları), `NamedPipeServer`, `NamedPipeClient`
- `src/Ferrydpi.App/Services/EngineHostSelector.cs` — "yerel motor" ya da "servis üzerinden" seçimi

## Adımlar
- [ ] IPC sözleşmesi: `GetStatus`, `Start(profil)`, `Stop`, `RunFinder`, `CancelFinder`, `SubscribeEvents` (durum, ilerleme, log). Mesajlar sürümlenmiş JSON.
- [ ] Named pipe güvenliği: ACL yalnızca SYSTEM, Administrators ve etkileşimli kullanıcılar. İstemci süreç yolu doğrulanır (Ferrydpi kurulum klasöründen mi). Komutlar beyaz listededir; servis dışarıdan argüman, yol ya da komut satırı kabul etmez.
- [ ] Servis kurulumu UI'dan yapılır, açık onayla, `ChangeLedger` üzerinden. Başlangıç türü Otomatik (Gecikmeli). Hata kurtarma: 1. ve 2. hatada yeniden başlat.
- [ ] Servis yalnızca kurulu sürümde var; ikili dosyaları `Program Files` altından çalışır (yazma izni yalnızca yöneticilerde).
- [ ] Zamanlanmış görev seçeneği (servis yerine ya da taşınabilir mod için): oturum açılınca, en yüksek ayrıcalıkla, Ferrydpi'yi tepside başlatır.
- [ ] UI `EngineHostSelector`: servis varsa ve çalışıyorsa her şey IPC ile yapılır; yoksa yerel motor. Arayüz kodu bu farkı bilmez.
- [ ] Servis ve UI aynı anda motor başlatmaya çalışırsa çakışma olmaması için tek sahiplik kuralı: servis kuruluysa motoru yalnızca servis başlatır.
- [ ] Testler: IPC sözleşmesi serileştirme, yetkisiz istemci reddi, servis yokken yerel moda düşüş.

## Kabul kriterleri
- Servis kurulu ve "açılışta başlat" seçiliyken yeniden başlatma sonrası, kullanıcı oturum açtığında Discord açık oluyor.
- UI kapalıyken servis çalışmaya devam ediyor; UI açılınca durumu doğru gösteriyor.
- Yönetici olmayan başka bir yerel kullanıcı pipe'a bağlanıp motoru durduramıyor.

## Notlar
- 
