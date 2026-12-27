using Microsoft.EntityFrameworkCore;
using SatinAlma.Akis;
using SatinAlma.Veri;

namespace SatinAlma;

/// <summary>Akışları, deneme kullanıcılarını ve iki örnek talebi ilk açılışta ekler.</summary>
public class IlkAcilis(IServiceProvider services, IHostApplicationLifetime omur, IlkSifre sifre) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var hazir = new TaskCompletionSource();
        await using var _ = omur.ApplicationStarted.Register(() => hazir.TrySetResult());
        await hazir.Task.WaitAsync(ct); // Elsa tabloları ve sahte Netsis hazır olsun

        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<HazirAkislar>().YukleAsync(ct);

        var db = scope.ServiceProvider.GetRequiredService<Db>();
        if (await db.Kullanicilar.AnyAsync(ct)) { if (FirmaDemo.Aktif) await FirmaDemo.RolleriAyarla(db); else await Kimlik.YoneticiSifresiAsync(db, sifre.Deger); return; }
        const int ayse = 1, burak = 2, mehmet = 3, elif = 4, can = 5, murat = 6, zeynep = 7;
        db.Kullanicilar.AddRange(
            new() { Id = ayse, KullaniciAdi = "ayse", Ad = "Ayşe Yılmaz", Unvan = "Üretim Mühendisi", Rol = Roller.Calisan, AmirId = mehmet },
            new() { Id = burak, KullaniciAdi = "burak", Ad = "Burak Demir", Unvan = "Bakım Teknisyeni", Rol = Roller.Calisan, AmirId = mehmet },
            new() { Id = mehmet, KullaniciAdi = "mehmet", Ad = "Mehmet Kaya", Unvan = "Üretim Müdürü", Rol = Roller.Mudur, AmirId = zeynep },
            new() { Id = elif, KullaniciAdi = "elif", Ad = "Elif Çelik", Unvan = "Satın Alma Uzmanı", Rol = Roller.SatinAlmaUzmani, AmirId = murat },
            new() { Id = can, KullaniciAdi = "can", Ad = "Can Arslan", Unvan = "Satın Alma Uzmanı", Rol = Roller.SatinAlmaUzmani, AmirId = murat },
            new() { Id = murat, KullaniciAdi = "murat", Ad = "Murat Şahin", Unvan = "Satın Alma Müdürü", Rol = Roller.SatinAlmaMuduru, AmirId = zeynep },
            new() { Id = zeynep, KullaniciAdi = "zeynep", Ad = "Zeynep Aydın", Unvan = "Genel Müdür", Rol = Roller.UstYonetici, Yonetici = !FirmaDemo.Aktif });
        await db.SaveChangesAsync(ct);
        if (FirmaDemo.Aktif) await FirmaDemo.RolleriAyarla(db); else await Kimlik.YoneticiSifresiAsync(db, sifre.Deger);

        var servis = scope.ServiceProvider.GetRequiredService<SatinAlmaServisi>();
        await Ac(ayse, new(
        [
            new("Dizüstü bilgisayar", "STK-001", 2, "Adet", 35000),
            new("Kablosuz fare", "STK-003", 2, "Adet", 600)
        ], null, null, "Yeni başlayan iki mühendis için"));
        var pompa = await Ac(burak, new([new("Hidrolik pompa", "STK-002", 1, "Adet", 45000)], null, null, "3. hattaki pompa arızalı"));
        foreach (var onaylayan in new[] { elif, mehmet, zeynep })
        {
            var gorev = await db.Gorevler.AsNoTracking().SingleAsync(g => g.BelgeId == pompa && g.Kapandi == null, ct);
            await servis.KararVerAsync(gorev.Id, onaylayan, new(Onay.Onayla, null, null));
        }

        async Task<int> Ac(int acan, TalepIstegi istek)
        {
            var id = await servis.TalepKaydetAsync(acan, istek);
            await servis.OnayaGonderAsync(id, acan);
            return id;
        }
    }
}
