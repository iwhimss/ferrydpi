# AGENTS.md

> Bu projede çalışan tüm AI ajanlarının (Claude Code, Codex vb.) ortak kuralları bu dosyada.
> Dosyayı kısa tut (150 satırı geçmesin). Projeyle ilgili ayrıntılar docs/ altına yazılır, buraya değil.

## Proje
- **Ad:** Ferrydpi
- **Tanım:** Türkiye'de engelli Discord (mesaj + ses) ve diğer siteler için, zapret/ByeDPI motorlarını kullanan, stratejiyi otomatik bulan, teknik bilgi gerektirmeyen Windows DPI aşma aracı.
- **Teknoloji:** C# .NET 8 + WPF, Windows 10 (1809+) / 11, x64. Motorlar: zapret (winws + WinDivert), ByeDPI.
- **Çalıştırma:** `dotnet run --project src/Ferrydpi.App` (yönetici olarak) — kod iskeleti kurulunca doğrulanacak.
- **Build / Test:** `dotnet build` / `dotnet test` — kod iskeleti kurulunca doğrulanacak.
- **Lisans:** GPLv3. Üçüncü taraf lisansları `THIRD_PARTY_NOTICES` dosyasında.

## İletişim
- Kullanıcıyla Türkçe konuş.
- Kod yorumları: İngilizce. Commit mesajları: İngilizce.
- Arayüz metinleri Türkçe + İngilizce; koda gömülü metin yazma, resx kaynaklarına ekle.
- Emin olmadığın yerde varsayım yapma, sor.

## Oturum başlangıcı
1. `docs/STATE.md` dosyasını oku.
2. Aktif bir sürüm varsa `docs/plans/v{X.Y.Z}/plan.md` dosyasını oku. Fazlar ayrı dosyalardaysa sadece aktif fazın dosyasını aç.
3. Kodun tamamını tarama. Önce `docs/ARCHITECTURE.md` dosyasına bak, sonra sadece görevle ilgili dosyaları aç.
4. Kullanıcı istemedikçe `docs/plans/_arsiv/` klasörünü okuma.

## Planlama
- Kullanıcı onay vermeden kodlamaya başlama.
- Her sürüm için `docs/plans/v{X.Y.Z}/` klasörü aç ve `docs/plans/_SABLON/` içindeki şablonları kullan.
- Küçük sürümlerde (en fazla 3 faz, toplam 60 satırın altında) faz detayları `plan.md` içinde durur.
- Büyük sürümlerde `plan.md` sadece özet ve faz tablosunu içerir. Detaylar `faz-01.md`, `faz-02.md` ... dosyalarına yazılır.
- Plan aşamasında sistemleri detaylandır, iyileştirme öner ve belirsiz noktaları "Açık sorular" başlığı altında topla.
- Biten her adımı hemen `[x]` ile işaretle ve plan.md'deki faz tablosunu güncelle.
- Sürüm numaraları SemVer kuralına uyar: büyük değişiklikte X, yeni özellikte Y, düzeltmede Z artar.

## Sürüm sonu
- `TEST.md` dosyasını doldur: eklenen her sistem için 1-2 satırlık özet, test adımı ve önem derecesi (Kritik / Önemli / Opsiyonel).
- `CHANGELOG.md` dosyasını ve uygulama içindeki sürüm bilgisini güncelle.
- `docs/STATE.md` dosyasını güncelle. Gerekiyorsa `docs/ARCHITECTURE.md`, `docs/GDD.md` ve README dosyalarını da güncelle.
- Kullanıcı testleri bitirip sürümü kapattığında sürüm klasörünü `docs/plans/_arsiv/` içine taşı.

## Oturum sonu (devir teslim)
- `docs/STATE.md` dosyasını güncelle: ne bitti, ne yarım kaldı, sıradaki adım ne, bilinen sorunlar neler.
- Bu oturumda alınan kalıcı kararları `docs/DECISIONS.md` dosyasına ekle.
- Değişiklikleri commit et.

## Git
- Commit mesajı, işi yapan ajanın etiketiyle başlar: `[claude] ...`, `[codex] ...`
- Kullanıcı istemeden push yapma.
- Dosyalara "oluşturan / değiştiren / tarih" gibi geçmiş başlıkları ekleme. Bu geçmişi git zaten tutuyor.

## Arayüz (UI)
- Arayüzle ilgili bir işe başlamadan önce `docs/DESIGN.md` dosyasını oku.
- DESIGN.md boşsa ya da "Belirlenmedi" durumundaysa kod yazma. Önce kullanıcıya 3 farklı tasarım yönü sun ve seçilen yönü DESIGN.md'ye yaz.
- DESIGN.md'de olmayan bir renk, font ya da stil uydurma. Gerekirse önce DESIGN.md'ye ekle, sonra kullan.
- Arayüzde emoji kullanma, outline vektör ikonlar kullan.
- Animasyonlar DESIGN.md'deki "Adlandırılmış hareketler" tablosundan gelir. "Hareket haritası" tablosundaki temas noktalarından ekranda olanları atlama. Hareket dili belirlenmemişse önce 4-6 seçenekli bir demo sayfası hazırla, kullanıcı seçsin.

## Kod kuralları
<!-- Projeye özel kurallar: klasör yapısı, isimlendirme, kullanılan kalıplar, kaçınılacak şeyler -->
- Sistemi değiştiren her işlem (sürücü, servis, DNS, proxy) önce yedeklenir ve açık kullanıcı onayı ister.
- Dışarıdan inen her dosya (motor, strateji listesi, güncelleme) hash ile doğrulanmadan kullanılmaz.
- Telemetri yok. Yeni bir dış ağ isteği eklenecekse Ayarlar'dan kapatılabilir olmalı.
- Loglarda ve tanı raporunda kişisel bilgiler (IP, kullanıcı adı, makine adı) maskelenir.
- Uygulama Defender'ı veya başka bir güvenlik ayarını asla kapatmaz.

## Dokunulmayacaklar
- Motor ikili dosyaları (winws, WinDivert, ByeDPI): elle değiştirilmez, sadece resmi release'ten güncellenir.
- İmzalama anahtarları ve sertifikalar repoya girmez.
- `bin/`, `obj/` ve diğer derleme çıktıları.
