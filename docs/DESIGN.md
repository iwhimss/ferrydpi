# Tasarım Dili

> Bu dosya SADECE bu projeye aittir. Genel UI kuralları (hizalama, boşluk sistemi, buton hiyerarşisi) skill'de durur; renkler, fontlar ve kimlik burada durur.
> Durum "Belirlenmedi" ise ajan, arayüz kodu yazmadan önce kullanıcıya 3 farklı tasarım yönü sunar.

**Durum:** Belirlendi — 2026-12-10
**Yön:** Frekans (görsel dil) + Feribot seferi (imza hareket)

## Kimlik
- **Ruh hali:** Samimi, yumuşak ve canlı. Teknik olmayan kullanıcıyı korkutmaz, ama oyuncak gibi de durmaz.
- **3 sıfat:** samimi, akıcı, güven veren
- **İlham / referans:** Sesli kanal, radyo ayarı ve feribot geçişi. Strateji aramak, feribotun karşı kıyıya geçiş yolunu bulması gibi anlatılır.
- **Kaçınılacak his:** Hacker/terminal havası ("siyah zemin + yeşil yazı"), kurumsal soğukluk, Discord'un kendi renklerini taklit etmek.
- **İmza unsur:** Ana ekrandaki feribot sahnesi (bkz. `ferryCrossing`). Cesaret burada harcanır; ekranın geri kalanı sakin ve disiplinli kalır.

## Renkler (rol bazlı)
Tema Windows ayarını izler, Ayarlar'dan elle de seçilebilir.

| Rol | Açık tema | Koyu tema | Kullanım |
|-----|-----------|-----------|----------|
| Arka plan | `#F3F2F7` | `#1A1528` | Pencere zemini |
| Yüzey (kart) | `#FFFFFF` | `#241D36` | Kartlar, paneller, modallar |
| Kenarlık | `#E4E0F0` | `#3A3150` | İnce ayırıcılar, input çerçevesi |
| Birincil | `#2A2140` | `#F3F0FA` | Ana buton zemini (Başlat/Durdur), seçili sekme metni |
| Birincil üstü metin | `#FFFFFF` | `#1A1528` | Birincil zemin üstündeki metin ve ikon |
| Vurgu | `#FF6A3D` | `#FF8A61` | Aktif arama, feribot bacası/şeridi, focus halkası. Az kullanılır. |
| Metin | `#2A2140` | `#F3F0FA` | Başlıklar, ana metin |
| İkincil metin | `#6E6684` | `#A9A1BF` | Açıklama, etiket, log zaman damgası |
| Pasif çizim | `#C9C3DA` | `#4A4064` | Sahnede pasif öğeler (iskele, sönük fener, boş durak) |
| Su | `#B9B2D3` | `#5A4F78` | Feribot sahnesindeki dalgalar ve dümen suyu |
| Başarı | `#2E9E6B` | `#5CCB95` | Bağlandı, testi geçti |
| Uyarı | `#D98A00` | `#F2B44C` | Yavaş test, kısmi çalışma (ör. mesaj var, ses yok) |
| Hata | `#D64545` | `#FF7A7A` | Başarısız test, motor hatası, yıkıcı eylemler |
| Bilgi | `#5B5FC7` | `#9A9DF0` | Bilgi bildirimleri, log "bilgi" seviyesi |

- **Durum katmanları (türetilmiş):** hover = Metin rengi %8, basılı = Metin rengi %14 (ikincil buton zemini de %8), log vurgusu = Vurgu %22, modal örtüsü = `#1A1528` %40.
- Durum hiçbir zaman yalnızca renkle verilmez: her durumda ikon ve metin de bulunur.
- Kart gölgesi açık temada `0 8 24 rgba(42,33,64,0.08)`, koyu temada `0 8 24 rgba(0,0,0,0.30)`.

### Yüksek karşıtlık
Windows yüksek karşıtlık açıkken, seçilen temadan bağımsız olarak her rol bir Windows sistem rengine bağlanır (`Theme/Tokens.HighContrast.xaml`):

