using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Elsa.Extensions;
using Elsa.Persistence.EFCore.Extensions;
using Elsa.Persistence.EFCore.Modules.Identity;
using Elsa.Persistence.EFCore.Modules.Management;
using Elsa.Persistence.EFCore.Modules.Runtime;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using SatinAlma;
using SatinAlma.Akis;
using SatinAlma.Ekranlar;
using SatinAlma.Netsis;
using SatinAlma.Veri;

Console.OutputEncoding = System.Text.Encoding.UTF8;
var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();
var adres = builder.Configuration["Adres"]!;
if (FirmaDemo.Aktif)
{
    if (!builder.Environment.IsProduction()) throw new InvalidOperationException("Demo requires Production");
    _ = FirmaDemo.Parola();
    adres = "http://127.0.0.1:5091";
    var port = builder.Configuration.GetValue<int?>("PORT") ?? 5090;
    if (port is < 1 or > 65535 or 5091) throw new InvalidOperationException("Invalid PORT");
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}", adres);
}
else builder.WebHost.UseUrls(adres);

// Veritabanları ve çizim ekranının giriş bilgisi bu klasördedir. Baştan başlamak için klasörü silin.
var klasor = Directory.CreateDirectory(Path.Combine(builder.Environment.ContentRootPath, FirmaDemo.Aktif ? "demo-data" : "veriler")).FullName;
var giris = Giris.Oku(Path.Combine(klasor, FirmaDemo.Aktif ? "studio-v2.json" : "giris.json"));
if (FirmaDemo.Aktif) giris = giris with { KullaniciAdi = "tasarim", Sifre = Environment.GetEnvironmentVariable("STUDIO_PASSWORD") is { Length: >= 20 } p ? p : throw new InvalidOperationException("STUDIO_PASSWORD gerekli") };
var elsaDb = $"Data Source={Path.Combine(klasor, "elsa.db")};Cache=Shared";

builder.Services.AddElsa(elsa => elsa
    .UseIdentity(identity =>
    {
        identity.TokenOptions += o => o.SigningKey = giris.ImzaAnahtari;
        identity.UseEntityFrameworkCore(ef => ef.UseSqlite(FirmaDemo.Aktif ? $"Data Source={Path.Combine(klasor, "studio-v2.db")}" : elsaDb));
        identity.UseDefaultAdmin(admin => admin
            .WithAdminUserName(giris.KullaniciAdi).WithAdminPassword(giris.Sifre)
            .WithAdminRoleName("admin").WithAdminRolePermissions(new List<string> { "*" }));
    })
    .UseDefaultAuthentication()
    .UseWorkflowManagement(m => m.UseEntityFrameworkCore(ef => ef.UseSqlite(elsaDb)))
    .UseWorkflowRuntime(r => r.UseEntityFrameworkCore(ef => ef.UseSqlite(elsaDb)))
    .UseScheduling()
    .UseJavaScript()
    .UseLiquid()
    .UseHttp(http => http.ConfigureHttpOptions = o => { o.BaseUrl = new Uri(adres); o.BasePath = "/akis-http"; })
    .UseWorkflowsApi()
    .AddActivitiesFrom<Program>());

builder.Services.AddNotificationHandler<AkisBekcisi>();
builder.Services.AddDbContext<Db>(o => o.UseSqlite($"Data Source={Path.Combine(klasor, "satinalma.db")}"));
builder.Services.AddScoped<SatinAlmaServisi>();
builder.Services.AddScoped<HazirAkislar>();
builder.Services.AddSingleton<Islem>();
builder.Services.AddScoped<Oturum>();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddHostedService<IlkAcilis>();
builder.Services.AddSingleton(new IlkSifre(giris.Sifre));

