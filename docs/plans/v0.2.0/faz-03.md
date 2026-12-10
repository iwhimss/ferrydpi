# Faz 3 — Çift motorlu bulucu, güvenli mod, sürüm sonu

**Sürüm:** v0.2.0
**Durum:** Bitti

## Amaç
Strateji bulucu iki motoru da dener ve sonucu motorla birlikte kaydeder. zapret başlatılamadığında (sürücü yüklenemedi, anti-cheat çakışması) uygulama güvenli modu kendiliğinden önerir.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/Finder/StrategyFinder.cs`, `StrategyMemory.cs` (motor alanı)
- `src/Ferrydpi.App/Views/HomeView`, `FinderView`, `SettingsView`
- Sürüm sonu dosyaları (TEST.md, CHANGELOG, STATE, GDD, ARCHITECTURE, README)

## Adımlar
- [x] Bulucu sırası: önce zapret adayları. zapret hiç başlatılamazsa ya da hiçbir aday mesaj testini geçemezse ByeDPI adayları denenir. Ayarlarda "Önce güvenli modu dene" seçeneği de olur.
- [x] Sonuç modeli: `{motor, stratejiId(ler), web, gateway, ses}`. Ana ekran rozetleri motoru da gösterir.
- [x] Güvenli mod anahtarı (Ayarlar + Ana ekran ikincil eylem): açıkken zapret hiç başlatılmaz, WinDivert yüklenmez.
- [x] Otomatik öneri: zapret "sürücü yüklenemedi" ya da art arda 2 çökme ile durursa "Güvenli moda geç" diyalogu çıkar. Neden olduğu (antivirüs, anti-cheat, Secure Boot ilkesi) sade dille açıklanır.
- [x] `StrategyMemory` şeması motor alanıyla yükseltilir (v0.1 dosyası otomatik taşınır).
- [x] Ana ekranda güvenli modda "Discord'u aç" birincil eylemi, ses rozetinde "bu modda desteklenmeyebilir" notu.
- [x] Sürüm sonu: TEST.md, CHANGELOG, uygulama sürümü, STATE, GDD, ARCHITECTURE, README; pre-release.

## Kabul kriterleri
- WinDivert'in yüklenemediği bir makinede (sürücü engelli VM), bulucu ByeDPI ile mesaj erişimi buluyor.
- v0.1'den yükseltmede kayıtlı strateji kaybolmuyor.

## Notlar
- Güvenli mod tek anahtar yerine 3 seçenekli 'Bağlantı modu' oldu: Otomatik / Önce güvenli mod / Yalnızca güvenli mod (plandaki 'Önce güvenli modu dene' seçeneğini de karşılıyor). StrategyMemory şeması değişmedi: strateji id'leri motorlar arasında benzersiz (bd- öneki) ve SelectedStrategy zaten 'engine' alanı taşıyordu; v0.1 ayarları olduğu gibi okunuyor (test var). Kayıtlı strateji seçili modun izin vermediği motora aitse kullanılmaz, yeniden aranır. Ses stratejisi yalnızca zapret sonucuna eklenir. Sürücülü moddan güvenli moda düşüş ana ekranda ayrı metinle anlatılır. Kabul kriteri (sürücüsü engelli VM) kullanıcı testine kaldı; sahte motorlarla test edildi.
