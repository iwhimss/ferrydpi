# Faz 6 — Operatör algılama ve tanı raporu

**Sürüm:** v0.1.0
**Durum:** Bitti

## Amaç
Uygulama kullanıcının operatörünü ASN üzerinden bilir ve strateji bulucuya bu bilgiyi verir. Kullanıcı tek tuşla, kişisel bilgileri maskelenmiş bir tanı zip'i oluşturup GitHub issue'ya ekleyebilir.

## Etkilenecek dosyalar
- `src/Ferrydpi.Core/Network/AsnResolver.cs`, `OperatorCatalog.cs`, `Data/operators.json`
- `src/Ferrydpi.Core/Diagnostics/DiagnosticReportBuilder.cs`
- `.github/ISSUE_TEMPLATE/sorun-bildirimi.yml`

## Adımlar
- [x] `AsnResolver`: RIPEstat `whats-my-ip` + `network-info` ile ASN ve önek alınır. Sonuç `state/asn-cache.json` içinde 24 saat saklanır; ağ değişince (NetworkChange olayı) yenilenir. `allowAsnLookup=false` ise hiç istek atılmaz.
- [x] Genel IP hiçbir yere yazılmaz: ne log'a, ne cache'e, ne rapora. Yalnızca ASN numarası ve operatör adı tutulur.
- [x] `operators.json`: Türk Telekom (AS9121), Turkcell Superonline (AS34984), Vodafone Net (AS15924), Turkcell mobil (AS16135), Vodafone mobil (AS15897), Türk Telekom mobil (AS20978), TurkNet (AS12735) ve diğerleri. Numaralar uygulama sırasında doğrulanır. Listede olmayan ASN "Diğer (ASxxxx)" olarak gösterilir.
- [x] Bulucuya etiket akışı: ASN → operatör etiketi (`ttnet`, `superonline`...) → strateji `tags` eşleşmesi.
- [x] `DiagnosticReportBuilder`, zip içeriği:
  - `summary.txt`: uygulama sürümü, Windows sürümü/derlemesi, mimari, dil, taşınabilir/kurulu, operatör + ASN, seçili strateji, motor durumu, motor dosyalarının bütünlük sonucu, çakışma algılayıcı sonucu, WinDivert servis durumu
  - `probes.json`: son temel ölçüm ve son bulucu çalışmasının tüm aday/test sonuçları
  - `logs/`: son 3 log dosyası (zaten maskeli; rapora girmeden ikinci bir maskeleme geçişinden geçirilir)
  - `settings.json`: kişisel alan içermeyen ayarlar
- [x] Rapor oluşturmadan önce kullanıcıya içerik listesi gösterilir. Kaydet diyaloğu açılır, varsayılan konum Masaüstü. İsteğe bağlı "GitHub'da sorun bildir" butonu, şablonlu yeni issue sayfasını açar. Zip otomatik yüklenmez; kullanıcı kendisi ekler.
- [x] Issue şablonu: operatör, Windows sürümü, ne çalışmıyor (mesaj/ses), tanı zip'i eki.
- [x] Testler: rapor içeriğinde IP, kullanıcı adı ve makine adı bulunmadığını doğrulayan test (sahte verilerle).

## Kabul kriterleri
- Operatör ana ekranda ve tanı raporunda doğru görünüyor (en az 2 farklı operatörde denenir).
- Ayar kapalıyken ağ izleyicide RIPEstat isteği görünmüyor.
- Zip açıldığında kullanıcı adı, makine adı ya da genel IP hiçbir dosyada yok.

## Notlar
- ASN numaraları RIPEstat as-overview ile doğrulandı (TTNet 9121/47331, TT Mobil 20978, Superonline 34984, Turkcell 16135, Vodafone Net 15924/8386, Vodafone 15897, TurkNet 12735, Türksat 47524, D-Smart 12978, İşNet 9021). Ekran/kaydet diyaloğu ve 'GitHub'da sorun bildir' butonu Faz 7'de arayüze bağlanacak. Rapordaki tüm IP'ler (Discord sunucuları dahil) maskelenir.
