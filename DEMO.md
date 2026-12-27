# Satın alma demosu

Bu paketteki Dockerfile özel demo sürümünü derler. Normal calistir.cmd geliştirici ortamını açar. İnternete yalnızca demo paketini Caddy üzerinden açın.

## Sunucuya kurulum

Docker Compose v2 kurulu bir Linux sunucu kullanın. Alt alan adının DNS kaydını sunucuya yönlendirin. TCP 80 ve 443 portlarını Caddy için ayırın. Proje dizininde aşağıdaki komutlarda örnek alan adını değiştirin.

```sh
umask 077
test ! -e .env && printf 'DEMO_HOST=demo.example.org\nDEMO_PASSWORD=%s\nSTUDIO_PASSWORD=%s\nDEMO_SET=1\n' "$(openssl rand -hex 16)" "$(openssl rand -hex 16)" > .env
docker compose up -d --build
docker compose ps
docker compose logs --tail=40 portal
```

Caddy alan adına HTTPS sertifikası alır. İlk açılışta iki talep hazırlanır. Tarayıcıda HTTPS bağlantısını, giriş ekranını, yanlış parolanın reddedildiğini ve örnek belgeleri kontrol edin. /satinalma/kullanicilar 404 dönmeli. Yalnızca davet ettiğiniz kişilere .env içindeki DEMO_PASSWORD değerini ayrı kanaldan iletin. .env dosyasını paylaşmayın.

## Beş dakikalık tur

1. Elif olarak girip dizüstü bilgisayar talebini açın. Onayla düğmesine basın.
2. Çıkış yapıp aynı parola ile önce Mehmet, sonra Zeynep rolünü seçin. İki onayı tamamlayın. Simülasyon ekranından aktarılan belgeyi inceleyin.
3. Elif olarak Talepler içindeki hidrolik pompa kaydından teklif açın. Örnek satıcı kodu 320-001 ile 55.000 TL deneyin. Murat onayından sonra 50.000 TL üzerindeki teklif Zeynep’e gider.
4. Ayşe rolüyle yeni talep oluşturabilirsiniz. Yalnızca hayali ürün, kişi ve fiyat kullanın.

## Erişimi sonlandırma ve sıfırlama

Ortak parola tüm örnek rolleri açar. Ziyaretçiler aynı belgeleri görür ve birbirlerinin senaryosunu ilerletebilir. Her görüşme için ayrı tur planlayın. Bu sürüm gerçek satın alma işlemleri için uygun değildir.

- Demo bitince `docker compose down` ile erişimi kapatın. Kayıtlar ve sertifikalar saklanır.
- Yeni tur için kapalıyken .env içindeki DEMO_SET değerini kullanılmamış bir sayıya yükseltin. Yeni bir parola üretin ve DEMO_PASSWORD değerini değiştirin. `docker compose up -d` ile temiz bir veri alanı açılır. Eski veri alanı silinmez.
- Tek portal örneği çalıştırın. SQLite ve Elsa kayıtları aynı Docker birimindedir. Yeniden başlatma oturumları kapatır.
- Demo derlemesinde yayınlama, yönetim API’leri ve parola gerektirmeyen yerel giriş yoktur. Netsis ayarları yok sayılır. Simülatör yalnızca konteynerin içinde dinler. Gerçek Netsis bilgilerini veya şirket verisini pakete eklemeyin.

## Railway
GitHub kaynağı olarak railway-demo dalını ve kök dizini kullanın. Railway TLS sağlar. Caddy gerekmez.
Tek kopya çalıştırın ve kalıcı diski /app/demo-data konumuna bağlayın. Uygulama kullanıcısının diske yazabilmesi gerekir.
DEMO_PASSWORD ve STUDIO_PASSWORD için ayrı ayrı rastgele en az 20 karakterlik bir gizli değer tanımlayın. PORT=8080, TZ=Europe/Istanbul ve ASPNETCORE_ENVIRONMENT=Production kullanın.
Sağlık kontrolü /healthz adresindedir. satinalma.mseyyar.com için Railway'in verdiği doğrulama ve hedef kayıtlarını Cloudflare'de girin.
Tasarım yöneticisi /workflows/definitions adresinde tasarim hesabı ve STUDIO_PASSWORD ile oturum açar. Ortak taslaklar kaydedilebilir. Yayınlama ve çalıştırma kapalıdır.
