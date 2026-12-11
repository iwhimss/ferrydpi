# Faz 1 — Sağlık kontrolü

**Sürüm:** v0.7.0
**Durum:** Bitti

## Amaç
Motor çalışırken düzenli, hafif testlerle erişim izlenir. Strateji çalışmamaya başlarsa (ör. operatör değişiklik yaptı) kullanıcıya bildirim gider ve tek tıkla yeniden arama başlar.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/Health/HealthMonitor.cs`, `HealthPolicy.cs`
- `src/Ferrydpi.App/Views/HomeView` — sağlık satırı
- Bildirim ve tepsi entegrasyonu

## Adımlar
- [x] Varsayılan aralık 10 dakika (ayar: 5 / 10 / 30 dk / kapalı). Test seti hafif: TLS + gateway Hello. Ses testi yalnızca otomatik doğrulanabiliyorsa yapılır.
- [x] Yanlış alarmı önleme: tek başarısızlıkta 30 sn sonra tekrar; art arda 3 başarısızlıkta "bozuldu" kabul edilir. İnternetin tamamen kesik olduğu durum ayrıca ölçülür (Discord dışı nötr uç: Windows'un kendi bağlantı denetimi `msftconnecttest.com`); internet yoksa strateji suçlanmaz.
- [x] Ağ değişimi, uyku/uyanma ve oturum kilidi sonrası tek seferlik kontrol.
- [x] Bozulmada bildirim: "Discord bağlantısı koptu. Yeni strateji aransın mı?" → tek tık ile bulucu. Bulucu önce kayıtlı ikinci en iyi stratejiyi dener.
- [x] Servis modunda izleme serviste çalışır; UI kapalıysa bildirim tepsi/zamanlanmış görev üzerinden gösterilir, ya da UI sonraki açılışta gösterir.
- [x] Sağlık geçmişi (son 24 saat) tanı raporuna eklenir.
- [x] Testler: art arda başarısızlık mantığı, internet yok ayrımı, uyku sonrası tetikleme.

## Kabul kriterleri
- Motor çalışırken strateji bozulduğunda (testte stratejiyi elle bozarak) en geç 2 aralık içinde bildirim geliyor.
- İnternet kesildiğinde "strateji bozuldu" bildirimi gelmiyor.

## Notlar
- `Health/HealthPolicy.cs` (saf durum makinesi: Healthy / Suspect / Offline / Broken), `Health/HealthMonitor.cs` (döngü, `TriggerSoon`, `HealthHistory`, `InternetCheck`). İzleyici `ConnectionController` içinde; durum Connected olunca başlar, değilse durur. Durum `ConnectionStatus.Health` ile IPC'den de geçer, yani servis modunda izleme serviste çalışır ve arayüz açılınca durumu görür.
- Test seti: mevcut `QuickVerifyAsync` (TLS + gateway). Ses testi yapılmıyor (otomatik doğrulanamıyor).
- İnternet ayrımı: önce `NetworkInterface.GetIsNetworkAvailable`, sonra `http://www.msftconnecttest.com/connecttest.txt`. Kesinti öncesi başarısızlıklar sayılmıyor.
- Tetikleyiciler: ağ adresi değişimi (izleyici kendisi), uyanma ve oturum kilidi açılışı (uygulama, yalnızca motor uygulamadaysa; servis ağ değişimini kendisi görüyor).
- Bozulunca çalışan TCP stratejisi hafızada "başarısız" olarak kaydediliyor; böylece yeni arama önce ikinci en iyi stratejiyi deniyor. Bildirim tıklanınca Strateji bulucu açılıp arama başlıyor. Ana ekranda sağlık satırı ve bozulunca "Yeni strateji bul" paneli.
- Aralık Ayarlar > Bağlantı modu kartında (5 / 10 / 30 dk / Kapalı); kapalıyken msftconnecttest isteği de gitmiyor.
- Tanı raporu: sağlık durumu, son 24 saatin özeti, son bozulma zamanı (ayrıca DNS koruması durumu).
- Kabul kriterleri gerçek ağda denenecek (sahte kontrollerle birim testleri var). 
- Sağlık kontrolü tamam
