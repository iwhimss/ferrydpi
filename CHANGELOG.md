# Değişiklik Günlüğü

Bu projedeki önemli değişiklikler burada tutulur. Sürüm numaraları SemVer kuralına uyar.

## [Yayınlanmadı]

## [v1.0.2] — 2026-12-12

### Eklendi
- Güncelleme varken her sayfanın üstünde "Yeni sürüm" şeridi (Şimdi güncelle / Neler yeni / Sonra) ve menüde Hakkında'nın yanında nokta. Önceden pencere açıkken güncelleme yalnızca Hakkında sayfasında görünüyordu.

## [v1.0.1] — 2026-12-12
İlk GitHub sürümü; sonraki sürümler uygulama içinden güncellenir.

### Düzeltildi
- Servis kurulumu zaman aşımına uğruyordu: yeni açılan servis kurulum kaydını yarım kalmış sanıp kendini kaldırmaya çalışıyordu.
- Servis kurulurken DNS koruması sessizce kapanıyordu; uygulama "açık" gösterirken bütün aramalar başarısız oluyordu. DNS koruması artık servise devrediliyor, açıkken DNS yine yanlış yanıt verirse yeniden uygulanıyor.

## [v1.0.0] — 2026-12-11
İlk kararlı sürüm. Yeni özellik yok; güvenlik, erişilebilirlik ve belgeler.

### Değişti
- Kararlı ve beta güncelleme kanalları ayrıldı: yeni kurulumlarda beta kapalı (v0.x betasından gelenlerde açık kalır). Kararlı kanal, GitHub işaretine ek olarak imzalı güncelleme bilgisinde de "stable" ister.
- Kurulu sürümde `%ProgramData%\Ferrydpi` klasörü yalnızca SYSTEM ve Yöneticiler tarafından yazılabilir; standart kullanıcılar okuyabilir.
- Uygulama yalnızca https bağlantıları açar.
- Sağlayıcının DNS'i engelliyorsa (DNS koruması kapalıyken) strateji bulucu ilk testten sonra durur ve DNS korumasını önerir.
- Oyun modu güvenli moddayken strateji araması yalnızca ByeDPI ile yapılır (sürücü yüklenmez, kayıtlı strateji değişmez).

### Düzeltildi
- Riot Vanguard'ın sürekli açık tepsi uygulaması oyun modunu hep açık tutuyordu; artık yalnızca Valorant / League of Legends açılınca başlar.
- Oyun modu yüzünden atlanan arama artık bulucuda açıklanır.
- Arama sürerken DNS koruması değişirse arama baştan başlar (eski sonuçlar yanıltıcıydı).
- Servis kuruluyken uygulama açılışta kilitleniyor, pencere hiç gelmiyordu.
- Kurulum sonunda "Ferrydpi'yi başlat" seçiliyken "yükseltme gerekiyor" (740) hatası çıkıyordu.

### Eklendi
- Windows yüksek karşıtlık teması desteği.
- Uygulama simgesi (turuncu zeminde feribot): exe, kurulum dosyası, kısayollar.
- CONTRIBUTING.md, SECURITY.md (özel güvenlik bildirimi), issue şablonu ayarları.

## [v0.8.0] — 2026-12-11
Gelişmiş mod.

