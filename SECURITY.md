# Güvenlik politikası / Security policy

## Desteklenen sürümler / Supported versions

Yalnızca en son kararlı sürüm ve en son beta güvenlik düzeltmesi alır.
Only the latest stable release and the latest beta receive security fixes.

## Güvenlik açığı bildirme / Reporting a vulnerability

Lütfen güvenlik açıklarını herkese açık bir issue olarak **açmayın**. GitHub'da depo sayfasındaki **Security > Report a vulnerability** (özel güvenlik bildirimi) bölümünü kullanın.

Please do **not** open a public issue for security problems. Use **Security > Report a vulnerability** (private vulnerability reporting) on the repository page.

Bildirimde şunlar yardımcı olur / Helpful details:

- Etkilenen sürüm ve kurulum türü (kurulu, taşınabilir, servisli) / affected version and install type
- Adımlar ve beklenen / gerçekleşen sonuç / steps, expected and actual result
- Etki: yetki yükseltme, imza atlatma, kişisel veri sızıntısı vb. / impact

İlk yanıt hedefi 7 gün. Düzeltme yayınlandıktan sonra bildiren kişi (isterse) CHANGELOG'da anılır.
We aim to reply within 7 days. Reporters are credited in the CHANGELOG after the fix ships, if they wish.

## Kapsam / Scope

Özellikle ilgilendiğimiz alanlar / Areas of particular interest:

- Servis ile uygulama arasındaki IPC hattı (`Ferrydpi.Control.v1` pipe) / the service control pipe
- İmza doğrulaması: strateji listesi ve güncellemeler (Ed25519) / signature checks for the strategy list and updates
- `%ProgramData%\Ferrydpi` izinleri ve servis tarafından okunan dosyalar / data folder permissions
- İçe aktarma ayrıştırıcıları (`.ferryprofile`, `.ferrystrategy`) / import parsers
- Motor argümanlarının doğrulanması (izin listesi) / engine argument validation
- Loglarda ve tanı raporunda kişisel veri maskeleme / personal data masking

Kapsam dışı / Out of scope: zapret, WinDivert ve ByeDPI'ın kendi açıkları (lütfen ilgili projelere bildirin); antivirüs yanlış alarmları (bkz. [SSS](docs/SSS.md)).
