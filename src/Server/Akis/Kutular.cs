using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Activities.Flowchart.Attributes;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Models;
using Elsa.Workflows.UIHints;
using Microsoft.EntityFrameworkCore;
using SatinAlma.Netsis;
using SatinAlma.Veri;

namespace SatinAlma.Akis;

/// <summary>Çizim ekranında "Satın Alma" başlığı altında çıkan kutuların ortak kısmı.</summary>
public abstract class SatinAlmaKutusu : Activity
{
    public const string BelgeIdGirdisi = "BelgeId", KararGirdisi = "Karar";

    protected static async Task<(Db Db, Belge Belge)> BelgeGetir(ActivityExecutionContext context)
    {
        if (!context.WorkflowInput.TryGetValue(BelgeIdGirdisi, out var id)
            && !context.WorkflowExecutionContext.Properties.TryGetValue(BelgeIdGirdisi, out id))
            throw new InvalidOperationException("Bu akış çizim ekranından değil, satın alma ekranında \"Onaya gönder\" düğmesiyle başlar.");
        var belgeId = Convert.ToInt32(id.ToString());
        context.WorkflowExecutionContext.Properties[BelgeIdGirdisi] = belgeId; // sonraki adımlar için sakla
        var db = context.GetRequiredService<Db>();
        return (db, await db.Belgeler.SingleAsync(b => b.Id == belgeId, context.CancellationToken));
    }

    /// <summary>Akışı burada durdurur ve adaylara görev açar. Karar gelince akış aynı kutudan devam eder.</summary>
    protected async Task Beklet(ActivityExecutionContext context, GorevTuru tur, BelgeDurumu durum, Func<Db, Belge, Task<List<int>>> adaylar)
    {
        var (db, belge) = await BelgeGetir(context);
        var ad = this.GetDisplayText() is { Length: > 0 } yazi ? yazi : Name ?? Type;
        var liste = await adaylar(db, belge);
        if (liste.Count == 0)
            throw new InvalidOperationException($"\"{ad}\" adımı için karar verebilecek kimse bulunamadı.");

        var yerImi = context.CreateBookmark(DevamEt);
        db.Gorevler.Add(new Gorev { BelgeId = belge.Id, Tur = tur, Ad = ad, YerImiId = yerImi.Id, Adaylar = liste });
        belge.Durum = durum;
        await db.SaveChangesAsync(context.CancellationToken);
    }

    private static async ValueTask DevamEt(ActivityExecutionContext context) =>
        await context.CompleteActivityWithOutcomesAsync(context.WorkflowInput[KararGirdisi].ToString()!);
}

[Activity("SatinAlma", "Satın Alma", "Seçilen kişiden onay bekler. Onayla, Reddet ve Revize çıkışları vardır.", DisplayName = "Onay")]
[FlowNode(Onayla, Reddet, Revize)]
public class Onay : SatinAlmaKutusu
{
    public const string Onayla = "Onayla", Reddet = "Reddet", Revize = "Revize";
    public const string AcaninAmiri = "Belgeyi açanın amiri", Uzman = "Satın alma uzmanı", Mudur = "Satın alma müdürü", Ust = "Üst yönetici";

    [Input(DisplayName = "Kim onaylayacak?", UIHint = InputUIHints.DropDown,
        Options = new[] { Uzman, AcaninAmiri, Mudur, Ust }, DefaultValue = Uzman)]
    public Input<string> Onaylayan { get; set; } = new(Uzman);

    protected override async ValueTask ExecuteAsync(ActivityExecutionContext context)
    {
        var kural = Onaylayan.Get(context);
        await Beklet(context, GorevTuru.Onay, BelgeDurumu.Onayda, (db, belge) => AdaylariBul(db, belge, kural));
    }

    /// <summary>Yeni bir onaycı kuralı eklemek için burayı ve yukarıdaki seçenek listesini değiştirin.</summary>
    private static async Task<List<int>> AdaylariBul(Db db, Belge belge, string kural)
    {
        var sorgu = kural switch
        {
            AcaninAmiri => db.Kullanicilar.Where(k => db.Kullanicilar.Any(a => a.Id == belge.AcanId && a.AmirId == k.Id)),
            Uzman => db.Kullanicilar.Where(k => k.Rol == Roller.SatinAlmaUzmani),
            Mudur => db.Kullanicilar.Where(k => k.Rol == Roller.SatinAlmaMuduru),
            Ust => db.Kullanicilar.Where(k => k.Rol == Roller.UstYonetici),
            _ => throw new InvalidOperationException($"Bilinmeyen onaycı: {kural}")
        };
        // Kimse kendi belgesini onaylayamaz.
        return await sorgu.Where(k => k.Aktif && k.Id != belge.AcanId).Select(k => k.Id).ToListAsync();
    }
}