| Rol | Sistem rengi |
|-----|--------------|
| Zemin, Yüzey | `Window` |
| Metin, İkincil metin, Kenarlık | `WindowText` (kartlar kenarlıkla ayrılır) |
| Birincil, Vurgu, Log vurgusu | `Highlight` (üstündeki metin `HighlightText`) |
| Pasif, Su | `GrayText` |
| Başarı, Uyarı, Hata, Bilgi | `WindowText` (durum zaten ikon ve metinle verilir) |

Gölge yok; hover/basılı katmanları saydam (odak halkası görünür kalır).

## Tipografi
- **Başlık ve gövde fontu:** Rubik (400 Regular / 500 Medium / 700 Bold, statik kesimler). SIL OFL, uygulamaya gömülür. WPF değişken font eksenlerini desteklemediği ve Rubik'in statik SemiBold kesimi olmadığı için 600 kullanılmaz.
- **Teknik metin fontu:** DM Mono (400 / 500). Strateji adı, ham motor komutu ve loglar için. SIL OFL, gömülür.
- **Ölçek (px):**

| Stil | Boyut / ağırlık | Kullanım |
|------|-----------------|----------|
| display | 28 / 700 | Ana ekrandaki durum başlığı ("Bağlandı") |
| sayfa başlığı | 22 / 700 | Sekme başlığı |
| kart başlığı | 16 / 500 | Profil kartı, bölüm başlığı |
| gövde | 14 / 400, satır 1.5 | Genel metin |
| yardımcı | 13 / 400, ikincil metin | Açıklamalar |
| etiket | 12 / 500 | Chip, rozet, buton altı not |
| buton | 14 / 500 | Buton etiketleri |
| mono | 12 / 400 DM Mono | Log satırı, strateji, komut |

- BÜYÜK HARFLİ etiket ve başlıkta tek kelimeyi farklı renk yapma kalıpları kullanılmaz.

## Şekil
- **Köşe yarıçapı:** küçük 8 (input, log satırı), orta 12 (iç paneller, sahne alanı, profil kartı), büyük 20 (ana kartlar), hap 999 (butonlar, chip, sekme hapı). WPF'te hap, yüksekliğin yarısı olarak uygulanır (`Ui.Pill`), çünkü büyük yarıçap elips çizer.
- **Gölge:** Sadece kartlarda ve modallarda yumuşak, geniş gölge (değerler yukarıda). Butonlarda ve listelerde gölge yok.
- **Kenarlık:** 1 px, yalnızca input, ayırıcı ve gölgenin yetmediği yerlerde. Kartlar kenarlık yerine gölge ve zemin farkıyla ayrılır.
- **Yoğunluk:** Ferah. Boşluklar 4/8 ölçeğinde: 4, 8, 12, 16, 24, 32, 48, 64.

## Hareket
**Durum:** Belirlendi — 2026-12-10
- **Seviye:** Dengeli. Loglar ve Ayarlar daha sade: sadece geçiş ve geri bildirim.
- **Karakter:** Yumuşak, yaylı, suyun üstünde süzülen. Giriş hareketleri hafif taşıp yerine oturur.
- **Ease ailesi:**
  - `out`: cubic-bezier(.22, 1, .36, 1), WPF'te `QuinticEase EaseOut` (girişler)
  - `in`: cubic-bezier(.55, 0, 1, .45), WPF'te `CubicEase EaseIn` (çıkışlar)
  - `spring`: cubic-bezier(.34, 1.56, .64, 1), WPF'te `BackEase EaseOut, Amplitude 0.4` (basma, kayma)
  - `dock`: cubic-bezier(.2, .9, .3, 1.12), WPF'te `BackEase EaseOut, Amplitude 0.25` (yanaşma)
  - `sway`: ease-in-out, WPF'te `SineEase EaseInOut` (sallanma, dalga)
  - WPF'te `KeySpline` 0..1 dışına çıkamadığı için taşan eğriler `BackEase` ile yapılır.
