# v0.8.0 — Gelişmiş mod

**Durum:** Test bekliyor
**Başlangıç:** 2026-12-11
**GDD'den seçilen sistem(ler):** Gelişmiş mod

## Amaç
İleri kullanıcılar strateji parametrelerini elle düzenleyebilir, ham motor komutunu görebilir, kendi stratejilerini ekleyip test edebilir ve paylaşabilir. Normal kullanıcının ekranı değişmez.

## Kapsam
### Yeni özellikler
- [x] Sürüm bilgisini güncelle (0.8.0).
- [x] Gelişmiş mod anahtarı ve ekranları (faz 1)
- [x] Özel strateji ekleme, test etme, paylaşma (faz 2)
### Sorunlar
- [ ] v0.7 beta geri bildirimleri (henüz yok)
### Stil değişiklikleri
- [x] Gelişmiş mod ekranlarında mono yoğun düzen (DESIGN.md "mono" stili)

## Fazlar
| # | Faz | Durum | Detay |
|---|-----|-------|-------|
| 1 | Gelişmiş görünüm | Bitti | aşağıda |
| 2 | Özel stratejiler ve sürüm sonu | Bitti | aşağıda |

## Faz 1 — Gelişmiş görünüm
- [x] Ayarlar'da "Gelişmiş mod" anahtarı; açılınca Strateji Bulucu'da ek panel belirir.
- [x] Ham komut görünümü: aktif winws/ciadpi argümanları (salt okunur, kopyalanabilir, kişisel yollar maskeli).
- [x] Aktif strateji parametrelerini form olarak düzenleme (protokol bazında); değişiklik "geçici dene" ile uygulanır, testler koşar, kullanıcı onaylarsa kendi stratejisi olarak kaydedilir.
- [x] Bulucu ayrıntıları: her aday için ham test süreleri ve hata kodları.

## Faz 2 — Özel stratejiler ve sürüm sonu
- [x] Kullanıcı stratejileri `state/user-strategies.json` içinde, aynı şemayla. Bulucuya "kendi stratejilerimi de dene" seçeneği.
- [x] Güvenlik: argümanlar winws/ByeDPI'ın bilinen parametre beyaz listesine göre doğrulanır; dosya yolu parametreleri yalnızca Ferrydpi'nin kendi klasörlerini gösterebilir.
- [x] Paylaşma: stratejiyi + son test sonuçlarını + operatörü (ASN) panoya kopyala ya da "Çalışan strateji bildir" issue şablonu aç. Bu, uzak listeye topluluk katkısının yolu olur.
- [x] İçe aktarma: `.ferrystrategy` dosyası; aynı doğrulamadan geçer.
- [x] Sürüm sonu: TEST.md, CHANGELOG, sürüm, STATE, GDD, ARCHITECTURE, README; `docs/strategies.md`'ye topluluk katkı süreci.

## Notlar (faz 1)
- Ham komut `ConnectionStatus.Command` ile geliyor (`CommandText.Format`: kullanıcı klasörü `%USERPROFILE%`, uygulama klasörü `%FERRYDPI%`).
- Parametre düzenleyici protokol başına tek metin kutusu (form alanları yerine): seçenekler çok çeşitli, form her motor sürümünde eskirdi. Deneme `TryStrategyAsync` ile aynı izin listesinden geçer, kaydedilmez; kaydetme faz 2'deki kullanıcı stratejileriyle.
- Bulucu ayrıntıları: gelişmiş modda her adayın üzerine gelince test türü, sonuç, süre (ms) ve sebep.

## Notlar (faz 2)
- Kullanıcı stratejileri `UserStrategyStore` (Core/Strategies); katalog `User` listesiyle her zaman bulur, aramada yalnızca gelişmiş mod + "kendi stratejilerimi de dene" açıkken ve önce dener.
- Yazma işlemleri (kaydet, sil, içe aktar) `IConnection` üzerinden motoru çalıştıran süreçte yapılıyor (servis modunda IPC: `SaveTrial`, `RemoveUserStrategy`, `ImportStrategies`); uygulama sonra dosyayı yeniden okuyor.
- Dosya yolu kuralı tüm winws stratejilerine eklendi: değer sürücü yoluyla başlayamaz. Değerde `\` ve `/` zaten yasaktı; çıplak dosya adı motor klasörüne çözülür.
- Paylaşma panoya kopyalıyor ve şablonu parametresiz açıyor: URL'ye veri konmuyor.
- Faz 1'deki bir hata düzeltildi: ham komut kutusundaki iç içe yerelleştirme bağlaması Strateji bulucu sayfasını açılırken çökertiyordu (görüntü testi yakaladı).

## Açık sorular
- 

## Notlar
- Gelişmiş mod kapalıyken bu ekranların hiçbiri görünmez ve kullanıcı stratejileri bulucuda kullanılmaz.
