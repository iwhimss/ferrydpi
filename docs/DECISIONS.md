# Kararlar

> Kalıcı teknik ve tasarım kararları ile "neden böyle yaptık" soruları burada tutulur.
> Bir oturumda verilen karar sonraki oturumlarda tekrar tartışılmasın diye yazılır. Yeni kayıt en üste eklenir.

## 2026-12-10 — Font ağırlıkları ve fake paket dosyaları
- **Karar:** Rubik'in statik Regular/Medium/Bold kesimleri kullanılır; başlıklar 600 yerine 700 (display, sayfa) ve 500 (kart). winws'in `files/fake/*.bin` dosyaları pakete alınmaz, winws'in yerleşik fake verisi kullanılır.
- **Neden:** WPF değişken font eksenlerini seçemiyor ve Rubik'in statik SemiBold'u yok. Fake dosyaların resmi hash'i zapret'in sha256sum.txt listesinde yok; hash'i doğrulanamayan dosya kullanılmaz.
- **Alternatifler:** Değişken fonttan statik kesim üretmek (build'e Python/fonttools bağımlılığı ekler); fake dosyaların hash'ini kendimiz sabitlemek.

## 2026-12-10 — v0.1.0 davranış kararları
- **Karar:** (1) Ses doğrulanamazsa kullanıcıdan Discord'da kısa bir manuel onay istenir. (2) Kapat (X) tepsiye küçültür, çıkış tepsi menüsünden yapılır. (3) Operatör algılama için RIPEstat kullanılır, ayarlardan kapatılabilir. (4) Engel yoksa "Engel yok, motor gerekmiyor" gösterilir, kullanıcı isterse yine de başlatabilir.
- **Neden:** Uygulama arka planda çalışmaya devam ettiği için tepside kalması beklenen davranış. RIPE NCC ticari olmayan, anahtarsız bir kaynak. Ses testi için oturum açmadan güvenilir bir yol henüz bilinmiyor.
- **Alternatifler:** X ile tamamen çıkmak; ipinfo.io; ses durumunu hiç göstermemek.

## 2026-12-10 — Sürüm yol haritası ve dağıtım ayrıntıları
- **Karar:** v0.1 çekirdek → v0.2 ByeDPI + uzak strateji listesi → v0.3 kurulum/kaldırma/servis → v0.4 otomatik güncelleme → v0.5 çoklu profil → v0.6 DoH → v0.7 sağlık + oyun uyumluluğu + Defender rehberi → v0.8 gelişmiş mod → v1.0 kararlı. Her v0.x public pre-release.
- **Neden:** Beta testçilerde "hiç çalışmıyor" sorununu en erken azaltan özellikler (güvenli mod, uzaktan strateji güncellemesi) öne alındı.
- **Alternatifler:** Kurulum/kaldırmayı v0.2'ye almak; ara sürümleri yalnızca arkadaş ağına dağıtmak.

## 2026-12-10 — Motor ikilileri release paketine gömülü
- **Karar:** winws, WinDivert, cygwin1.dll ve ByeDPI; build betiğiyle resmi release'ten indirilir, `engines.lock.json` içindeki sabit SHA256 ile doğrulanır ve pakete konur. Repoya ikili girmez. Uygulama her başlatmada bütünlüğü yeniden doğrular.
- **Neden:** İlk açılışta internet gerekmez; engelli ağlarda da çalışır.
- **Alternatifler:** İlk çalıştırmada indirme.

## 2026-12-10 — İmzalama: kendi Ed25519 anahtarı + SHA256
- **Karar:** Strateji listesi ve güncelleme manifest'i Ed25519 ile imzalanır, açık anahtar uygulamaya gömülür. Özel anahtar repoya ve CI'a girmez, imzalama yerelde yapılır. Authenticode yok; SignPath v1.0'da yeniden değerlendirilecek.
- **Neden:** Ücretsiz ve güçlü bütünlük garantisi. SmartScreen uyarısı kabul edilebilir.
- **Alternatifler:** Şimdiden SignPath başvurusu, ücretli sertifika.

## 2026-12-10 — Kod mimarisi: Core / App ayrımı, veri ProgramData'da
- **Karar:** Tüm iş mantığı WPF'e bağımlı olmayan `Ferrydpi.Core`'da; UI `Ferrydpi.App` (MVVM). Veri `%ProgramData%\Ferrydpi`, taşınabilir modda `<exe>\data`.
- **Neden:** v0.3'teki servis aynı Core'u ve aynı veriyi kullanacak.
- **Alternatifler:** Tek proje; `%LocalAppData%` (SYSTEM servisi erişemezdi).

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

## 2026-12-11 — Tepsi ikonu çalışma anında çizilir
- **Karar:** Tepsi ikonu, Lucide `ship` geometrisi ve tema token'larından çalışma anında çok boyutlu bir .ico olarak çizilir; repoda ikon görseli yok. Kütüphane H.NotifyIcon.Wpf 2.3.2 (2.4.x .NET 8'i hedeflemiyor).
- **Neden:** Görev çubuğu teması (açık/koyu) × 4 durum için ayrı dosya tutmak yerine tek kaynak; renkler DESIGN.md ile kendiliğinden uyumlu kalır.
- **Alternatifler:** Hazır .ico dosyaları (8 dosya, elle senkron), Windows Forms NotifyIcon (WinForms bağımlılığı).

