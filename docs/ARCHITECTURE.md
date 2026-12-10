# Mimari Haritası

> Ajanın kodun tamamını okumadan "neyin nerede olduğunu" bulabilmesi için yazılır.
> Yeni bir sistem, klasör ya da önemli bir dosya eklendiğinde güncellenir. Kod kopyalanmaz, sadece yönlendirme yapılır.

## Genel bakış
{2-4 cümle: uygulamanın parçaları ve birbirleriyle nasıl konuştukları. Örnek: Flutter istemci ↔ WebSocket sunucusu ↔ SQLite}

## Klasör haritası
| Yol | Ne içerir |
|-----|-----------|
| `{lib/screens/}` | {Ekranlar} |
| `{lib/services/}` | {API, senkron, depolama servisleri} |
| `{server/}` | {Sunucu kodu} |

## Ana akışlar
<!-- En önemli 3-6 akış. Her akışta hangi dosyalardan geçildiği. -->
- **{Satış işlemi}:** `{a.dart}` → `{b.dart}` → `{c.dart}`
- **{Senkronizasyon}:** ...

## Veri modeli
<!-- Ana tablolar / modeller ve ilişkileri, kısaca -->
- 

## Dış bağımlılıklar
- {Paket / servis} — {neden kullanılıyor}

## Kritik dosyalar
<!-- Değiştirilirken dikkat edilmesi gereken, çok şeyin bağlı olduğu dosyalar -->
- `{dosya}` — {neden kritik}
