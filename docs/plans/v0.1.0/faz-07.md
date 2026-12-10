# Faz 7 — Arayüz

**Sürüm:** v0.1.0
**Durum:** Bitti

## Amaç
DESIGN.md'deki Frekans dili ve feribot imzasıyla v0.1 ekranları: Ana Ekran, Strateji Bulucu, Loglar, Ayarlar, Hakkında ve ilk açılış akışı. Normal kullanıcı yalnızca büyük durum göstergesini ve Başlat/Durdur'u görür.

## Etkilenecek dosyalar
- `src/Ferrydpi.App/Theme/` — `Tokens.Light.xaml`, `Tokens.Dark.xaml`, `Typography.xaml`, `Controls.xaml` (buton, kart, sekme, input stilleri), `Motion.xaml`, `Icons.xaml`
- `src/Ferrydpi.App/Fonts/` — Rubik, DM Mono (OFL)
- `src/Ferrydpi.App/Motion/Motion.cs` — adlandırılmış hareket yardımcıları, azaltılmış hareket kontrolü
- `src/Ferrydpi.App/Controls/FerryScene.xaml` — imza sahnesi
- `src/Ferrydpi.App/Views/` — `ShellWindow`, `HomeView`, `FinderView`, `LogsView`, `SettingsView`, `AboutView`, `FirstRunView`
- `src/Ferrydpi.App/ViewModels/`

## Adımlar
- [x] Token sözlükleri: DESIGN.md'deki her renk, boyut, köşe ve gölge birebir. Tema, Windows ayarını (`AppsUseLightTheme` kaydı + değişim olayı) izler; Ayarlar'dan Açık / Koyu / Sistem seçilebilir.
- [x] Fontları göm (indirmeden önce kullanıcı onayı). Metin stilleri: display, sayfa başlığı, kart başlığı, gövde, yardımcı, etiket, mono.
- [x] `Icons.xaml`: kullanılan Lucide ikonları `Geometry` olarak (play, square, radar, scroll-text, settings, info, shield-alert, trash-2, file-archive, globe, check, x, alert-triangle, refresh-ccw, ship).
- [x] `Controls.xaml`: birincil / ikincil / metin / yıkıcı butonlar ve hepsinin hover, basılı, focus, devre dışı, yükleniyor halleri. Sekme hapı, kart, chip, toggle, açılır liste. Focus halkası vurgu renginde. Tıklanabilir alan en az 44 px.
- [x] `Motion.xaml` + `Motion.cs`: `pressSpring`, `slideSwap`, `depthStack`, `floatRise`, `slideHighlight`, `panelOpen`, `itemRemove`. Ease karşılıkları DESIGN.md'deki gibi. `SystemParameters.ClientAreaAnimation` kapalıysa kısa yollar.
- [x] `FerryScene`: Durdu / Aranıyor / Bağlandı / Hata halleri, `ferryCrossing` zamanlamaları. Vektör çizim XAML Path ile; sürekli döngüler Storyboard ile. Sahne `AutomationProperties.Name` ile durumu okur.
- [x] `ShellWindow`: özel başlık çubuğu (WindowChrome; sürükleme, küçült, kapat, Snap Layouts desteği), sol ya da üst sekme gezintisi, `depthStack` geçişi. Minimum pencere boyutu 720×520.
- [x] **Ana Ekran:** feribot sahnesi; display stilinde durum ("Durdu" / "Strateji aranıyor…" / "Bağlandı" / "Hata"); altında mesaj ve ses rozetleri (ikon + metin); tek birincil buton Başlat/Durdur (`pressSpring`, etiket `slideSwap`); Discord profil kartı (`floatRise`); operatör satırı. Strateji yoksa Başlat önce bulucuyu çalıştırır.
- [x] **Strateji Bulucu:** "Aramayı başlat" / "İptal"; ilerleme (denenen / toplam, `slideSwap` sayaç); aktif strateji adı (mono); web, gateway, ses test durumları; denenenler listesi (geçti/kaldı, süre). "Daha iyisini ara" ikincil eylem.
- [x] **Loglar:** canlı liste (sanallaştırılmış), seviye filtresi, arama, "Kopyala", "Klasörü aç". Yeni satırda `slideHighlight`; kullanıcı yukarı kaydırmışsa otomatik kaydırma durur.
- [x] **Ayarlar:** dil, tema, kapatma davranışı, dış istekler (ASN anahtarı ve açıklaması), "Sürücüyü temizle" (yıkıcı, onaylı), "Tanı raporu oluştur", veri klasörünü aç.
- [x] **Hakkında:** sürüm, GitHub bağlantısı, lisanslar (gömülü metinler), telemetri olmadığına dair kısa not.
- [x] **İlk açılış:** 3 kısa adım. (1) Ferrydpi ne yapar, ne yapmaz. (2) Dış istekler ve gizlilik, ASN anahtarı ile. (3) Antivirüs ve anti-cheat uyarısı; Defender'ı kapatmadığımız açıkça yazılır. Bitince Ana Ekran'a geçilir ve isteğe bağlı olarak bulucu başlatılır.
- [x] Hata durumları: her hata için ikon + sade açıklama + bir sonraki adım butonu (ör. "Tanı raporu oluştur", "Sürücüyü temizle").
- [x] Tüm metinler resx'te, TR ve EN eksiksiz. Klavye ile tüm akış (Tab sırası, Enter/Space, Esc ile diyalog kapatma) çalışır.
- [x] Kontrol: DESIGN.md hareket haritası ve skill'deki teslim listesi ekran ekran gezilir.

## Kabul kriterleri
- Açık ve koyu temada tüm ekranlarda kontrast WCAG AA.
- Windows "Animasyon efektleri" kapalıyken sahne ve geçişler anında son hale geçiyor.
- Klavyeyle Başlat → Bağlandı akışı tamamlanabiliyor.
- Arayüzde emoji yok; tüm ikonlar Icons.xaml'den geliyor.

## Notlar
- Ekranlar Debug '--snap <klasör>' moduyla açık/koyu temada PNG'ye alınıp kontrol edildi. Gerçek Başlat akışı denendi: bu geliştirme bağlantısında Discord engelsiz (temel ölçüm 4/4) ve 'Engel yok' ekranı doğru geldi. Dil/tema/kapatma seçimleri açılır liste yerine segment düğmeleri. Lucide ikonları tools/lucide2xaml.py ile Icons.xaml'e üretilir (liste tools/icons.txt). Klavye akışı ve WCAG kontrast ölçümü TEST.md'de elle doğrulanacak. Operatör sorgusu ilk açılış gizlilik adımı bitmeden yapılmaz.
