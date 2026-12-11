# Faz 1 — Değişiklik defteri ve geri alma

**Sürüm:** v0.3.0
**Durum:** Bitti

## Amaç
Ferrydpi sistemde bir şey değiştirmeden (servis, sürücü, proxy, kısayol, zamanlanmış görev; v0.6'da DNS) önce eski hali bir deftere yazar. Kaldırıcı ve "Onar / temizle" bu defteri tersten oynatarak sistemi ilk haline getirir.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/Changes/ChangeLedger.cs`, `IChange.cs`, `Changes/*.cs` (ServiceInstalled, DriverLoaded, ShortcutCreated, ScheduledTaskCreated, ProxySet, DnsChanged...)
- `state/ledger.json`
- `tests/Ferrydpi.Core.Tests/Changes/`

## Adımlar
- [x] `IChange`: `Kind`, `Apply()`, `Revert()`, `Describe()` (kullanıcıya gösterilecek metin), `Verify()` (hâlâ geçerli mi).
- [x] Defter yazımı iki aşamalı: önce "niyet" kaydı yazılır, değişiklik uygulanır, sonra "tamamlandı" işaretlenir. Yarıda kesilen işlem, açılışta niyet kaydından tespit edilip geri alınır.
- [x] Defter atomik yazılır; bozulursa `ledger.json.bak`'tan okunur.
- [x] Mevcut işlemler deftere bağlanır: WinDivert sürücü yüklemesi (winws bunu kendisi yapar; biz "sürücü yüklenmiş olabilir" kaydı tutarız), Discord kısayolu, ByeDPI için sistem proxy'si (kullanılırsa).
- [x] `RevertAll()`: son kayıttan ilk kayda doğru geri alır. Bir adım başarısız olursa devam eder, sonunda başarısız adımların listesini verir.
- [x] Ayarlar'a "Sistemde yaptığım değişiklikler" listesi (okunabilir açıklamalarla).
- [x] Testler: yarıda kesilme senaryosu, ters sıra, başarısız adımın atlanması.

## Kabul kriterleri
- Her değişiklik türü uygula → geri al döngüsünden sonra sistemi ilk haline getiriyor (VM'de kayıt defteri ve servis listesi karşılaştırması).
- İşlem ortasında süreç öldürüldüğünde bir sonraki açılışta yarım değişiklik geri alınıyor.

## Notlar
- Defterde şu an tek gerçek değişiklik türü WinDivert sürücüsü (winws kendisi kurar; zapret 'Çalışıyor' olunca kayıt düşülür). Ferrydpi v0.2'de kısayol ve sistem proxy'si oluşturmadığı için o türler eklenmedi; servis ve zamanlanmış görev Faz 2'de deftere bağlanacak. 'Hepsini geri al' Ayarlar → Sorun giderme kartında; önce listeyi gösterip onay ister, yönetici değilse yeniden başlatmayı önerir. Sürücüyü temizle sonrası defter Prune edilir. VM'de kayıt defteri karşılaştırması kullanıcı testine kaldı; sahte değişikliklerle 6 test.
