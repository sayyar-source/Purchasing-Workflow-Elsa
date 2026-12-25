# Satın alma akışı, Elsa ile (örnek proje)

**Akış motoru:** [Elsa Workflows](https://github.com/elsa-workflows/elsa-core) 3.11.3 · **Çizim ekranı:** Elsa Studio · ASP.NET Core 10, SQLite

Satın alma ekranı ve çizim ekranı aynı uygulamanın içindedir. Aynı sürecin kendi onay motorumuz ve React Flow ile yazılmış hali: [Purchasing-Workflow-ReactFlow](https://github.com/sayyar-source/Purchasing-Workflow-ReactFlow). İki proje birbirinden bağımsızdır, aynı anda çalışabilir.

## Çalıştırma

Gereken: .NET 10 SDK. `calistir.cmd` dosyasına çift tıklayın ya da `dotnet run --project src/Server` yazın.

| Ekran | Adres |
|---|---|
| Satın alma: talep, teklif, onay | http://localhost:5090/satinalma/ |
| Akış çizimi (Elsa) | http://localhost:5090/workflows/definitions |

Çizim ekranı giriş ister. Kullanıcı adı `admin`, şifre ilk açılışta üretilir ve siyah komut penceresinde yazar (`src/Server/veriler/giris.json` dosyasında da durur). Satın alma ekranında şifre yoktur, kullanıcıyı sağ üstten değiştirirsiniz.

Baştan başlamak için uygulamayı kapatıp `src/Server/veriler` klasörünü silin. Çizimleriniz ve şifre de silinir.

## Akışı değiştirme

1. Çizim ekranında **Talep akışı** veya **Teklif akışı** satırına tıklayın.
2. Soldaki **Satın Alma** başlığını açın, bir kutuyu çizime sürükleyin.
3. Kutuya tıklayıp alttaki **Girdi** sekmesinden ayarını yapın (ör. kim onaylayacak). Adını **Genel** sekmesinden değiştirin.
4. Kutunun sağındaki noktadan sonraki kutunun solundaki halkaya ok çekin. Oku silmek için tıklayıp Delete'e basın.
5. Üstteki mavi bulut düğmesiyle yayınlayın. Otomatik kaydet yalnızca taslağı saklar.

Yayınlanan çizim yeni açılan belgelerde geçerlidir, başlamış olanlar eski çizimle biter. Bütün çıkışları bağlayın: bağlanmamış bir çıkışa gelen belge "Akış hatası" durumuna düşer. Yeşil başlat düğmesini kullanmayın, akış satın alma ekranından belge açınca başlar.

| Kutu | Çıkışları |
|---|---|
| Onay | Onayla, Reddet, Revize |
| Revize bekle | Tekrar gönderildi |
| Fiyat limit kontrol | Limit içinde, Limit üstünde |
| Netsis'e aktar | Başarılı, Hatalı |
| Netsis hatasını düzelt | Tekrar dene, Vazgeç |
| Belge sonucu | Akış burada biter |

## Netsis

Uygulamanın içinde sahte bir Netsis servisi var. **Netsis'e yazılanlar** ekranında gönderilen veriyi görebilir, servisi kapatıp hata durumunu deneyebilirsiniz. Sahte servis yalnızca `320-` ile başlayan cari ve `STK` ile başlayan stok kodlarını kabul eder.

Gerçek servise bağlanmak için `appsettings.json` içindeki `Netsis:Adres` alanına REST adresini yazın (ör. `http://sunucu:7070`). Şifreleri dosyaya yazmayın, ortam değişkeni verin: `Netsis__KullaniciAdi`, `Netsis__Sifre`, `Netsis__Sirket`, `Netsis__DbKullanici`, `Netsis__DbSifre`. **Gerçek Netsis ile henüz denenmedi**, önce test şirketinde deneyin. Özellikle talep için `FaturaTip` 12 ve firmanızın zorunlu alanları doğrulanmalı.

- Belge numarası (`WT...`, `WS...`) bir kez üretilir, tekrar denemede aynısı gider. Böylece ikinci belge oluşmaz.
- `veriler` klasörünü silerseniz numaralar baştan başlar ve Netsis'teki eskilerle çakışır.
- Entegrasyona ayrı bir Netsis kullanıcısı açın, aynı kullanıcının ikinci oturumu ilkini düşürür.

## Kod nerede?

| Dosya | İçinde ne var |
|---|---|
| `src/Server/Akis/Kutular.cs` | Çizimdeki kutular, onaycı kuralları |
| `src/Server/Akis/HazirAkislar.cs` | İlk açılışta yüklenen iki çizim |
| `src/Server/SatinAlmaServisi.cs` | Belge açma, akışı başlatma, kararı akışa iletme |
| `src/Server/Netsis/NetsisIstemcisi.cs` | Netsis REST çağrıları |
| `src/Server/wwwroot/satinalma` | Satın alma ekranı |
| `src/Studio` | Elsa çizim ekranı |

## Canlıya geçmeden önce

- **Oturum:** Satın alma ekranında kullanıcı `X-User-Id` başlığından okunur, herkes herkesin yerine geçebilir. `Uclar.cs` içindeki `KullaniciAsync` kendi oturum sisteminize bağlanmalı, okuma uçlarına yetki eklenmeli.
- **Veritabanı:** SQL Server için `Elsa.Persistence.EFCore.SqlServer` paketine geçin, kendi tablolarımız için EF Core migration ekleyin. Bu geçiş denenmedi.
- **Eksikler:** E-posta bildirimi, vekâlet ve süre aşımı yok.
