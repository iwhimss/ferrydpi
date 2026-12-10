# Değişiklik Günlüğü

Bu projedeki önemli değişiklikler burada tutulur. Sürüm numaraları SemVer kuralına uyar.

## [Yayınlanmadı]

## [v0.2.0] — 2026-12-11
Güvenli mod (ByeDPI) ve imzalı, uzaktan güncellenen strateji listesi.

### Eklendi
- ByeDPI (ciadpi v0.17.3) motoru: sürücüsüz, yalnızca 127.0.0.1'de dinleyen SOCKS5 proxy; izinli seçenek listesi, port seçimi, bütünlük kontrolü.
- Bağlantı modu: Otomatik (önce zapret, sonra ByeDPI), Önce güvenli mod, Yalnızca güvenli mod. Ana ekranda mod göstergesi ve kısayol.
- Strateji bulucu iki motoru sırayla dener; zapret çalışamazsa ByeDPI'ye geçer ve bunu ana ekranda açıklar.
- Güvenli modda "Discord'u aç": Discord'u proxy ile başlatır; açık bir Discord yalnızca onayla yeniden başlatılır.
- zapret sürücü yükleyemediğinde ya da art arda çöktüğünde nedenini anlatan güvenli mod önerisi.
- 8 ByeDPI stratejisi; strateji listesi v2.
- Ed25519 imzalı uzak strateji listesi (GitHub, yedek jsDelivr), önbellek, sürüm geri alma koruması, 12 saatlik yenileme; Ayarlar'dan ve ilk açılışta kapatılabilir.
- `ferrydpi-sign` imza aracı (özel anahtar DPAPI ile korunur, repoya girmez).
- Ayarlar'da güvenli mod proxy adresi ve Kopyala; Hakkında'da strateji listesi sürümü.

### Değişti
- Tüm prob'lar SOCKS5 üzerinden çalışabiliyor; hızlı doğrulama aktif motorun proxy'sini kullanır.

## [v0.1.0] — 2026-12-11
İlk beta: zapret ile Discord (taşınabilir zip).

### Eklendi
- zapret (winws + WinDivert) motor yönetimi: Job Object, durum makinesi, bir kez otomatik yeniden başlatma, bütünlük (SHA256), yönetici ve çakışan araç kontrolü.
- Discord profili ve 20 stratejilik liste (`strategies/strategies.json`).
- Strateji bulucu: motorsuz temel ölçüm, operatöre göre aday sırası, DNS/TLS/HTTPS/Gateway prob'ları, erken çıkış, iptal, "Daha iyisini ara". Ses için kullanıcı onayı.
- Ana ekran (feribot sahnesi), Strateji bulucu, Loglar, Ayarlar, Hakkında ekranları ve ilk açılış rehberi; açık/koyu tema, Türkçe + İngilizce.
- Sistem tepsisi: durum ikonu, menü, tepsiye küçültme, bildirimler (kapatılabilir).
- Çökme sonrası kurtarma ve "Sürücüyü temizle" (onaylı).
- Operatör algılama (RIPEstat; IP saklanmaz; kapatılabilir).
- Maskeli tanı raporu ve GitHub sorun şablonu.
- Taşınabilir paket (`build/package.ps1`), `SHA256SUMS.txt`, etiketle taslak release üreten iş akışı.

### Eklendi
- Proje belgeleri: yol haritası (`docs/GDD.md`), kararlar (`docs/DECISIONS.md`), proje durumu (`docs/STATE.md`), ajan kuralları (`AGENTS.md`).
- Tasarım dili (`docs/DESIGN.md`): "Frekans" renk/tipografi/şekil sistemi ve "Feribot seferi" imza hareketi ile adlandırılmış hareket tablosu.
- README ve `.gitignore`.
