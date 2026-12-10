# v0.2.0 — ByeDPI modu ve uzak strateji listesi

**Durum:** Test bekliyor
**Başlangıç:** 2026-12-11
**GDD'den seçilen sistem(ler):** ByeDPI modu, Uzak strateji listesi

## Amaç
zapret çalışmadığında ya da kullanıcı sürücü istemediğinde, sürücüsüz bir "güvenli mod" (ByeDPI) devreye girer. Strateji listesi uygulama sürümünden bağımsız ve imzalı olarak repodan güncellenir. Böylece operatör değişikliklerine yeni sürüm çıkarmadan tepki verilir.

## Kapsam
### Yeni özellikler
- [x] Sürüm bilgisini güncelle (0.2.0).
- [x] ByeDPI motoru + Discord'u yerel SOCKS üzerinden çalıştırma (faz 1)
- [x] Ed25519 imzalı uzak strateji listesi + imza aracı + önbellek ve geri düşüş (faz 2)
- [x] Çift motorlu strateji bulucu, güvenli mod anahtarı, otomatik motor önerisi (faz 3)
### Sorunlar
- [ ] v0.1 beta geri bildirimlerinden gelenler (v0.1 TEST.md "Bulunan sorunlar"). Henüz geri bildirim yok; v0.1 testi bekleniyor.
### Stil değişiklikleri
- [x] Ana ekrana motor/mod göstergesi (zapret / güvenli mod)

## Fazlar
| # | Faz | Durum | Detay |
|---|-----|-------|-------|
| 1 | ByeDPI motoru ve yönlendirme | Bitti | `faz-01.md` |
| 2 | İmzalı uzak strateji listesi | Bitti | `faz-02.md` |
| 3 | Çift motorlu bulucu, güvenli mod, sürüm sonu | Bitti | `faz-03.md` |

## Açık sorular
> 2026-12-11: Kullanıcı açık soruları önerilerle çözmeye onay verdi; aşağıdaki öneriler uygulandı.
- **ByeDPI ile ses:** ByeDPI bir SOCKS proxy. Discord istemcisi sesi (UDP) proxy üzerinden göndermez, bu yüzden güvenli modda büyük olasılıkla yalnızca mesajlar çalışır. Arayüzde "Güvenli modda ses çalışmayabilir" diye açıkça yazmayı öneriyorum. Onay gerekiyor.
- **Discord'u yönlendirme yolu:** Önerim, Ferrydpi'nin Discord'u `--proxy-server=socks5://127.0.0.1:<port>` ile başlatan bir "Discord'u aç" butonu sunması. Sistem genel proxy'sini değiştirmek tüm trafiği etkiler, bu yüzden varsayılan kapalı kalır. Onay gerekiyor.
- **Strateji listesi kaynağı:** `raw.githubusercontent.com` birincil, jsDelivr (`cdn.jsdelivr.net/gh/iwhimss/ferrydpi`) yedek. İkisi de engellenirse gömülü liste kullanılır.

## Notlar
- Özel imza anahtarı repoya ve CI'a girmez; liste yerelde imzalanıp imza dosyasıyla birlikte commit edilir.
