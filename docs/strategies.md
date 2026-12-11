# Strateji ve profil şeması

Profiller **hangi trafiğe** dokunulacağını, stratejiler **nasıl** dokunulacağını tanımlar. İkisi de JSON veridir; kod değişmeden güncellenebilir.

## Strateji listesi (`strategies/strategies.json`)

```json
{
  "schemaVersion": 1,
  "listVersion": 1,
  "publishedAt": "2026-12-10T00:00:00Z",
  "minAppVersion": "0.1.0",
  "strategies": [
    {
      "id": "tcp-multisplit-1-v1",
      "engine": "zapret",
      "protocol": "tcpTls",
      "args": ["--dpi-desync=multisplit", "--dpi-desync-split-pos=1"],
      "cost": 10,
      "tags": ["ttnet"],
      "minAppVersion": "0.1.0",
      "deprecated": false,
      "name": { "tr": "Bölme (1)", "en": "Split (1)" },
      "notes": "kaynak"
    }
  ]
}
```

| Alan | Anlamı |
|------|--------|
| `id` | Kalıcı kimlik. Argümanlar değişirse yeni id verilir (`-v2`); eski id asla başka argümanlar için kullanılmaz, çünkü kullanıcıların kayıtlı seçimleri id ile tutulur. |
| `engine` | `zapret` (v0.2'den itibaren `byedpi` de). |
| `protocol` | `tcpTls` (TCP 80/443), `udpQuic` (UDP 443), `udpVoice` (Discord ses UDP). Bir kurulum her protokol için en fazla bir strateji birleştirir. |
| `args` | Yalnızca masaüstü (desync) seçenekleri. Filtreler (`--wf-*`, `--filter-*`), dosyalar (`--hostlist`, `--ipset`), `--new`, `--debug` gibi argümanlar yasaktır; bunları Ferrydpi profillerden üretir. Biçim: `--ad` veya `--ad=değer`, değer yalnızca `A-Z a-z 0-9 _ . , : + -`. |
| `cost` | Hafiflik puanı. Düşük = daha az müdahale, daha az CPU. Bulucu ucuzdan pahalıya dener. |
| `tags` | Bilinen çalıştığı operatörler (`ttnet`, `superonline`, `turkcell`, `vodafone`, `turknet`). Bulucu, kullanıcının operatörüyle eşleşenleri öne alır. |
| `minAppVersion` | Daha eski uygulamalar bu girdiyi atlar. |
| `profiles` | İsteğe bağlı: stratejinin denendiği profiller (ör. `["roblox"]`); boşsa hepsi. Şema 1'de kalır, eski uygulamalar alanı yok sayar. |
| `deprecated` | Listede durur ama bulucu denemez (kayıtlı seçimler bozulmasın diye). |

### Hafiflik (`cost`) ölçeği
- 10–19: yalnızca bölme / ters sıra (ek paket yok)
- 20–29: tek sahte paket veya sahte parçalı bölme
- 30–39: sahte + bölme birleşimleri
- 40+: tekrar sayısı yüksek, birden fazla fooling
- UDP stratejileri kendi içinde aynı mantıkla: tekrar sayısı ve ek işlem arttıkça puan artar.

### ByeDPI stratejileri (`engine: "byedpi"`)
- Yalnızca `tcpTls`. `args` seçenek/değer çiftleridir: `["--split", "1+s", "--disorder", "3+s"]`.
- İzin verilen seçenekler `ByeDpiArgumentBuilder.Allowed` listesinde. Dinleme adresi (`--ip`, `--port`), dosya okuyan seçenekler (`--hosts`, `--fake-data`, `--ipset`) ve log seçenekleri yasaktır; bunları uygulama verir.
- ByeDPI yerel SOCKS5 proxy'dir; Discord UDP sesini proxy'den geçirmediği için güvenli modda ses çalışmayabilir.

### Yeni strateji ekleme
1. Stratejiyi motorla elle doğrula (en az bir operatörde).
2. Yeni, benzersiz bir `id` ver; doğru `engine`, `protocol` ve `cost` seç; `notes` alanına kaynağı yaz. Yeni bir motor sürümü gerektiriyorsa `minAppVersion` ekle.
3. `listVersion` değerini bir artır (uygulama eski ya da eşit sürümlü listeyi kabul etmez) ve `publishedAt` tarihini güncelle.
4. Listeyi imzala: `dotnet run --project tools/Ferrydpi.Sign -- sign strategies/strategies.json` → `strategies/strategies.json.sig` güncellenir.
5. `dotnet test` çalıştır: her strateji geçerli argüman listesine dönüşmeli ve repodaki imza gömülü anahtarla doğrulanmalı.
6. `strategies.json` ve `.sig` dosyasını birlikte commit edip `main`'e gönder. Uygulamalar en geç 12 saat içinde yeni listeyi alır.

## İmza ve güncelleme süreci
- **Kaynaklar:** `raw.githubusercontent.com/iwhimss/ferrydpi/main/strategies/strategies.json` (birincil), `cdn.jsdelivr.net/gh/iwhimss/ferrydpi@main/...` (yedek). İkisi de erişilemezse önbellekteki (`cache/strategies.json`) ya da yerleşik liste kullanılır.
- **Doğrulama sırası:** Ed25519 imzası (dosyanın tam baytları) → şema → `listVersion` mevcuttan büyük mü → `minAppVersion`. Biri tutmazsa liste reddedilir ve log'a yazılır. `.gitattributes` bu iki dosyanın satır sonlarını değiştirmez; değişirse imza bozulur.
- **İmza dosyası:** tek satır `ed25519 <anahtar kimliği> <base64 imza>`. Anahtar kimliği, açık anahtarın SHA-256 özetinin ilk 16 hex karakteridir.
- **Ayar:** Ayarlar → Gizlilik → "Strateji listesini güncelle". İlk açılış adımı bitmeden hiçbir istek yapılmaz.

### Anahtar yönetimi
- Özel anahtar `%APPDATA%\Ferrydpi-signing\ed25519.key` dosyasında, Windows DPAPI ile yalnızca anahtarı üreten Windows kullanıcısına bağlı olarak durur. Repoya ve CI'a asla girmez.
- Açık anahtar `src/Ferrydpi.Core/Security/SignatureVerifier.cs` içindeki `TrustedPublicKeys` listesindedir (şu an kimlik `f30b737eabbaa984`).
- **Yedek:** DPAPI anahtarı Windows profiline bağlıdır; profil kaybolursa anahtar da kaybolur. Bu yüzden anahtar dosyası, Windows kullanıcı profiliyle birlikte yedeklenmelidir (ör. Windows Yedekleme). Yedeği olmayan bir anahtar kaybı için aşağıdaki döndürme süreci uygulanır.
- **Döndürme (anahtar kaybı ya da sızıntısı):** `ferrydpi-sign keygen --key <yeni dosya>` ile yeni anahtar üret → yeni açık anahtarı `TrustedPublicKeys` listesine ekle → yeni bir uygulama sürümü yayınla → kullanıcıların çoğu güncelledikten sonra listeyi yeni anahtarla imzala. Sızıntıda eski anahtar aynı sürümde listeden çıkarılır.
- Aynı araç v0.4'te release dosyalarını imzalamak için de kullanılır.

## Profil (`src/Ferrydpi.Core/Data/profiles/*.json`)

| Alan | Anlamı |
|------|--------|
| `id`, `name` (tr/en) | Kimlik ve görünen ad. |
| `hosts` | Alan adları; alt alan adları otomatik eşleşir (winws hostlist). |
| `ipsets` | İsteğe bağlı CIDR aralıkları. |
| `traffic.tcpPorts`, `traffic.quicPorts` | Hostlist ile filtrelenen portlar. |
| `traffic.voice` | `ports` (ör. `19294-19344,50000-50100`) ve `l7` (`discord`, `stun`). Ses trafiğinde alan adı olmadığı için winws'in L7 protokol algılaması kullanılır. |
| `tests` | Erişim testlerinin hedefleri: `tlsHosts`, `httpsUrl` + `httpsExpect`, `gatewayUrl`, `hasVoice`. |

## Kullanıcı stratejileri ve topluluk katkısı (v0.8)

- Gelişmiş modda denenip geçen stratejiler `state/user-strategies.json` dosyasına, katalogla aynı şemayla (`schemaVersion: 1`) yazılır. Kimlikleri `user-` ile başlar; en fazla 100 strateji.
- Her kullanıcı stratejisi yüklenirken, kaydedilirken ve içe aktarılırken katalogla aynı izin listesinden geçer (winws: `--ad=değer` biçimi, ayrılmış önekler yasak; ByeDPI: seçenek/değer çiftleri, izinli seçenekler). Dosya değerleri yalnızca motor klasöründeki bir dosya adı olabilir: sürücü yolu (`C:...`) reddedilir.
- **Paylaşma:** "Kopyala" stratejiyi tek girdili bir liste olarak (`.ferrystrategy` ile aynı biçim), varsa son test ayrıntılarını ve `testedOn` (ASN) alanını panoya koyar. IP adresi eklenmez.
- **İçe aktarma:** `.ferrystrategy` dosyası (en fazla 64 KB, 20 girdi). Geçersiz girdiler atlanır, her girdiye yeni bir `user-` kimliği verilir.
- **Uzak listeye ekleme süreci:** Kullanıcı "Çalışan strateji bildir" ile `calisan-strateji` sorun şablonunu açar ve kopyaladığı metni yapıştırır. Bakımcı: (1) argümanları izin listesine göre kontrol eder, (2) aynı operatörde en az iki bağımsız bildirim ya da kendi testini arar, (3) stratejiyi `strategies/strategies.json` içine anlamlı bir kimlik ve `cost` ile ekler, `listVersion` değerini artırır, (4) listeyi `ferrydpi-sign` ile imzalayıp yayınlar.

