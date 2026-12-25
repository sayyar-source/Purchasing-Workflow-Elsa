using Microsoft.EntityFrameworkCore;
using SatinAlma.Veri;

namespace SatinAlma;

/// <summary>Satın alma ekranının API'si.</summary>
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
        api.MapGet("/belgeler", async (Db db) => new
        {
            Belgeler = await db.Belgeler.OrderByDescending(b => b.Id).ToListAsync(),
            Gorevler = await db.Gorevler.Where(g => g.Kapandi == null).ToListAsync()
        });
        api.MapGet("/belgeler/{id:int}/gecmis", (int id, Db db) => db.Gecmis.Where(g => g.BelgeId == id).OrderBy(g => g.Id).ToListAsync());
        api.MapPost("/talepler", async (TalepIstegi i, HttpContext c, Db db, SatinAlmaServisi s) =>
            new { id = await s.TalepAcAsync(await KullaniciAsync(c, db), i) });
        api.MapPost("/talepler/{id:int}/teklif", async (int id, TeklifIstegi i, HttpContext c, Db db, SatinAlmaServisi s) =>
            new { id = await s.TeklifAcAsync(await KullaniciAsync(c, db), id, i) });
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
