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
| `deprecated` | Listede durur ama bulucu denemez (kayıtlı seçimler bozulmasın diye). |

### Hafiflik (`cost`) ölçeği
- 10–19: yalnızca bölme / ters sıra (ek paket yok)
- 20–29: tek sahte paket veya sahte parçalı bölme
- 30–39: sahte + bölme birleşimleri
- 40+: tekrar sayısı yüksek, birden fazla fooling
- UDP stratejileri kendi içinde aynı mantıkla: tekrar sayısı ve ek işlem arttıkça puan artar.

### Yeni strateji ekleme
1. Stratejiyi winws ile elle doğrula (en az bir operatörde).
2. Yeni, benzersiz bir `id` ver; doğru `protocol` ve `cost` seç; `notes` alanına kaynağı yaz.
3. `dotnet test` çalıştır: her strateji Discord profiliyle geçerli argüman listesine dönüşmeli.
4. v0.2'den itibaren: `listVersion` artır ve listeyi `tools/Ferrydpi.Sign` ile imzala.

## Profil (`src/Ferrydpi.Core/Data/profiles/*.json`)

| Alan | Anlamı |
|------|--------|
| `id`, `name` (tr/en) | Kimlik ve görünen ad. |
| `hosts` | Alan adları; alt alan adları otomatik eşleşir (winws hostlist). |
| `ipsets` | İsteğe bağlı CIDR aralıkları. |
| `traffic.tcpPorts`, `traffic.quicPorts` | Hostlist ile filtrelenen portlar. |
| `traffic.voice` | `ports` (ör. `19294-19344,50000-50100`) ve `l7` (`discord`, `stun`). Ses trafiğinde alan adı olmadığı için winws'in L7 protokol algılaması kullanılır. |
| `tests` | Erişim testlerinin hedefleri: `tlsHosts`, `httpsUrl` + `httpsExpect`, `gatewayUrl`, `hasVoice`. |