## 2026-12-11 — Çökme kurtarması kullanıcıya sorar
- **Karar:** Açılışta yalnızca bizim `engines` klasörümüzden çalışan yetim `winws.exe` sessizce durdurulur. Kullanılmayan WinDivert sürücüsü yalnızca bildirilir; temizlik kullanıcı onayıyla yapılır. Başka programlara dokunulmaz.
- **Neden:** "Sistemi değiştiren her işlem açık onay ister" kuralı; WinDivert'i başka araçlar da kullanabilir.
- **Alternatifler:** Sürücüyü her açılışta otomatik silmek.

## 2026-12-11 — ReadyToRun kapalı
- **Karar:** Taşınabilir paket ReadyToRun olmadan yayımlanır (`package.ps1 -ReadyToRun` ile açılabilir).
- **Neden:** Ölçümde pencere iki durumda da ~0,8 sn'de açıldı; ReadyToRun zip'i 69 MB'tan 78 MB'a çıkardı.
- **Alternatifler:** ReadyToRun açık; tek dosya (single-file) yayın (motorlar yine ayrı dosya olmak zorunda, kazanç yok).

## 2026-12-11 — Motorsuz geliştirme makinesi
- **Karar:** Geliştirme makinesinde Defender zapret arşivini karantinaya aldığı için yerel derlemeler `fetch-deps.ps1 -SkipEngines` ile yapılır; motorlu paket CI'da üretilir. Defender ayarlarına dokunulmaz, istisna eklenmez.
- **Neden:** Güvenlik ayarı kapatılmaz kuralı.
- **Alternatifler:** Defender istisnası (kural dışı).

## 2026-12-11 — Güvenli mod üç seçenekli "Bağlantı modu"
- **Karar:** Tek bir güvenli mod anahtarı yerine Ayarlar'da üç seçenek: Otomatik (zapret, sonra ByeDPI), Önce güvenli mod (ByeDPI, sonra zapret), Yalnızca güvenli mod (WinDivert hiç yüklenmez). Ana ekranda yalnızca Otomatik ↔ Yalnızca güvenli mod kısayolu var.
- **Neden:** Planda hem anahtar hem "Önce güvenli modu dene" seçeneği vardı; tek bir seçim ikisini birlikte ve çelişmeden ifade ediyor.
- **Alternatifler:** Ayrı anahtar + ayrı onay kutusu (iki ayarın birbirini geçersiz kıldığı durumlar).

## 2026-12-11 — Ses yalnızca zapret ile
- **Karar:** ByeDPI sonucu ses stratejisi içermez; ses rozeti "güvenli modda çalışmayabilir" der. "Yine de başlat (ses için)" Yalnızca güvenli modda gizlenir.
- **Neden:** Discord UDP sesini SOCKS proxy üzerinden göndermez.
- **Alternatifler:** ByeDPI'nin UDP desteğini denemek (Discord istemcisi kullanmıyor).

