using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using SatinAlma.Veri;

namespace SatinAlma;

/// <summary>Aynı işlerin API hali. Blazor ekranları servisi doğrudan çağırır.</summary>
public static class Uclar
{
    public static void MapSatinAlma(this WebApplication app)
    {
        var api = app.MapGroup("/api").AddEndpointFilter(async (c, next) =>
        {
            try { return await next(c); }
            catch (GirisGerekli) { return Results.Json(new { hata = "Önce giriş yapın." }, statusCode: 401); }
            catch (KuralHatasi e) { return Results.BadRequest(new { hata = e.Message }); }
        });

        api.MapGet("/kullanicilar", async (HttpContext c, Db db) =>
        {
            await KullaniciAsync(c, db);
            return await db.Kullanicilar.OrderBy(k => k.Id).ToListAsync();
        });
        api.MapGet("/belgeler", async (HttpContext c, Db db) =>
        {
            var ben = await KullaniciAsync(c, db);
            return new
            {
                Belgeler = await db.Belgeler.Where(b => b.Durum != BelgeDurumu.Taslak || b.AcanId == ben).OrderByDescending(b => b.Id).ToListAsync(),
                Gorevler = await db.Gorevler.Where(g => g.Kapandi == null).ToListAsync()
            };
        });
        api.MapGet("/belgeler/{id:int}/gecmis", async (int id, HttpContext c, Db db) =>
        {
            await KullaniciAsync(c, db);
            return await db.Gecmis.Where(g => g.BelgeId == id).OrderBy(g => g.Id).ToListAsync();
        });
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

    /// <summary>
    /// Kullanıcı, giriş çerezinden okunur. Yerel denemede kolaylık için X-User-Id başlığı da kabul edilir, canlı ortamda edilmez.
    /// </summary>
    private static async Task<int> KullaniciAsync(HttpContext c, Db db)
    {
        var id = Kimlik.KullaniciId((await c.AuthenticateAsync(Kimlik.Sema)).Principal);
        if (id is null && Kimlik.YerelDeneme(c) && int.TryParse(c.Request.Headers["X-User-Id"], out var baslik)) id = baslik;
        return id is { } k && await db.Kullanicilar.AnyAsync(x => x.Id == k && x.Aktif) ? k : throw new GirisGerekli();
    }

    private class GirisGerekli : Exception;
}
