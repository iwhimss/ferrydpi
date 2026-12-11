# v0.3.0 — Kurulum, tam kaldırma ve servis

**Durum:** Test bekliyor
**Başlangıç:** 2026-12-11
**GDD'den seçilen sistem(ler):** Tam kaldırma + geri dönüş, Servis olarak kurulum, Sistem geri yükleme noktası

## Amaç
Ferrydpi'nin sistemde yaptığı her değişiklik kayıt altına alınır ve geri alınabilir. Normal bir Windows kurulum dosyası (Başlat menüsü, Program Ekle/Kaldır kaydı) gelir. İsteyen kullanıcı için Windows açılışında otomatik başlayan bir servis eklenir. Yarım kalmış kurulumlar için "Onar / temizle" aracı da var.

## Kapsam
### Yeni özellikler
- [x] Sürüm bilgisini güncelle (0.3.0).
- [x] Değişiklik defteri: sistemde yapılan her değişikliğin kaydı ve geri alma (faz 1)
- [x] Windows servisi + UI ile güvenli IPC + açılışta otomatik başlatma (faz 2)
- [x] Inno Setup kurulum, kaldırıcı, Onar / temizle, isteğe bağlı geri yükleme noktası (faz 3)
### Sorunlar
- [ ] v0.2 beta geri bildirimleri (henüz yok)
### Stil değişiklikleri
- [ ] —

## Fazlar
| # | Faz | Durum | Detay |
|---|-----|-------|-------|
| 1 | Değişiklik defteri ve geri alma | Bitti | `faz-01.md` |
| 2 | Windows servisi ve IPC | Bitti | `faz-02.md` |
| 3 | Kurulum, kaldırıcı, onarım, sürüm sonu | Bitti | `faz-03.md` |

## Açık sorular
> 2026-12-11: Kullanıcı açık soruları önerilerle çözmeye onay verdi: servis kuruluyken manifest `asInvoker` olacak (gerekince yönetici olarak yeniden başlatma), servis istemeyene zamanlanmış görev seçeneği de sunulacak.
- **Servis varken UI'ın yönetici izni:** Servis kuruluysa motor işlerini servis yapar. Bu durumda UI yönetici izni olmadan da açılabilir; her açılıştaki UAC onayı kalkar. Önerim: manifest `asInvoker` olsun, servis yokken yönetici gerektiren işlemlerde UI kendini yönetici olarak yeniden başlatsın. Bu, ilk karardaki "uygulama yönetici izniyle çalışır" maddesini değiştirir. Onay gerekiyor.
- **Servis yerine zamanlanmış görev:** Servis istemeyen kullanıcı için "oturum açılınca başlat" (Görev Zamanlayıcı, en yüksek ayrıcalık) seçeneği de olsun mu? Önerim: evet.

## Notlar
- Taşınabilir zip dağıtımı devam eder. Taşınabilir modda servis kurulamaz; yalnızca zamanlanmış görev seçeneği sunulur.
