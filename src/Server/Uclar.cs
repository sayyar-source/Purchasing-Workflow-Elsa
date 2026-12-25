using Microsoft.EntityFrameworkCore;
using SatinAlma.Veri;

namespace SatinAlma;

/// <summary>Formları ayrı bir projede olanlar için API. Bu projedeki Blazor ekranları servisi doğrudan çağırır.</summary>
public static class Uclar
{
    public static void MapSatinAlma(this WebApplication app)
    {
        var api = app.MapGroup("/api").AddEndpointFilter(async (c, next) =>
        {
            try { return await next(c); }
            catch (KuralHatasi e) { return Results.BadRequest(new { hata = e.Message }); }
        });

        api.MapGet("/kullanicilar", (Db db) => db.Kullanicilar.OrderBy(k => k.Id).ToListAsync());
        api.MapGet("/belgeler", async (HttpContext c, Db db) =>
        {
            var ben = await KullaniciAsync(c, db);
            return new
            {
                Belgeler = await db.Belgeler.Where(b => b.Durum != BelgeDurumu.Taslak || b.AcanId == ben).OrderByDescending(b => b.Id).ToListAsync(),
                Gorevler = await db.Gorevler.Where(g => g.Kapandi == null).ToListAsync()
            };
        });
        api.MapGet("/belgeler/{id:int}/gecmis", (int id, Db db) => db.Gecmis.Where(g => g.BelgeId == id).OrderBy(g => g.Id).ToListAsync());
        api.MapPost("/talepler", async (TalepIstegi i, HttpContext c, Db db, SatinAlmaServisi s) =>
            new { id = await s.TalepKaydetAsync(await KullaniciAsync(c, db), i) });
        api.MapPut("/talepler/{id:int}", async (int id, TalepIstegi i, HttpContext c, Db db, SatinAlmaServisi s) =>
            new { id = await s.TalepKaydetAsync(await KullaniciAsync(c, db), i, id) });
        api.MapPost("/talepler/{talepId:int}/teklif", async (int talepId, TeklifIstegi i, HttpContext c, Db db, SatinAlmaServisi s) =>
            new { id = await s.TeklifKaydetAsync(await KullaniciAsync(c, db), talepId, i) });
        api.MapPut("/talepler/{talepId:int}/teklif/{id:int}", async (int talepId, int id, TeklifIstegi i, HttpContext c, Db db, SatinAlmaServisi s) =>
            new { id = await s.TeklifKaydetAsync(await KullaniciAsync(c, db), talepId, i, id) });
        api.MapPost("/belgeler/{id:int}/onaya-gonder", async (int id, HttpContext c, Db db, SatinAlmaServisi s) =>
        {
            await s.OnayaGonderAsync(id, await KullaniciAsync(c, db));
            return Results.NoContent();
        });
        api.MapDelete("/belgeler/{id:int}", async (int id, HttpContext c, Db db, SatinAlmaServisi s) =>
        {
            await s.TaslakSilAsync(id, await KullaniciAsync(c, db));
            return Results.NoContent();
        });
        api.MapPost("/gorevler/{id:int}/karar", async (int id, KararIstegi i, HttpContext c, Db db, SatinAlmaServisi s) =>
        {
            await s.KararVerAsync(id, await KullaniciAsync(c, db), i);
            return Results.NoContent();
        });
    }

    /// <summary>Örnekte kullanıcı X-User-Id başlığından okunur. Gerçek projede burası kendi oturum sisteminize bağlanmalı.</summary>
    private static async Task<int> KullaniciAsync(HttpContext c, Db db) =>
        int.TryParse(c.Request.Headers["X-User-Id"], out var id) && await db.Kullanicilar.AnyAsync(k => k.Id == id)
            ? id : throw new KuralHatasi("Kullanıcı seçin.");
}
