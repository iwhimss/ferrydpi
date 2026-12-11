# Faz 2 — Profiller arayüzü ve sürüm sonu

**Sürüm:** v0.5.0
**Durum:** Devam ediyor

## Amaç
Kullanıcı profilleri tek ekrandan yönetir. Kendi alan adı listesini oluşturup paylaşabilir. Ana ekranda tüm açık profillerin durumu görünür.

## Etkilenecek dosyalar
- `src/Ferrydpi.App/Views/ProfilesView`, `ProfileEditorView`
- `src/Ferrydpi.App/Views/HomeView` — çoklu profil kartları
- `src/Ferrydpi.Core/Profiles/ProfileImportExport.cs`
- Tepsi menüsü — profil değiştirme alt menüsü
- Sürüm sonu dosyaları

## Adımlar
- [ ] Profiller sekmesi: kartlar (ad, açık/kapalı anahtarı, strateji, son test sonucu); "Yeni profil" birincil eylemi; boş durumda açıklama ve ilk adım butonu.
- [ ] Profil düzenleyici: ad, alan adı listesi (satır başına bir tane), alan adı doğrulama (IDN/punycode, joker kural `*.ornek.com`, tekrar eden ve geçersiz girdiler satır altında hata olarak), isteğe bağlı CIDR listesi. Kaydetmeden önce özet.
- [ ] İçe/dışa aktarma: `.ferryprofile` (JSON). İçe aktarmada yalnızca veri okunur; argüman ya da komut içeremez, şema dışı alanlar reddedilir.
- [ ] Ana ekran: profil kartları `floatRise`; profil başına mesaj/ses (ya da "erişim") rozeti. Feribot sahnesi genel durumu gösterir: hepsi çalışıyorsa Bağlandı, kısmi ise uyarı rengi.
- [ ] Tepsi menüsü: profil aç/kapa alt menüsü.
- [ ] Silme: `itemRemove` + onay; gömülü profiller silinemez, yalnızca kapatılabilir.
- [ ] Sürüm sonu: TEST.md, CHANGELOG, sürüm, STATE, GDD, ARCHITECTURE, README.

## Kabul kriterleri
- Kullanıcı yeni bir profil oluşturup alan adı ekliyor, strateji buluyor ve açıyor; başka bir bilgisayara dışa aktarıp içe alabiliyor.
- Geçersiz alan adları kaydetmeden önce satır satır gösteriliyor.

## Notlar
- 
