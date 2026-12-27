using Microsoft.EntityFrameworkCore;
using SatinAlma.Veri;

namespace SatinAlma;

internal static class FirmaDemo
{
#if COMPANY_DEMO
    public static bool Aktif => true;
#else
    public static bool Aktif => false;
#endif

    public static string Parola()
    {
        var parola = Environment.GetEnvironmentVariable("DEMO_PASSWORD");
        return parola?.Length >= 20 ? parola : throw new InvalidOperationException("DEMO_PASSWORD en az 20 karakter olmalı.");
    }

    public static async Task RolleriAyarla(Db db)
    {
        var parola = Parola();
        foreach (var k in await db.Kullanicilar.ToListAsync())
        {
            k.Yonetici = false;
            k.SifreOzeti = Kimlik.Ozetle(k, parola);
        }
        await db.SaveChangesAsync();
    }

    public static async Task Filtre(HttpContext c, RequestDelegate next)
    {
        var yol = c.Request.Path;
        if (c.Connection.LocalPort == 5091)
        {
            if (yol.StartsWithSegments("/sahte-netsis")) await next(c);
            else c.Response.StatusCode = 404;
            return;
        }
        if (yol == "/healthz")
        {
            var db = c.RequestServices.GetRequiredService<Db>();
            c.Response.StatusCode = await db.Kullanicilar.AnyAsync(k => k.SifreOzeti != null) ? 200 : 503;
            return;
        }
        c.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        c.Response.Headers["X-Frame-Options"] = "DENY";
        c.Response.Headers["Cache-Control"] = "no-store";
        if (yol == "/") { c.Response.Redirect("/satinalma"); return; }
        if (yol.StartsWithSegments("/satinalma/kullanicilar") ||
            !(yol.StartsWithSegments("/satinalma") || yol.StartsWithSegments("/_framework") ||
              yol.StartsWithSegments("/_blazor")))
        {
            c.Response.StatusCode = 404;
            return;
        }
        // HTTPS yalnızca ön uçtaki Caddy veya Railway üzerinde sonlandırılır.
        c.Request.Scheme = "https";
        await next(c);
    }
}
