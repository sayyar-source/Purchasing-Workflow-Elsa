using Endpoint = Elsa.Workflows.Activities.Flowchart.Models.Endpoint;
using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Activities.Flowchart.Activities;
using Elsa.Workflows.Activities.Flowchart.Models;
using Elsa.Workflows.Management;
using Elsa.Workflows.Management.Filters;
using SatinAlma.Veri;

namespace SatinAlma.Akis;

/// <summary>
/// İlk açılışta iki akışı Elsa veritabanına yazar. Sonrasında akışın aslı veritabanındadır ve çizim ekranından değişir;
/// buradaki kod mevcut akışın üzerine yazmaz.
/// </summary>
public class HazirAkislar(IWorkflowDefinitionPublisher yayinci, IWorkflowDefinitionStore depo)
{
    public static string AkisAdi(BelgeTuru tur) => tur == BelgeTuru.Talep ? "talep-akisi" : "teklif-akisi";

    public async Task YukleAsync(CancellationToken ct)
    {
        await Yayinla(BelgeTuru.Talep, "Talep akışı", "Talep onay, amir onay, üst yönetici onay, Netsis satın alma talebi", TalepAkisi(), ct);
        await Yayinla(BelgeTuru.Teklif, "Teklif akışı", "Teklif onay, fiyat limit kontrol, Netsis satıcı siparişi", TeklifAkisi(), ct);
    }

    private async Task Yayinla(BelgeTuru tur, string ad, string aciklama, Flowchart cizim, CancellationToken ct)
    {
        var id = AkisAdi(tur);
        if (await depo.AnyAsync(new WorkflowDefinitionFilter { DefinitionId = id }, ct)) return;
        var tanim = await yayinci.NewAsync(cizim, ct);
        tanim.DefinitionId = id;
        tanim.Name = ad;
        tanim.Description = aciklama;
        var sonuc = await yayinci.PublishAsync(tanim, ct);
        if (!sonuc.Succeeded)
            throw new InvalidOperationException($"{ad} yayınlanamadı: {string.Join(", ", sonuc.ValidationErrors.Select(h => h.Message))}");
    }

    private static Flowchart TalepAkisi()
    {
        var talep = Kutu(new Onay { Onaylayan = new(Onay.Uzman) }, "talep", "Talep onay", 0, 200);
        var amir = Kutu(new Onay { Onaylayan = new(Onay.AcaninAmiri) }, "amir", "Amir onay", 340, 200);
        var ust = Kutu(new Onay { Onaylayan = new(Onay.Ust) }, "ust", "Üst yönetici onay", 680, 200);
        var revize = Kutu(new RevizeBekle(), "revize", "Talep edende revize", 340, 480);
        var ret = Kutu(new BelgeSonucu { Sonuc = new(BelgeSonucu.Reddedildi) }, "reddedildi", "Talep reddedildi", 1040, 480);
        var (netsis, hata, tamam) = NetsisAdimlari("Netsis'e talep yaz", "Talep tamamlandı", 1040, 200);

        return Ciz(talep, [talep, amir, ust, revize, ret, netsis, hata, tamam],
        [
            Ok(talep, Onay.Onayla, amir), Ok(talep, Onay.Reddet, ret), Ok(talep, Onay.Revize, revize),
            Ok(amir, Onay.Onayla, ust), Ok(amir, Onay.Reddet, ret), Ok(amir, Onay.Revize, revize),
            Ok(ust, Onay.Onayla, netsis), Ok(ust, Onay.Reddet, ret), Ok(ust, Onay.Revize, revize),
            Ok(revize, RevizeBekle.TekrarGonderildi, talep),
            .. NetsisOklari(netsis, hata, tamam, ret)
        ]);
    }

    private static Flowchart TeklifAkisi()
    {
        var teklif = Kutu(new Onay { Onaylayan = new(Onay.Mudur) }, "teklif", "Teklif onay", 0, 200);
        var limit = Kutu(new FiyatLimitKontrol { Limit = new(50000m) }, "limit", "Fiyat limit kontrol", 340, 200);
        var ust = Kutu(new Onay { Onaylayan = new(Onay.Ust) }, "ust", "Üst yönetici onay", 680, 340);
        var revize = Kutu(new RevizeBekle(), "revize", "Teklif açanda revize", 340, 540);
        var ret = Kutu(new BelgeSonucu { Sonuc = new(BelgeSonucu.Reddedildi) }, "reddedildi", "Teklif reddedildi", 1040, 540);
        var (netsis, hata, tamam) = NetsisAdimlari("Netsis'e sipariş yaz", "Sipariş oluştu", 1040, 200);

        return Ciz(teklif, [teklif, limit, ust, revize, ret, netsis, hata, tamam],
        [
            Ok(teklif, Onay.Onayla, limit), Ok(teklif, Onay.Reddet, ret), Ok(teklif, Onay.Revize, revize),
            Ok(limit, FiyatLimitKontrol.Icinde, netsis), Ok(limit, FiyatLimitKontrol.Ustunde, ust),
            Ok(ust, Onay.Onayla, netsis), Ok(ust, Onay.Reddet, ret), Ok(ust, Onay.Revize, revize),
            Ok(revize, RevizeBekle.TekrarGonderildi, teklif),
            .. NetsisOklari(netsis, hata, tamam, ret)
        ]);
    }

    private static (NetsiseAktar, NetsisHatasiBekle, BelgeSonucu) NetsisAdimlari(string aktarAdi, string sonucAdi, int x, int y) => (
        Kutu(new NetsiseAktar(), "netsis", aktarAdi, x, y),
        Kutu(new NetsisHatasiBekle(), "netsisHata", "Netsis hatasını düzelt", x + 360, y + 160),
        Kutu(new BelgeSonucu { Sonuc = new(BelgeSonucu.Onaylandi) }, "tamamlandi", sonucAdi, x + 360, y - 40));

    private static Connection[] NetsisOklari(IActivity netsis, IActivity hata, IActivity tamam, IActivity ret) =>
    [
        Ok(netsis, NetsiseAktar.Basarili, tamam), Ok(netsis, NetsiseAktar.Hatali, hata),
        Ok(hata, NetsisHatasiBekle.TekrarDene, netsis), Ok(hata, NetsisHatasiBekle.Vazgec, ret)
    ];

    private static Flowchart Ciz(IActivity baslangic, IActivity[] kutular, Connection[] oklar) =>
        new() { Id = "akis", Start = baslangic, Activities = kutular, Connections = oklar };

    private static Connection Ok(IActivity kaynak, string cikis, IActivity hedef) =>
        new(new Endpoint(kaynak, cikis), new Endpoint(hedef, "In"));

    private static T Kutu<T>(T kutu, string id, string ad, double x, double y) where T : Activity
    {
        kutu.Id = id;
        kutu.Name = id;
        kutu.SetDisplayText(ad);
        kutu.Metadata["designer"] = new Dictionary<string, object>
        {
            ["position"] = new Dictionary<string, object> { ["x"] = x, ["y"] = y }
        };
        return kutu;
    }
}
