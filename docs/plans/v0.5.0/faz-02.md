# Faz 2 — Profiller arayüzü ve sürüm sonu

**Sürüm:** v0.5.0
**Durum:** Bitti

## Amaç
Kullanıcı profilleri tek ekrandan yönetir. Kendi alan adı listesini oluşturup paylaşabilir. Ana ekranda tüm açık profillerin durumu görünür.

## Etkilenecek dosyalar
- `src/Ferrydpi.App/Views/ProfilesView`, `ProfileEditorView`
- `src/Ferrydpi.App/Views/HomeView` — çoklu profil kartları
- `src/Ferrydpi.Core/Profiles/ProfileImportExport.cs`
- Tepsi menüsü — profil değiştirme alt menüsü
- Sürüm sonu dosyaları

## Adımlar
- [x] Profiller sekmesi: kartlar (ad, açık/kapalı anahtarı, strateji, son test sonucu); "Yeni profil" birincil eylemi; boş durumda açıklama ve ilk adım butonu.
- [x] Profil düzenleyici: ad, alan adı listesi (satır başına bir tane), alan adı doğrulama (IDN/punycode, joker kural `*.ornek.com`, tekrar eden ve geçersiz girdiler satır altında hata olarak), isteğe bağlı CIDR listesi. Kaydetmeden önce özet.
- [x] İçe/dışa aktarma: `.ferryprofile` (JSON). İçe aktarmada yalnızca veri okunur; argüman ya da komut içeremez, şema dışı alanlar reddedilir.
- [x] Ana ekran: profil kartları `floatRise`; profil başına mesaj/ses (ya da "erişim") rozeti. Feribot sahnesi genel durumu gösterir: hepsi çalışıyorsa Bağlandı, kısmi ise uyarı rengi.
- [x] Tepsi menüsü: profil aç/kapa alt menüsü.
- [x] Silme: `itemRemove` + onay; gömülü profiller silinemez, yalnızca kapatılabilir.
- [x] Sürüm sonu: TEST.md, CHANGELOG, sürüm, STATE, GDD, ARCHITECTURE, README.

## Kabul kriterleri
- Kullanıcı yeni bir profil oluşturup alan adı ekliyor, strateji buluyor ve açıyor; başka bir bilgisayara dışa aktarıp içe alabiliyor.
- Geçersiz alan adları kaydetmeden önce satır satır gösteriliyor.

## Notlar
- Profiller sekmesi (Ana ekrandan sonra): kartlar, aç/kapa (ApplyProfilesAsync; stratejisi yoksa hemen arar), profil başına ve 'hepsi için' strateji bulma, çakışma uyarısı. Düzenleyici aynı sayfada (ayrı ProfileEditorView yerine tek görünüm): ad, alan adları, CIDR; satır satır hata ve canlı özet; kaydet düğmesi hatalar bitince açılır. Kullanıcı profilleri data/profiles/custom-*.json; diskten okunurken listeler yeniden doğrulanıp trafik/test ayarları uygulama tarafından yeniden kuruluyor. .ferryprofile yalnızca format, version, name, hosts, ipsets alanlarını kabul ediyor; içe aktarma düzenleyiciyi açıyor (önce kontrol, sonra kaydet). Silme: onay + itemRemove (Motion.ItemRemove eklendi); gömülü profiller silinemez. Ana ekran: diğer açık profiller rozetli kartlarla. Feribot sahnesi kısmi durumda uyarı rengine geçmiyor (rozet yeterli görüldü; gerekirse sonra). Tepsi: profil satırları (aç/kapa). Yeni ikonlar: Layers, Plus, Upload, Pencil (Lucide).