## 2026-12-11 — Strateji imza anahtarı DPAPI ile
- **Karar:** Ed25519 özel anahtarı parola yerine Windows DPAPI (CurrentUser) ile şifrelenip `%APPDATA%\Ferrydpi-signing\` altında durur. Yedek ve döndürme süreci `docs/strategies.md`'de.
- **Neden:** Tek geliştiricili projede parola girme adımı olmadan güvenli saklama; anahtar repoya ve CI'a girmez.
- **Alternatifler:** Parolalı anahtar dosyası; CI gizli değişkeninde anahtar (kural dışı: imza CI'da yapılmaz).

## 2026-12-11 — Uygulama yönetici izniyle çalışmaya devam ediyor
- **Karar:** v0.3 planındaki "servis varken manifest asInvoker" önerisi uygulanmadı; Release manifest `requireAdministrator` kaldı. Her açılıştaki UAC onayını kaldırmak için "Oturum açınca başlat" görevi (en yüksek ayrıcalık) eklendi. Kontrol pipe'ı da yalnızca SYSTEM + Administrators'a açık.
- **Neden:** UI'ın yöneticisiz çalışması için `%ProgramData%\Ferrydpi` klasörünün standart kullanıcılara yazılabilir olması gerekirdi. SYSTEM olarak çalışan servis aynı klasöre yazdığı için bu, bağlantı noktası (junction) saldırısıyla yetki yükseltmeye kapı açar.
- **Alternatifler:** Kullanıcı başına ayrı veri klasörü ve yalnızca pipe üzerinden ayar değişikliği (daha büyük bir tasarım; gerekirse sonraki bir sürümde).

## 2026-12-11 — Servis ve kurulum ayrıntıları
- **Karar:** Servis isteğe bağlıdır, kurulum sırasında değil uygulamadan onayla kurulur; kuruluyken motoru yalnızca servis başlatır ve açılışta yalnızca kayıtlı stratejiyi başlatır (gözetimsiz arama yapmaz). Uygulama ve servis aynı ayar dosyasını `Global\Ferrydpi.Settings` kilidiyle paylaşır. Kurulum Inno Setup 6 ile yapılır; geri yükleme noktası varsayılan kapalıdır ve dosyalar kopyalandıktan sonra, Ferrydpi sisteme dokunmadan önce oluşturulur.
- **Neden:** Tek sahiplik çakışmayı önler; onaysız sistem değişikliği yapılmaz.
- **Alternatifler:** MSI/WiX (daha ağır), kurulumda servisi otomatik kurmak (kural dışı).

## 2026-12-11 — Güncelleme güveni ve taşınabilir güncelleyici
- **Karar:** Güncelleme yalnızca imzalı `update.json` üzerinden güvenilir; manifest kendi etiketinin sürümünü taşımalı ve dosyaları yalnızca o etiketin `releases/download` yolundan gelmeli (eski bir imzalı manifestin yeniden oynatılması ve başka release'e yönlendirme engellenir). Taşınabilir sürümü eski uygulama değil, YENİ sürümün `Ferrydpi.Updater.exe`'si staging klasöründen çalışarak günceller; yeni sürüm 90 sn içinde `state/update-ok` yazmazsa eski dosyalar geri konur. Kurulu modda `cache/updates` yalnızca SYSTEM/Yöneticilere yazılabilir ve doğrulanan dosya çalıştırılana kadar yazmaya kilitli tutulur. "Beta sürümleri de al" 1.0'a kadar kilitli açık; İngilizce sürüm notu şimdilik release sayfasına bağlantı.
- **Neden:** Kendi kullandığı runtime dosyalarını çalışan bir süreç değiştiremez; ProgramData'da standart kullanıcılar dosya oluşturabildiği için indirilen kurulumun değiştirilmesi önlenmeli.
- **Alternatifler:** Native AOT tek dosyalık güncelleyici (C++ araç zinciri gerekir), PowerShell betiği (antivirüs ve güvenilirlik sorunu).

## 2026-12-11 — Çoklu profil kuralları
- **Karar:** Açık profiller tek winws sürecinde kullanıcı sırasıyla ayrı bölümler olarak çalışır; aynı alan adı iki profilde varsa ilk profil kazanır ve sonraki profilde uyarı gösterilir. Roblox yalnızca zapret ile çalışır (istemcisi SOCKS desteklemez). Kullanıcı profillerinde yalnızca ad, alan adları ve CIDR kullanıcıdan gelir; portlar ve test hedefleri uygulama tarafından kurulur ve diskteki dosya her okumada yeniden doğrulanır. `.ferryprofile` beş alan dışında bir şey içeriyorsa reddedilir. Uzak listedeki `profiles` alanı şema sürümünü artırmadan eklendi.
- **Neden:** Paylaşılan profil dosyası motor argümanı taşıyamamalı; şema artışı eski istemcilerin listeyi tamamen reddetmesine yol açardı.
- **Alternatifler:** Profil başına ayrı winws süreci (WinDivert filtreleri çakışır, daha fazla kaynak).

## 2026-12-11 — DNS koruması kuralları
- **Karar:** Koruma varsayılan kapalı ve açarken onay ister. Windows 11'de Windows'un DoH istemcisi (netsh kaydı, UDP'ye geri düşme kapalı), Windows 10'da yalnızca loopback'te dinleyen gömülü yönlendirici. DoH başarısızsa SERVFAIL; düz DNS'e asla düşülmez. Koruma motoru çalıştıran süreçte yaşar ve süreç kapanırken geri yükler (tercih kayıtlı kalır). Değişiklik defteri (`dns-ledger.json`) genel ChangeLedger'dan ayrı tutulur. VPN ve sanal adaptörlere dokunulmaz. Onar korumayı kapatır.
- **Neden:** Tüm sistemin DNS'i değişiyor; kapanmış bir yönlendiriciye bakan DNS internetin tamamen kesilmesi demek. Geri düşme, zehirlenmiş cevabı geri getirir.
- **Alternatifler:** Hep yerel yönlendirici (Win11'de gereksiz port 53 riski); NRPT ile yalnızca profil alan adları (ev sürümlerinde DoH ile birlikte güvenilir değil).

## 2026-12-11 — Sağlık kontrolü ve oyun modu kuralları
- **Karar:** Sağlık kontrolü yalnızca art arda üç başarısızlıkta ve Windows'un kendi bağlantı testi (msftconnecttest.com) çalışırken "bozuldu" der; aralık 5/10/30 dk ya da kapalı (kapalıyken bu istek de gitmez). Oyun modunda varsayılan eylem güvenli mod; WinDivert kaldırılır, kayıtlı strateji değiştirilmez, oyun boyunca arama yapılmaz, son anti-cheat kapandıktan 10 sn sonra eski duruma dönülür. Süreç izleme WMI yerine 3 sn'lik yoklama; anti-cheat kataloğu şimdilik gömülü (uzak listeye eklemek şema değişikliği ister). Defender geçmişi yalnızca okunur, istisna eklenmez.
- **Neden:** Yanlış alarm kullanıcıyı gereksiz aramaya iter; oyun sırasında sürücünün yüklenmesi anti-cheat ile çakışma riskidir. Ek bağımlılık (System.Management) gerekmiyor.
- **Alternatifler:** WMI süreç olayları; katalog girdisi başına ayrı eylem (arayüzü karmaşıklaştırırdı).

## 2026-12-11 — Gelişmiş mod ve kullanıcı stratejileri
- **Karar:** Parametre düzenleme form yerine protokol başına tek metin kutusu; deneme kaydedilmez, kullanıcı "kaydet" derse `user-` kimlikli kullanıcı stratejisi olur ve seçilir. Kullanıcı stratejileri katalogla aynı izin listesinden geçer; dosya değerlerinde sürücü yolu yasak (tüm winws stratejileri için). Paylaşma panoya (ASN dahil, IP hariç) ve parametresiz sorun şablonu; URL'ye veri konmaz.
- **Neden:** winws seçenekleri çok ve sürümler arasında değişiyor, form hızla eskirdi. Kullanıcı dosyaları dışarıdan gelebildiği için en az katalog kadar sıkı doğrulanmalı.
- **Alternatifler:** Seçenek başına form alanları; issue URL'sine önceden doldurulmuş gövde (kişisel veri riskli).

## 2026-12-11 — v1.0 kanal ve izin kararları
- **Karar:** Beta güncellemeleri yeni kurulumlarda kapalı; v0.x'ten gelenlerde kayıtlı değer (açık) korunur. Kararlı kanal imzalı manifestte `channel: stable` ister. Kurulu sürümde veri klasörü SYSTEM/Yöneticiler tam, Users okuma; sahibi Yöneticiler.
- **Neden:** GitHub'ın pre-release bayrağı imzasız ve depoya yazabilen biri tarafından değiştirilebilir. `%ProgramData%` varsayılanı standart kullanıcılara yeni dosya oluşturma izni verir; servis bu klasörden okur.
- **Alternatifler:** Beta testçilerini de kararlıya taşımak (habersiz kanal değişikliği olurdu); izinleri yalnızca kurulumda ayarlamak (taşınma, onarım ve elle oluşturulan klasörleri kaçırırdı).

