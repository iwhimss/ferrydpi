# Faz 1 — ByeDPI motoru ve yönlendirme

**Sürüm:** v0.2.0
**Durum:** Bekliyor

## Amaç
ByeDPI (`ciadpi.exe`) yerel bir SOCKS5 proxy olarak sürücüsüz çalışır. Discord bu proxy üzerinden açılır; sistemin geri kalanına dokunulmaz.

## Etkilenecek dosyalar
- `engines.lock.json` — ByeDPI girdisi
- `src/Ferrydpi.Core/Engines/ByeDpi/ByeDpiEngine.cs`, `ByeDpiArgumentBuilder.cs`
- `src/Ferrydpi.Core/Apps/DiscordLauncher.cs`
- `src/Ferrydpi.Core/Probes/` — prob'lara SOCKS üzerinden çalışma seçeneği
- `THIRD_PARTY_NOTICES.md`

## Adımlar
- [ ] ByeDPI'ın Windows release'ini kilit dosyasına ekle, lisansını doğrula (MIT), bildirimleri güncelle.
- [ ] `ByeDpiEngine : IEngine`: boş bir yerel port seçer (varsayılan 1080; doluysa rastgele), yalnızca `127.0.0.1`'e bağlanır. Job Object, log akışı ve hata eşlemesi zapret'teki gibi.
- [ ] ByeDPI stratejileri aynı şemada (`engine: "byedpi"`): split, disorder, fake, oob varyantları. Şemada protokol `tcp-tls` olarak işaretlenir; UDP yok.
- [ ] Prob'lar SOCKS5 üzerinden çalışabilir hale gelir (`SocketsHttpHandler.Proxy` + WebSocket için proxy). Böylece bulucu ByeDPI stratejilerini de ölçer.
- [ ] `DiscordLauncher`: Discord kurulum yolunu bulur (`%LocalAppData%\Discord\Update.exe`, PTB ve Canary dahil). Çalışan Discord'u kapatmak için kullanıcıdan onay ister ve Discord'u proxy argümanıyla yeniden başlatır. Masaüstüne "Discord (Ferrydpi)" kısayolu oluşturmak isteğe bağlıdır.
- [ ] Tarayıcıdan Discord kullananlar için ayarlar ekranında yerel proxy adresi ve kopyalama butonu.
- [ ] Testler: argüman üretimi, port seçimi, Discord yolu bulma (sahte dosya sistemiyle).

## Kabul kriterleri
- zapret ve WinDivert hiç yüklenmeden, güvenli modda Discord mesajları açılıyor.
- Güvenli mod kapatıldığında arkada `ciadpi.exe` kalmıyor ve dinlenen port kapanıyor.

## Notlar
- 
