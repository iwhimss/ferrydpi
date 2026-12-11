# v0.8.0 — Gelişmiş mod

**Durum:** Uygulanıyor
**Başlangıç:** 2026-12-11
**GDD'den seçilen sistem(ler):** Gelişmiş mod

## Amaç
İleri kullanıcılar strateji parametrelerini elle düzenleyebilir, ham motor komutunu görebilir, kendi stratejilerini ekleyip test edebilir ve paylaşabilir. Normal kullanıcının ekranı değişmez.

## Kapsam
### Yeni özellikler
- [ ] Sürüm bilgisini güncelle (0.8.0).
- [x] Gelişmiş mod anahtarı ve ekranları (faz 1)
- [ ] Özel strateji ekleme, test etme, paylaşma (faz 2)
### Sorunlar
- [ ] v0.7 beta geri bildirimleri
### Stil değişiklikleri
- [ ] Gelişmiş mod ekranlarında mono yoğun düzen (DESIGN.md "mono" stili)

## Fazlar
| # | Faz | Durum | Detay |
|---|-----|-------|-------|
| 1 | Gelişmiş görünüm | Bitti | aşağıda |
| 2 | Özel stratejiler ve sürüm sonu | Bekliyor | aşağıda |

## Faz 1 — Gelişmiş görünüm
- [x] Ayarlar'da "Gelişmiş mod" anahtarı; açılınca Strateji Bulucu'da ek panel belirir.
- [x] Ham komut görünümü: aktif winws/ciadpi argümanları (salt okunur, kopyalanabilir, kişisel yollar maskeli).
- [x] Aktif strateji parametrelerini form olarak düzenleme (protokol bazında); değişiklik "geçici dene" ile uygulanır, testler koşar, kullanıcı onaylarsa kendi stratejisi olarak kaydedilir.
- [x] Bulucu ayrıntıları: her aday için ham test süreleri ve hata kodları.

## Faz 2 — Özel stratejiler ve sürüm sonu
- [ ] Kullanıcı stratejileri `state/user-strategies.json` içinde, aynı şemayla. Bulucuya "kendi stratejilerimi de dene" seçeneği.
- [ ] Güvenlik: argümanlar winws/ByeDPI'ın bilinen parametre beyaz listesine göre doğrulanır; dosya yolu parametreleri yalnızca Ferrydpi'nin kendi klasörlerini gösterebilir.
- [ ] Paylaşma: stratejiyi + son test sonuçlarını + operatörü (ASN) panoya kopyala ya da "Çalışan strateji bildir" issue şablonu aç. Bu, uzak listeye topluluk katkısının yolu olur.
- [ ] İçe aktarma: `.ferrystrategy` dosyası; aynı doğrulamadan geçer.
- [ ] Sürüm sonu: TEST.md, CHANGELOG, sürüm, STATE, GDD, ARCHITECTURE, README; `docs/strategies.md`'ye topluluk katkı süreci.

## Notlar (faz 1)
- Ham komut `ConnectionStatus.Command` ile geliyor (`CommandText.Format`: kullanıcı klasörü `%USERPROFILE%`, uygulama klasörü `%FERRYDPI%`).
- Parametre düzenleyici protokol başına tek metin kutusu (form alanları yerine): seçenekler çok çeşitli, form her motor sürümünde eskirdi. Deneme `TryStrategyAsync` ile aynı izin listesinden geçer, kaydedilmez; kaydetme faz 2'deki kullanıcı stratejileriyle.
- Bulucu ayrıntıları: gelişmiş modda her adayın üzerine gelince test türü, sonuç, süre (ms) ve sebep.

## Açık sorular
- 

## Notlar
- Gelişmiş mod kapalıyken bu ekranların hiçbiri görünmez ve kullanıcı stratejileri bulucuda kullanılmaz.