builder.Services.AddAuthentication().AddCookie(Kimlik.Sema, o =>
{
    o.LoginPath = Kimlik.GirisYolu;
    o.ReturnUrlParameter = "donus";
    o.Cookie.Name = "satinalma";
    o.ExpireTimeSpan = TimeSpan.FromHours(10);
    o.Events.OnValidatePrincipal = Kimlik.Dogrula;
});
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("giris", c => RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString() ?? "",
        _ => new() { PermitLimit = Kimlik.YerelDeneme(c) ? 1000 : 20, Window = TimeSpan.FromMinutes(1) }));
});

var netsis = FirmaDemo.Aktif ? new NetsisAyarlari { TalepCariKodu = "320-000" } : builder.Configuration.GetSection("Netsis").Get<NetsisAyarlari>() ?? new();
builder.Services.AddSingleton(netsis);
builder.Services.AddHttpClient<NetsisIstemcisi>(http =>
{
    http.BaseAddress = new Uri(string.IsNullOrWhiteSpace(netsis.Adres) ? $"{adres}/sahte-netsis/" : netsis.Adres.TrimEnd('/') + "/");
    http.Timeout = TimeSpan.FromSeconds(100); // Netsis'te oturumun ilk yazması 20 saniyeyi bulabilir
});
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

if (FirmaDemo.Aktif) builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.MimeTypes = ["application/wasm", "application/javascript", "text/javascript", "text/css", "application/octet-stream"];
});
var app = builder.Build();
using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<Db>().HazirlaAsync();

if (FirmaDemo.Aktif) app.Use(FirmaDemo.Filtre);
if (FirmaDemo.Aktif) app.UseResponseCompression();
app.UseBlazorFrameworkFiles();
if (!FirmaDemo.Aktif) app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.UseRateLimiter();
app.MapWorkflowsApi();
if (!FirmaDemo.Aktif) {
app.UseWorkflows();
app.MapSatinAlma();
}
app.MapRazorComponents<App>().AddInteractiveServerRenderMode()
    .RequireAuthorization(p => p.AddAuthenticationSchemes(Kimlik.Sema).RequireAuthenticatedUser());
app.MapPost("/satinalma/cikis", async (HttpContext c) =>
{
    await c.SignOutAsync(Kimlik.Sema);
    return Results.LocalRedirect(Kimlik.GirisYolu);
});
if (string.IsNullOrWhiteSpace(netsis.Adres)) app.MapSahteNetsis();
if (app.Environment.IsDevelopment()) app.MapGet("/yerel-giris", (HttpContext c) => YerelGiris(c, giris));
app.MapFallbackToFile("index.html");

if (!FirmaDemo.Aktif) app.Lifetime.ApplicationStarted.Register(() => Console.WriteLine($"""

    ------------------------------------------------------------
      Satın alma ekranı : {adres}/satinalma/
      Akış çizim ekranı : {adres}/workflows/definitions
      Çizim ekranı girişi: {giris.KullaniciAdi} / {giris.Sifre}
      Satın alma yöneticisi ilk açılışta aynı şifreyle girer (örnekte: zeynep)
    ------------------------------------------------------------

    """));
app.Run();

// Çizim ekranının giriş formu dolu gelsin diye şifreyi verir. Canlı ortamda bu uç yoktur.
static IResult YerelGiris(HttpContext c, Giris giris)
{
    c.Response.Headers.CacheControl = "no-store";
    return Kimlik.YerelDeneme(c) ? Results.Ok(new { giris.KullaniciAdi, giris.Sifre }) : Results.NotFound();
}

/// <summary>Elsa hazır şifreyle gelmez. İlk açılışta bu bilgisayara özel bir şifre ve imza anahtarı üretilir.</summary>
record Giris(string KullaniciAdi, string Sifre, string ImzaAnahtari)
{
    public static Giris Oku(string dosya)
    {
        if (File.Exists(dosya)) return JsonSerializer.Deserialize<Giris>(File.ReadAllText(dosya))!;
        var yeni = new Giris("admin", RandomNumberGenerator.GetString("abcdefghjkmnpqrstuvwxyz23456789", 12), RandomNumberGenerator.GetHexString(64));
        File.WriteAllText(dosya, JsonSerializer.Serialize(yeni));
        return yeni;
    }
}
