# Faz 1 — Değişiklik defteri ve geri alma

**Sürüm:** v0.3.0
**Durum:** Bekliyor

## Amaç
Ferrydpi sistemde bir şey değiştirmeden (servis, sürücü, proxy, kısayol, zamanlanmış görev; v0.6'da DNS) önce eski hali bir deftere yazar. Kaldırıcı ve "Onar / temizle" bu defteri tersten oynatarak sistemi ilk haline getirir.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/Changes/ChangeLedger.cs`, `IChange.cs`, `Changes/*.cs` (ServiceInstalled, DriverLoaded, ShortcutCreated, ScheduledTaskCreated, ProxySet, DnsChanged...)
- `state/ledger.json`
- `tests/Ferrydpi.Core.Tests/Changes/`

## Adımlar
- [ ] `IChange`: `Kind`, `Apply()`, `Revert()`, `Describe()` (kullanıcıya gösterilecek metin), `Verify()` (hâlâ geçerli mi).
- [ ] Defter yazımı iki aşamalı: önce "niyet" kaydı yazılır, değişiklik uygulanır, sonra "tamamlandı" işaretlenir. Yarıda kesilen işlem, açılışta niyet kaydından tespit edilip geri alınır.
- [ ] Defter atomik yazılır; bozulursa `ledger.json.bak`'tan okunur.
- [ ] Mevcut işlemler deftere bağlanır: WinDivert sürücü yüklemesi (winws bunu kendisi yapar; biz "sürücü yüklenmiş olabilir" kaydı tutarız), Discord kısayolu, ByeDPI için sistem proxy'si (kullanılırsa).
- [ ] `RevertAll()`: son kayıttan ilk kayda doğru geri alır. Bir adım başarısız olursa devam eder, sonunda başarısız adımların listesini verir.
- [ ] Ayarlar'a "Sistemde yaptığım değişiklikler" listesi (okunabilir açıklamalarla).
- [ ] Testler: yarıda kesilme senaryosu, ters sıra, başarısız adımın atlanması.

## Kabul kriterleri
- Her değişiklik türü uygula → geri al döngüsünden sonra sistemi ilk haline getiriyor (VM'de kayıt defteri ve servis listesi karşılaştırması).
- İşlem ortasında süreç öldürüldüğünde bir sonraki açılışta yarım değişiklik geri alınıyor.

## Notlar
- 