- **Kütüphane:** WPF Storyboard + EasingFunction. Sürekli dalga ve duman gibi döngüler Storyboard `RepeatBehavior=Forever` ile yapılır, kare kare kod yazılmaz. Tüm hareketler tek bir `Motion.xaml` kaynak sözlüğünde ve `Motion` yardımcı sınıfında tanımlanır.
- **Azaltılmış hareket:** Windows "Animasyon efektleri" kapalıysa (`SystemParameters.ClientAreaAnimation == false`) döngüler durur, sahne doğrudan son hale geçer, geri bildirimler 120 ms opacity geçişine düşer.

### Adlandırılmış hareketler
| Ad | Nerede | Teknik | Süre / ease |
|----|--------|--------|-------------|
| `ferryCrossing` | Ana ekran durum sahnesi (imza) | Feribot iki iskele arasında. **Durdu:** sol iskelede, dalgalar durgun, fenerler sönük. **Aranıyor:** 0 → 120 px gidip gelir (3 s, sway, sonsuz, ileri-geri); gövde ±1.8° sallanır (1.6 s, sway); bacadan duman (1.8 s, out) ve dümen suyu (0.9 s) çıkar; iki katman dalga 6 s ve 9 s'de kayar; sol fener vurgu rengi. **Bağlandı:** karşı iskeleye 160 px yanaşır, halat çizilir (0.4 s, 1.3 s gecikme), sağ fener başarı rengine döner (1.2 s gecikme) ve çevresine iki kez halka yayılır (1.4 s, out). **Hata:** feribot sol iskeleye geri döner (0.9 s, dock), sol fener hata rengi. | yanaşma 1.4 s, dock |
| `pressSpring` | Başlat/Durdur ve birincil butonlar | Basınca ölçek 0.94 (120 ms, out), bırakınca yaylanarak 1'e döner | 350 ms, spring |
| `slideSwap` | Durum metni, buton etiketi, sayaçlar ("12 / 40"), toast metni | Eski metin yukarı kayarak çıkar, yenisi aşağıdan yaylanarak gelir; kutu taşmayı keser | çıkış 200 ms in, giriş 320 ms spring, 80 ms gecikme |
| `depthStack` | Sekme / sayfa geçişleri | Eski sayfa ölçek 0.94 ve opaklık 0.35'e çekilir; yenisi sekme yönünden (sağ/sol) tam genişlikte, gölgeyle üstüne kayar. Seçili sekme hapı yaylanarak yeni sekmeye kayar. | eski 340 ms out, yeni 380 ms out, hap 380 ms spring |
| `floatRise` | Profil kartları ve bölüm kartlarının girişi | Kart 28 px aşağıdan, -3° açıyla çıkar; %55'te -6 px / 1.5°, %80'de 2 px / -0.6°, sonra yerine oturur (su üstünde durulma) | 900 ms, sway, kartlar arası 90 ms |
| `slideHighlight` | Yeni log satırı | Satır üstten kayarak girer (sürenin ilk %20'si), zemini vurgu renginin %22'siyle başlayıp şeffafa söner | 1.2 s, out |
| `panelOpen` | Modal ve onay diyalogları | Açılış: ölçek 0.96 → 1 ve opaklık; kapanış: opaklık ve ölçek 0.98 | açılış 220 ms out, kapanış 160 ms in |
| `itemRemove` | Listeden öğe silme (profil, alan adı) | Ölçek 0.96 ve opaklık 0, ardından alan kapanır | 160 ms in |

### Hareket haritası
| Temas noktası | Hareket |
|---------------|---------|
| Açılış / hero / splash | Splash yok. Pencere açılınca feribot sahnesi mevcut durumda belirir, profil kartları `floatRise` ile bir kez girer. |
| Sayfa / ekran geçişleri | `depthStack` (Ana Ekran, Profiller, Strateji Bulucu, Ayarlar, Loglar, Hakkında). |
| Bölüm ve kart girişleri | `floatRise`, her sekmede yalnızca ilk açılışta. Güncelleme şeridi de `floatRise` ile bir kez girer. |
| Liste: ekle / sil / sırala | Ekle: `floatRise` (tek öğe). Sil: `itemRemove`. Sıralama: yok. Log satırı: `slideHighlight`. |
| Sayı ve durum değişimleri | `slideSwap` (durum metni, denenen strateji sayacı, test sonucu etiketleri). Ana durum: `ferryCrossing`. |
| Butonlar (hover, basma, loading → başarı) | Hover: zemin rengi 150 ms. Basma: `pressSpring`. Loading: etiket `slideSwap` ile "Aranıyor…" olur, sahne arama halinde. Başarı: etiket `slideSwap` ile "Durdur" olur. |
| Modal / panel / menü | `panelOpen`. Tepsi menüsü: yüzey kartı (köşe 12, kenarlık, kart gölgesi, 36 px satırlar, hover katmanı), animasyon yok. |
| Başarı / hata geri bildirimi | Başarı: `ferryCrossing` bağlandı hali + fener halkası. Hata: `ferryCrossing` hata hali + ikon ve açıklama metni (`slideSwap`). |
| Boş durum | Feribot sol iskelede bekler, dalgalar durgun; altında ilk adım butonu. Ek hareket yok. |
| Scroll'a bağlı anlar | Yok. |

## İkonlar
- **Set:** Lucide (ISC lisansı), outline stil, emoji yok. WPF'te SVG path'leri `Geometry` kaynağı olarak `Icons.xaml` içinde tutulur.
- **Çizgi:** 2 px (16 px boyutta 1.5 px). **Boyutlar:** 16 / 20 / 24.
- İkonlar metin rengini izler; rengarenk yapılmaz. Sadece ikon olan butonlarda `ToolTip` ve `AutomationProperties.Name` zorunlu.
- Güncelleme bildirimi: güncelleme varken Hakkında dışındaki her sayfanın üstünde bir kart şeridi (yüzey, köşe 20, iç boşluk 16, en fazla 720 px, sayfa içeriğiyle aynı hizada). Solda vurgu renginde Lucide `download` (20), başlık "Yeni sürüm: X" (kart başlığı) ve altında durum metni (yardımcı), sağda ikincil "Şimdi güncelle" ile metin butonları "Neler yeni" (Hakkında'ya gider) ve "Sonra". Menüde Hakkında satırının sağında 8 px vurgu renginde nokta; bilgi şeritteki metinle de verilir.
- Tepsi ikonu: Lucide `ship` silüeti, görev çubuğu temasının metin renginde (açık görev çubuğu → açık tema metin rengi, koyu → koyu tema). Durum noktası: bağlandı = başarı, aranıyor/başlatılıyor = vurgu, hata = hata, durdu = nokta yok. Nokta silüetten boşlukla ayrılır. Uygulama ikonu ve tepsi ikonu aynı feribot silüetinden türetilir.
- Uygulama ikonu (`exe`, kurulum, Başlat menüsü, pencere): Vurgu `#FF6A3D` zeminli yuvarlak kare (köşe = kenarın %22'si, kenar boşluğu yok), üstünde Birincil üstü metin `#FFFFFF` renginde Lucide `ship` silüeti. Silüet karenin %62'sini kaplar, ortalanır. Çizgi 24 birimlik kutuda 2; 16-24 px boyutlarda okunurluk için 2.4. Boyutlar: 16, 20, 24, 32, 40, 48, 64, 256. Tema değişmez (açık ve koyu temada aynı). Kaynak: `tools/make-icon.ps1` → `src/Ferrydpi.App/Assets/ferrydpi.ico`.

## Bu projede yapılmayacaklar
- Emoji, dolu/çok renkli ikon setleri, farklı ikon kütüphanelerini karıştırmak.
- Discord'un marka renklerini (blurple) ve logosunu kullanmak; profil kartlarında sadece servis adı ve genel bir ikon.
- Terminal/hacker estetiği: siyah zemin, yeşil mono yazı, glitch efekti.
- Gradyanlı zeminler, neon parıltı, cam (acrylic/blur) efektleri.
- Her şeye aynı "opaklık + yukarı kayma" girişini koymak; hareketler yalnızca yukarıdaki tablodan gelir.
- Tek ekranda birden fazla birincil buton.