### Eklendi
- Ayarlar'da Gelişmiş mod. Açıkken Strateji bulucu ham motor komutunu (kişisel yollar gizli), protokol başına parametre düzenleyiciyi ("Geçici dene", kaydedilmez) ve her adayın test ayrıntılarını gösterir.
- Kendi stratejilerim: geçen bir denemeyi kaydet, aramada önce dene, panoya kopyala (operatör ASN'si ile, IP adresi yok), `.ferrystrategy` olarak dışa/içe aktar, "Çalışan strateji bildir" sorun şablonu.

### Değişti
- winws strateji argümanlarında dosya değerleri artık sürücü yolu içeremez (yalnızca motor klasöründeki dosya adları).

## [v0.7.0] — 2026-12-11
Sağlık kontrolü, oyun uyumluluğu ve yardım sayfası.

### Eklendi
- Sağlık kontrolü: bağlıyken düzenli hafif test; art arda üç hata ve internet çalışıyorsa bildirim ve tek tıkla yeniden arama (önce ikinci en iyi strateji). İnternet kesintisinde strateji suçlanmaz. Aralık Ayarlar'dan seçilir ya da kapatılır.
- Oyun uyumluluk modu: Riot Vanguard, FACEIT, Easy Anti-Cheat, BattlEye, ESEA ve Ricochet (ve kendi eklediğin oyunlar) açılınca güvenli moda geçiş, durma ya da yalnızca bildirim; oyun kapanınca eski duruma dönüş. Açılışta yüklenen anti-cheat sürücüleri için öneri.
- Yardım sayfası (çevrimdışı, TR/EN) ve repoda `docs/SSS.md` / `docs/FAQ.md`.
- Motor dosyası eksikse Windows Defender geçmişine salt okunur bakılır ve karantina açıkça söylenir.
- Tanı raporuna sağlık geçmişi ve DNS koruması durumu.

## [v0.6.0] — 2026-12-11
DNS koruması: DNS zehirlemesi olan ağlarda sorgular şifreli (DoH) gider.

### Eklendi
- Ayarlar > DNS koruması: aç/kapa (önce onay), sağlayıcı seçimi (Cloudflare, Quad9, Google, AdGuard), durum ve "DNS ayarlarını geri yükle".
- Windows 11'de Windows'un kendi DoH desteği; Windows 10'da Ferrydpi içinde yalnızca bu bilgisayara açık bir DoH yönlendiricisi. DoH çalışmazsa düz DNS'e düşülmez.
- Her adaptörün DNS ayarı değişiklikten önce kaydedilir; kapatınca, Ferrydpi kapanınca, çökme sonrası açılışta, Onar'da ve kaldırmada birebir geri yüklenir. Sonradan bağlanılan ağlar da korunur, VPN'lere dokunulmaz.
- Strateji bulucu DNS zehirlemesini algılar ve korumayı önerir (DoH denetimi Ayarlar'dan kapatılabilir).
- Ana ekranda "DNS korunuyor" satırı.

## [v0.5.0] — 2026-12-11
Birden çok profil: Discord'un yanında Roblox ve kendi alan adı listelerin.

### Eklendi
- Profiller sekmesi: profil aç/kapa, profil başına ve "hepsi için" strateji bulma, çakışan alan adı uyarısı.
- Gömülü Roblox profili (yalnızca zapret ile; güvenli modda çalışmaz).
- Özel profil düzenleyici: alan adları (IDN, `*.alan.com`), isteğe bağlı IP aralıkları, satır satır hata gösterimi.
- `.ferryprofile` içe/dışa aktarma; dosyadan yalnızca ad ve listeler okunur.
- Ana ekranda diğer açık profillerin kartları, tepside profil aç/kapa.
- Uzak strateji listesinde isteğe bağlı `profiles` etiketi.

### Değişti
- Tek winws süreci açık profillerin hepsini kendi stratejileriyle çalıştırır; bir profil için arama yapılırken diğerleri çalışmaya devam eder.
- Strateji hafızası operatör ve profil başına tutulur (eski kayıtlar Discord'a aktarılır).

## [v0.4.0] — 2026-12-11
Uygulama içinden otomatik güncelleme ve imzalı release hattı.

### Eklendi
- Güncelleme denetimi: günde bir kez GitHub'dan sürüm listesi (ETag ile); yalnızca Ferrydpi anahtarıyla imzalı `update.json` kabul edilir. Ayarlar'dan kapatılabilir.
- Hakkında → Güncellemeler: sürüm notları, "Şimdi güncelle", "Sonra", "Bu sürümü atla", "Şimdi denetle"; tepside yeni sürüm bildirimi.
- Kurulu sürüm sessiz kurulumla güncellenir ve yeniden açılır; taşınabilir sürümü `Ferrydpi.Updater` günceller, yeni sürüm açılmazsa eskisine döner. Önceki bağlantı durumu korunur.
- İndirme kaldığı yerden devam eder; boyut ve SHA256 imzalı manifestle eşleşmezse dosya silinir.
- Release hattı: `SHA256SUMS.txt`, `build/make-update-manifest.ps1`, `build/verify-release.ps1`, `docs/RELEASING.md`.
- Ayarlar → "Beta sürümleri de al" (1.0'a kadar açık).

## [v0.3.0] — 2026-12-11
Kurulum dosyası, tam kaldırma ve isteğe bağlı arka plan servisi.

### Eklendi
- Inno Setup kurulum dosyası: Program Files, Başlat menüsü, TR/EN, lisans ve antivirüs bilgi sayfası, isteğe bağlı geri yükleme noktası; yükseltmede servisi durdurup yeniden başlatır.
- Kaldırıcı: servisi, oturum açılışı görevini ve kullanılmayan WinDivert sürücüsünü kaldırır, değişiklik defterini geri oynatır; ayarları silmek isteğe bağlı.
- Değişiklik defteri: Ferrydpi'nin Windows'ta yaptığı her değişiklik önce kaydedilir; Ayarlar'da liste ve "Tüm değişiklikleri geri al"; yarıda kalan işlem bir sonraki açılışta geri alınır.
- İsteğe bağlı Windows servisi (`FerrydpiService`): Windows açılınca kayıtlı stratejiyle bağlanır; UI yalnızca SYSTEM/Yöneticilerin erişebildiği, iki yönlü doğrulanan bir pipe ile konuşur.
- "Oturum açınca Ferrydpi'yi başlat" (Görev Zamanlayıcı; UAC sormaz).
- "Onar ve temizle" (Başlat menüsü ve Ayarlar) ve taşınabilir sürüm için "Ferrydpi'yi sistemden temizle".

### Değişti
- Ayarlar dosyası uygulama ve servis arasında makine genelinde kilitle paylaşılır.
- Uygulama kendini yeniden başlatırken eski örneğin kapanmasını bekler.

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
