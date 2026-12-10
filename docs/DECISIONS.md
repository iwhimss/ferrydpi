# Kararlar

> Kalıcı teknik ve tasarım kararları ile "neden böyle yaptık" soruları burada tutulur.
> Bir oturumda verilen karar sonraki oturumlarda tekrar tartışılmasın diye yazılır. Yeni kayıt en üste eklenir.

## 2026-12-10 — Tasarım dili: Frekans + Feribot seferi
- **Karar:** Görsel dil "Frekans" (açık lila-gri zemin, patlıcan birincil, mandalina vurgu, Rubik + DM Mono, büyük yumuşak köşeler, yaylı hareket). İmza hareket ana ekrandaki feribot sahnesi (`ferryCrossing`, arama halinde gidip gelme). Mikro hareketler: `pressSpring`, `slideSwap`, `depthStack`, `floatRise`, `slideHighlight`. Ayrıntılar DESIGN.md'de.
- **Neden:** Teknik olmayan kullanıcıyı korkutmayan samimi bir görünüm; feribot uygulama adıyla ve "karşı kıyıya geçiş" fikriyle bağ kuruyor.
- **Alternatifler:** "Gece Seferi" (koyu lacivert + lamba sarısı) ve "Kalkış Panosu" (split-flap, keskin köşe) yönleri; Frekans'ın ilk ses dalgası animasyonu (yeterince bağlantı temalı bulunmadı); halat, sonar, paket geçidi, frekans eşleşmesi, sefer hattı imza seçenekleri.

## 2026-12-10 — Gizlilik ve dış istekler
- **Karar:** Telemetri yok. Güncelleme kontrolü ve ASN sorgusu varsayılan açık ama ilk açılışta açıklanır; her dış istek Ayarlar'dan kapatılabilir.
- **Neden:** Güven, DPI aracı için en kritik şey; kullanıcı neyin dışarı gittiğini bilmeli.
- **Alternatifler:** Hepsi varsayılan kapalı (operatör algılama ve güncellemenin faydası kaybolurdu).

## 2026-12-10 — Platform: Windows 10 1809+ / 11, sadece x64
- **Karar:** x86 ve ARM64 desteklenmez.
- **Neden:** WinDivert ARM64'te yok; x86 test ve paketleme yükünü artırır.
- **Alternatifler:** x64 + x86. ARM64 ileride yalnızca ByeDPI ile düşünülebilir.

## 2026-12-10 — v0.1 kapsamı
- **Karar:** zapret + Discord profili + strateji bulucu + başlat/durdur + log ekranı; ek olarak temel sistem tepsisi, "Sürücüyü temizle", tanı raporu, ASN algılama ve TR/EN dil desteği.
- **Neden:** Beta testte farklı operatörlerden veri toplamak (tanı raporu, ASN) ve test makinelerini temiz bırakmak (sürücü temizleme) erken gerekli.
- **Alternatifler:** Sadece çekirdek özellikler (beta geri bildirimi zayıf kalırdı).

## 2026-12-10 — Arayüz dili Türkçe + İngilizce, ilk sürümden itibaren
- **Karar:** resx tabanlı çoklu dil altyapısı v0.1'de kurulur. Varsayılan dil Windows diline göre seçilir, Ayarlar'dan değiştirilebilir.
- **Neden:** Sonradan koda gömülü metinleri sökmek pahalı.
- **Alternatifler:** Sadece Türkçe (ilk fikirdi, kullanıcı değiştirdi).

## 2026-12-10 — Kod yorumları ve commit mesajları İngilizce
- **Karar:** Kod yorumları ve commit mesajları İngilizce.
- **Neden:** Açık kaynak projede dış katkıcılar için erişilebilirlik.
- **Alternatifler:** Türkçe.

## 2026-12-10 — Dağıtım ve paketleme
- **Karar:** GitHub Releases; Inno Setup kurulum `.exe` + taşınabilir zip; .NET 8 self-contained.
- **Neden:** Kullanıcı hiçbir şey kurmamalı (runtime dahil); kurulum kaldırıcı kaydı sağlar, zip kurulumsuz kullanım sağlar.
- **Alternatifler:** Framework-dependent (runtime kurulumu ister), MSIX (sürücü/servis işlemleriyle sorunlu), tek yol dağıtım.

## 2026-12-10 — Lisans GPLv3
- **Karar:** Ferrydpi GPLv3 ile lisanslanır. zapret (MIT), ByeDPI (MIT), WinDivert (LGPLv3/GPLv2) değiştirilmeden ayrı dosya olarak dağıtılır, bildirimleri `THIRD_PARTY_NOTICES` içinde.
- **Neden:** Çatallanan sürümlerin açık kaynak kalması; kapalı kaynak/reklamlı kopyaların önü kesilir.
- **Alternatifler:** MIT.

## 2026-12-10 — Motor sıfırdan yazılmaz
- **Karar:** zapret (winws) varsayılan motor, ByeDPI sürücüsüz güvenli mod. Ferrydpi sadece arayüz, strateji bulma ve yaşam döngüsü yönetimi yapar.
- **Neden:** Olgun, test edilmiş motorlar var; asıl eksik kolay kullanım ve otomatik strateji bulma.
- **Alternatifler:** Kendi DPI motorunu yazmak (çok büyük iş, risk).