[Activity("SatinAlma", "Satın Alma", "Belgeyi açana geri gönderir, düzeltip tekrar göndermesini bekler.", DisplayName = "Revize bekle")]
[FlowNode(TekrarGonderildi)]
public class RevizeBekle : SatinAlmaKutusu
{
    public const string TekrarGonderildi = "Tekrar gönderildi";

    protected override async ValueTask ExecuteAsync(ActivityExecutionContext context) =>
        await Beklet(context, GorevTuru.Revize, BelgeDurumu.Revizede, (_, belge) => Task.FromResult(new List<int> { belge.AcanId }));
}

[Activity("SatinAlma", "Satın Alma", "Belgenin tutarını limitle karşılaştırır.", DisplayName = "Fiyat limit kontrol")]
[FlowNode(Icinde, Ustunde)]
public class FiyatLimitKontrol : SatinAlmaKutusu
{
    public const string Icinde = "Limit içinde", Ustunde = "Limit üstünde";

    [Input(DisplayName = "Limit (TL)", Description = "Bu tutar ve altı limit içinde sayılır.", DefaultValue = 50000)]
    public Input<decimal> Limit { get; set; } = new(50000m);

    protected override async ValueTask ExecuteAsync(ActivityExecutionContext context)
    {
        var (db, belge) = await BelgeGetir(context);
        var sonuc = belge.Tutar <= Limit.Get(context) ? Icinde : Ustunde;
        db.Yaz(belge.Id, "Fiyat limit kontrol", sonuc);
        await db.SaveChangesAsync(context.CancellationToken);
        await context.CompleteActivityWithOutcomesAsync(sonuc);
    }
}

/// <summary>Kind = Job olduğu için Elsa bu kutuyu arka planda çalıştırır, onaylayan kişi Netsis'i beklemez.</summary>
[Activity("SatinAlma", "Satın Alma", "Talebi satın alma talebi, teklifi satıcı siparişi olarak Netsis'e yazar.", DisplayName = "Netsis'e aktar", Kind = ActivityKind.Job)]
[FlowNode(Basarili, Hatali)]
public class NetsiseAktar : SatinAlmaKutusu
{
    public const string Basarili = "Başarılı", Hatali = "Hatalı";

    protected override async ValueTask ExecuteAsync(ActivityExecutionContext context)
    {
        var (db, belge) = await BelgeGetir(context);
        belge.NetsisNo ??= (belge.Tur == BelgeTuru.Talep ? "WT" : "WS") + belge.Id.ToString("D13");
        belge.NetsisTarihi ??= DateTime.Today;
        belge.Durum = BelgeDurumu.NetsisAktariliyor;
        await db.SaveChangesAsync(context.CancellationToken);

        var hata = await context.GetRequiredService<NetsisIstemcisi>().YazAsync(belge, context.CancellationToken);
        db.Yaz(belge.Id, "Netsis'e aktar", hata is null ? Basarili : Hatali, not: hata ?? $"Netsis belge no: {belge.NetsisNo}");
        await db.SaveChangesAsync(context.CancellationToken);
        await context.CompleteActivityWithOutcomesAsync(hata is null ? Basarili : Hatali);
    }
}

[Activity("SatinAlma", "Satın Alma", "Aktarım hatasını satın alma uzmanına gösterir, tekrar denemesini bekler.", DisplayName = "Netsis hatasını düzelt")]
[FlowNode(TekrarDene, Vazgec)]
public class NetsisHatasiBekle : SatinAlmaKutusu
{
    public const string TekrarDene = "Tekrar dene", Vazgec = "Vazgeç";

    protected override async ValueTask ExecuteAsync(ActivityExecutionContext context) =>
        await Beklet(context, GorevTuru.NetsisHatasi, BelgeDurumu.NetsisHatasi, (db, _) =>
            db.Kullanicilar.Where(k => k.Aktif && k.Rol == Roller.SatinAlmaUzmani).Select(k => k.Id).ToListAsync());
}

[Activity("SatinAlma", "Satın Alma", "Belgeyi sonuçlandırır. Her akış bu kutuyla bitmelidir.", DisplayName = "Belge sonucu")]
public class BelgeSonucu : SatinAlmaKutusu
{
    public const string Onaylandi = "Onaylandı", Reddedildi = "Reddedildi";

    [Input(DisplayName = "Sonuç", UIHint = InputUIHints.DropDown, Options = new[] { Onaylandi, Reddedildi }, DefaultValue = Onaylandi)]
    public Input<string> Sonuc { get; set; } = new(Onaylandi);

    protected override async ValueTask ExecuteAsync(ActivityExecutionContext context)
    {
        var (db, belge) = await BelgeGetir(context);
        var sonuc = Sonuc.Get(context);
        belge.Durum = sonuc == Onaylandi ? BelgeDurumu.Onaylandi : BelgeDurumu.Reddedildi;
        db.Yaz(belge.Id, "Sonuç", sonuc);
        await db.SaveChangesAsync(context.CancellationToken);
        await context.CompleteActivityAsync();
    }
}
