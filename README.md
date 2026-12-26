# Satın alma akışı, Elsa ile (örnek proje)

**Akış motoru:** [Elsa Workflows](https://github.com/elsa-workflows/elsa-core) 3.11.3 · **Çizim ekranı:** Elsa Studio · **Formlar:** Blazor Server · ASP.NET Core 10, SQLite

Satın alma ekranı ve çizim ekranı aynı uygulamanın içindedir. Aynı sürecin kendi onay motorumuz ve React Flow ile yazılmış hali: [Purchasing-Workflow-ReactFlow](https://github.com/sayyar-source/Purchasing-Workflow-ReactFlow). İki proje birbirinden bağımsızdır, aynı anda çalışabilir.

## Çalıştırma

Gereken: .NET 10 SDK. `calistir.cmd` dosyasına çift tıklayın ya da `dotnet run --project src/Server` yazın.

| Ekran | Adres |
|---|---|
| Satın alma: talep, teklif, onay | http://localhost:5090/satinalma/ |
| Akış çizimi (Elsa) | http://localhost:5090/workflows/definitions |

Çizim ekranı giriş ister. Kullanıcı adı `admin`, şifre ilk açılışta üretilir ve siyah komut penceresinde yazar (`src/Server/veriler/giris.json` dosyasında da durur). Bu bilgisayarda denerken giriş formu dolu gelir, **Sign in** düğmesine basmanız yeterlidir. Canlı ortamda (`ASPNETCORE_ENVIRONMENT` değeri `Development` değilse) ve başka bilgisayardan açınca form boş gelir.

Satın alma ekranına kullanıcı adı ve şifreyle girilir. İlk yönetici (`zeynep`) ilk açılışta çizim ekranıyla aynı şifreyi alır, diğer kullanıcıları ve şifrelerini **Kullanıcılar** ekranından tanımlar. Bu bilgisayarda denerken giriş ekranındaki ad düğmeleriyle şifresiz girebilirsiniz, canlı ortamda bu düğmeler yoktur.

Baştan başlamak için uygulamayı kapatıp `src/Server/veriler` klasörünü silin. Çizimleriniz ve şifre de silinir.

## Talep ve teklif formu

Bir talepte birden fazla ürün satırı olabilir. Her satırda ürün, stok kodu, miktar, birim ve tahmini birim fiyat, belgenin tamamında teslim tarihi, proje kodu ve açıklama bulunur. Teklif, talebin satırlarını alır ve her satıra fiyat ister. Limit kontrolü satırların toplamına bakar.

- **Birim listesi** `TalepFormu.razor` içindeki `Birimler` dizisindedir.
- **Yeni alan eklemek için** `Belge` veya `Kalem` sınıfına (`Veri/Db.cs`), istek kaydına (`SatinAlmaServisi.cs`) ve forma ekleyin. Var olan veritabanı için `Db.HazirlaAsync` içine `ALTER TABLE` satırı yazın.
- **Bir teklif bütün satırları kapsar.** Satırları farklı satıcılara bölmek bu örnekte yok.

## Kendi Blazor formunuzu bağlama

Form ile akış arasındaki tek bağ belge numarasıdır. **Kaydet** belgeyi taslak yapar, akış başlamaz. **Onaya gönder** belge numarasını akışa verir ve süreci başlatır.

```razor
@inherits SatinAlmaSayfasi

<button type="button" @onclick="KaydetTiklandi">Kaydet</button>
<button type="button" @onclick="Gonder">Onaya gönder</button>

<OnayPaneli BelgeId="id" Degisti="Yukle" />
```

```csharp
Task Gonder() => Calistir(async () =>
{
    await Kaydet();                                          // 1. belgeyi kendi tablonuza yazın
    await Islem.Yap(s => s.OnayaGonderAsync(id, Ben));       // 2. akışı başlatın
});
```

1. **Kaydetme:** `SatinAlmaServisi.TalepKaydetAsync` yerine kendi kayıt kodunuzu yazabilirsiniz. Akış belgeyi `Belge` tablosundan okur; kendi tablonuzu kullanacaksanız `Kutular.cs` içindeki `BelgeGetir` ile `SatinAlmaServisi` içindeki belge sorgularını ona göre değiştirin.
2. **Onay ekranı:** `<OnayPaneli>` formun altına eklenir. Durumu, onay, red ve revize düğmelerini ve geçmişi kendisi gösterir. `Degisti`, durum değişince formunuzu yeniden yükler.
3. **Revize:** Belge geri dönünce form yeniden açılır. Gönderirken akış baştan başlatılmaz, bekleyen görev `KararVerAsync` ile kapatılır. Örneği `TalepFormu.razor` içindeki `Gonder` metodunda.
4. **Servisi sayfaya doğrudan enjekte etmeyin.** Blazor Server'da DbContext sekme kapanana kadar yaşar, eski veri gösterir. `Islem.Yap` ve `Islem.Oku` her iş için yenisini açar.
5. **Kullanıcı:** `Ben`, giriş yapan kullanıcının numarasıdır. Rol ve amir **Kullanıcılar** ekranında tanımlanır, onaycılar buna göre bulunur.

Aynı işlerin API hali de var. Kullanıcı giriş çerezinden okunur; yerel denemede `X-User-Id` başlığı da kabul edilir, canlı ortamda edilmez. Formlarınız ayrı bir uygulamada kalacaksa iki uygulama arasında ortak giriş kurmanız gerekir, bu örnekte yok.

| İş | İstek |
|---|---|
| Taslak kaydet, güncelle | `POST /api/talepler`, `PUT /api/talepler/{id}` |
| Teklif taslağı | `POST /api/talepler/{talepId}/teklif`, `PUT /api/talepler/{talepId}/teklif/{id}` |
| Onaya gönder | `POST /api/belgeler/{id}/onaya-gonder` |
| Bekleyen görevler | `GET /api/belgeler` |
| Karar ver, tekrar gönder | `POST /api/gorevler/{id}/karar` |

Talep gövdesi, teklifte `kalemler` yerine satır sırasıyla `fiyatlar` ve `cariKodu` gider:

```json
{ "kalemler": [ { "urun": "Eldiven", "stokKodu": "STK-004", "miktar": 10, "birim": "Adet", "birimFiyat": 25 } ],
  "teslimTarihi": "2027-02-01", "projeKodu": "P-7", "aciklama": "Depo için" }
```

Talep ve teklif iki ayrı akıştır, `TalepId` ile bağlanır. Teklif reddedilince talep onaylı kalır ve yeni teklif açılabilir.

## Akışı değiştirme

1. Çizim ekranında **Talep akışı** veya **Teklif akışı** satırına tıklayın.
2. Soldaki **Satın Alma** başlığını açın, bir kutuyu çizime sürükleyin.
3. Kutuya tıklayıp alttaki **Girdi** sekmesinden ayarını yapın (ör. kim onaylayacak). Adını **Genel** sekmesinden değiştirin.
4. Kutunun sağındaki noktadan sonraki kutunun solundaki halkaya ok çekin. Oku silmek için tıklayıp Delete'e basın.
5. Üstteki mavi bulut düğmesiyle yayınlayın. Otomatik kaydet yalnızca taslağı saklar.

Yayınlanan çizim yeni açılan belgelerde geçerlidir, başlamış olanlar eski çizimle biter. Bütün çıkışları bağlayın: bağlanmamış bir çıkışa gelen belge "Akış hatası" durumuna düşer. Yeşil başlat düğmesini kullanmayın, akış satın alma ekranında **Onaya gönder** düğmesiyle başlar.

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

- Her satır `Kalems` içinde ayrı kalem olur. Teslim tarihi `SIPARIS_TEST` ve `STra_testar`, proje kodu `Proje_Kodu` ve `ProjeKodu` alanlarına gider, boşsa gönderilmez.
- Birim gönderilmez. Netsis'in miktarı stok kartının 1. ölçü birimiyle alacağı varsayıldı, formda farklı birim seçilecekse `Olcubr` alanını ekleyin.
- Belge numarası (`WT...`, `WS...`) bir kez üretilir, tekrar denemede aynısı gider. Böylece ikinci belge oluşmaz.
- `veriler` klasörünü silerseniz numaralar baştan başlar ve Netsis'teki eskilerle çakışır.
- Entegrasyona ayrı bir Netsis kullanıcısı açın, aynı kullanıcının ikinci oturumu ilkini düşürür.

## Kod nerede?

| Dosya | İçinde ne var |
|---|---|
| `src/Server/Akis/Kutular.cs` | Çizimdeki kutular, onaycı kuralları |
| `src/Server/Akis/HazirAkislar.cs` | İlk açılışta yüklenen iki çizim |
| `src/Server/SatinAlmaServisi.cs` | Taslak kaydetme, akışı başlatma, kararı akışa iletme |
| `src/Server/Ekranlar` | Blazor Server ekranları: `TalepFormu`, `TeklifFormu`, `OnayPaneli` |
| `src/Server/Kimlik.cs` | Kullanıcı girişi ve şifre |
| `src/Server/Uclar.cs` | Aynı işlerin API hali |
| `src/Server/Netsis/NetsisIstemcisi.cs` | Netsis REST çağrıları |
| `src/Studio` | Elsa çizim ekranı |

## Canlıya geçmeden önce

- **Yetki:** Giriş yapan herkes bütün talep ve teklifleri görebilir. Gerekirse okumayı kişiye veya bölüme göre sınırlayın. Şirket hesabıyla giriş (Active Directory, Microsoft 365) yok.
- **HTTPS:** Şifreler ağda açık gitmesin diye uygulamayı HTTPS arkasında yayınlayın. Ters vekil kullanırsanız giriş sınırı bütün kullanıcıları tek adres sayar, `UseForwardedHeaders` ekleyin.
- **Veritabanı:** SQL Server için `Elsa.Persistence.EFCore.SqlServer` paketine geçin, kendi tablolarımız için EF Core migration ekleyin. Bu geçiş denenmedi.
- **Eksikler:** E-posta bildirimi, vekâlet ve süre aşımı yok.
