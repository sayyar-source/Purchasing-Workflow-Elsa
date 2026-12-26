using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SatinAlma.Veri;

namespace SatinAlma;

/// <summary>İlk yöneticinin şifresi. Çizim ekranıyla aynıdır, siyah pencerede yazar.</summary>
public record IlkSifre(string Deger);

/// <summary>Satın alma ekranının kullanıcı girişi. Elsa çizim ekranının girişinden ayrıdır.</summary>
public static class Kimlik
{
    public const string Sema = "SatinAlma", GirisYolu = "/satinalma/giris";
    private static readonly PasswordHasher<Kullanici> ozetleyici = new();
    // Olmayan kullanıcıda da aynı süre harcansın, hangi adların kayıtlı olduğu anlaşılmasın.
    private static readonly string bosOzet = ozetleyici.HashPassword(null!, Guid.NewGuid().ToString());

    public static string AdDuzelt(string? ad) => (ad ?? "").Trim().ToLowerInvariant();
    public static string Ozetle(Kullanici k, string sifre) => ozetleyici.HashPassword(k, sifre);

    public static async Task<Kullanici?> SifreyleBulAsync(Db db, string? ad, string? sifre)
    {
        var aranan = AdDuzelt(ad);
        var k = await db.Kullanicilar.SingleOrDefaultAsync(x => x.KullaniciAdi == aranan);
        var dogru = ozetleyici.VerifyHashedPassword(k!, k?.SifreOzeti ?? bosOzet, sifre ?? "") != PasswordVerificationResult.Failed;
        return dogru && k is { Aktif: true, SifreOzeti: not null } ? k : null;
    }

    public static Task GirAsync(HttpContext c, Kullanici k) => c.SignInAsync(Sema, new ClaimsPrincipal(
        new ClaimsIdentity([new(ClaimTypes.NameIdentifier, k.Id.ToString()), new(ClaimTypes.Name, k.Ad), new("damga", Damga(k))], Sema)));

    public static int? KullaniciId(ClaimsPrincipal? kisi) =>
        kisi?.Identities.FirstOrDefault(i => i.AuthenticationType == Sema)?.FindFirst(ClaimTypes.NameIdentifier) is { } c ? int.Parse(c.Value) : null;

    /// <summary>Kullanıcı kapatılırsa ya da şifresi değişirse açık oturumu da düşer.</summary>
    public static async Task Dogrula(CookieValidatePrincipalContext c)
    {
        var id = KullaniciId(c.Principal);
        var k = await c.HttpContext.RequestServices.GetRequiredService<Db>().Kullanicilar.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
        if (k is not { Aktif: true } || c.Principal!.FindFirstValue("damga") != Damga(k)) c.RejectPrincipal();
    }

    // Şifre özetinin kendisi çereze konmaz.
    private static string Damga(Kullanici k) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(k.SifreOzeti ?? "")))[..16];

    /// <summary>Şifresiz kolaylıklar yalnızca geliştirme ortamında ve isteği yapan bu bilgisayarsa çalışır.</summary>
    public static bool YerelDeneme(HttpContext c) =>
        c.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment()
        && c.Connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip)
        && c.Request.Host.Host is "localhost" or "127.0.0.1"
        && !c.Request.Headers.Keys.Any(k => k is "Forwarded" || k.StartsWith("X-Forwarded-", StringComparison.OrdinalIgnoreCase));

    /// <summary>Hiçbir yönetici şifreyle giremiyorsa ilkine ilk açılış şifresini verir.</summary>
    public static async Task YoneticiSifresiAsync(Db db, string sifre)
    {
        if (await db.Kullanicilar.AnyAsync(k => k.Yonetici && k.Aktif && k.SifreOzeti != null)) return;
        var ilk = await db.Kullanicilar.Where(k => k.Yonetici && k.Aktif).OrderBy(k => k.Id).FirstOrDefaultAsync();
        if (ilk is null) return;
        ilk.SifreOzeti = Ozetle(ilk, sifre);
        await db.SaveChangesAsync();
    }
}
