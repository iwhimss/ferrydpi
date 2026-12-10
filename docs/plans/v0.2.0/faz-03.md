# Faz 3 — Çift motorlu bulucu, güvenli mod, sürüm sonu

**Sürüm:** v0.2.0
**Durum:** Devam ediyor

## Amaç
Strateji bulucu iki motoru da dener ve sonucu motorla birlikte kaydeder. zapret başlatılamadığında (sürücü yüklenemedi, anti-cheat çakışması) uygulama güvenli modu kendiliğinden önerir.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/Finder/StrategyFinder.cs`, `StrategyMemory.cs` (motor alanı)
- `src/Ferrydpi.App/Views/HomeView`, `FinderView`, `SettingsView`
- Sürüm sonu dosyaları (TEST.md, CHANGELOG, STATE, GDD, ARCHITECTURE, README)

## Adımlar
- [ ] Bulucu sırası: önce zapret adayları. zapret hiç başlatılamazsa ya da hiçbir aday mesaj testini geçemezse ByeDPI adayları denenir. Ayarlarda "Önce güvenli modu dene" seçeneği de olur.
- [ ] Sonuç modeli: `{motor, stratejiId(ler), web, gateway, ses}`. Ana ekran rozetleri motoru da gösterir.
- [ ] Güvenli mod anahtarı (Ayarlar + Ana ekran ikincil eylem): açıkken zapret hiç başlatılmaz, WinDivert yüklenmez.
- [ ] Otomatik öneri: zapret "sürücü yüklenemedi" ya da art arda 2 çökme ile durursa "Güvenli moda geç" diyalogu çıkar. Neden olduğu (antivirüs, anti-cheat, Secure Boot ilkesi) sade dille açıklanır.
- [ ] `StrategyMemory` şeması motor alanıyla yükseltilir (v0.1 dosyası otomatik taşınır).
- [ ] Ana ekranda güvenli modda "Discord'u aç" birincil eylemi, ses rozetinde "bu modda desteklenmeyebilir" notu.
- [ ] Sürüm sonu: TEST.md, CHANGELOG, uygulama sürümü, STATE, GDD, ARCHITECTURE, README; pre-release.

## Kabul kriterleri
- WinDivert'in yüklenemediği bir makinede (sürücü engelli VM), bulucu ByeDPI ile mesaj erişimi buluyor.
- v0.1'den yükseltmede kayıtlı strateji kaybolmuyor.

## Notlar
- 
