# Faz 1 — Sağlık kontrolü

**Sürüm:** v0.7.0
**Durum:** Bekliyor

## Amaç
Motor çalışırken düzenli, hafif testlerle erişim izlenir. Strateji çalışmamaya başlarsa (ör. operatör değişiklik yaptı) kullanıcıya bildirim gider ve tek tıkla yeniden arama başlar.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/Health/HealthMonitor.cs`, `HealthPolicy.cs`
- `src/Ferrydpi.App/Views/HomeView` — sağlık satırı
- Bildirim ve tepsi entegrasyonu

## Adımlar
- [ ] Varsayılan aralık 10 dakika (ayar: 5 / 10 / 30 dk / kapalı). Test seti hafif: TLS + gateway Hello. Ses testi yalnızca otomatik doğrulanabiliyorsa yapılır.
- [ ] Yanlış alarmı önleme: tek başarısızlıkta 30 sn sonra tekrar; art arda 3 başarısızlıkta "bozuldu" kabul edilir. İnternetin tamamen kesik olduğu durum ayrıca ölçülür (Discord dışı nötr uç: Windows'un kendi bağlantı denetimi `msftconnecttest.com`); internet yoksa strateji suçlanmaz.
- [ ] Ağ değişimi, uyku/uyanma ve oturum kilidi sonrası tek seferlik kontrol.
- [ ] Bozulmada bildirim: "Discord bağlantısı koptu. Yeni strateji aransın mı?" → tek tık ile bulucu. Bulucu önce kayıtlı ikinci en iyi stratejiyi dener.
- [ ] Servis modunda izleme serviste çalışır; UI kapalıysa bildirim tepsi/zamanlanmış görev üzerinden gösterilir, ya da UI sonraki açılışta gösterir.
- [ ] Sağlık geçmişi (son 24 saat) tanı raporuna eklenir.
- [ ] Testler: art arda başarısızlık mantığı, internet yok ayrımı, uyku sonrası tetikleme.

## Kabul kriterleri
- Motor çalışırken strateji bozulduğunda (testte stratejiyi elle bozarak) en geç 2 aralık içinde bildirim geliyor.
- İnternet kesildiğinde "strateji bozuldu" bildirimi gelmiyor.

## Notlar
- 
