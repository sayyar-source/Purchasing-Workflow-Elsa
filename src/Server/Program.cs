using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Elsa.Extensions;
using Elsa.Persistence.EFCore.Extensions;
using Elsa.Persistence.EFCore.Modules.Identity;
using Elsa.Persistence.EFCore.Modules.Management;
using Elsa.Persistence.EFCore.Modules.Runtime;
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
builder.WebHost.UseUrls(adres);

// Veritabanları ve çizim ekranının giriş bilgisi bu klasördedir. Baştan başlamak için klasörü silin.
var klasor = Directory.CreateDirectory(Path.Combine(builder.Environment.ContentRootPath, "veriler")).FullName;
var giris = Giris.Oku(Path.Combine(klasor, "giris.json"));
var elsaDb = $"Data Source={Path.Combine(klasor, "elsa.db")};Cache=Shared";

builder.Services.AddElsa(elsa => elsa
    .UseIdentity(identity =>
    {
        identity.TokenOptions += o => o.SigningKey = giris.ImzaAnahtari;
        identity.UseEntityFrameworkCore(ef => ef.UseSqlite(elsaDb));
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

var netsis = builder.Configuration.GetSection("Netsis").Get<NetsisAyarlari>() ?? new();
builder.Services.AddSingleton(netsis);
builder.Services.AddHttpClient<NetsisIstemcisi>(http =>
{
    http.BaseAddress = new Uri(string.IsNullOrWhiteSpace(netsis.Adres) ? $"{adres}/sahte-netsis/" : netsis.Adres.TrimEnd('/') + "/");
    http.Timeout = TimeSpan.FromSeconds(100); // Netsis'te oturumun ilk yazması 20 saniyeyi bulabilir
});
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();
using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<Db>().Database.EnsureCreatedAsync();

app.UseBlazorFrameworkFiles();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.MapWorkflowsApi();
app.UseWorkflows();
app.MapSatinAlma();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
if (string.IsNullOrWhiteSpace(netsis.Adres)) app.MapSahteNetsis();
if (app.Environment.IsDevelopment()) app.MapGet("/yerel-giris", (HttpContext c) => YerelGiris(c, giris));
app.MapFallbackToFile("index.html");

app.Lifetime.ApplicationStarted.Register(() => Console.WriteLine($"""

    ------------------------------------------------------------
      Satın alma ekranı : {adres}/satinalma/
      Akış çizim ekranı : {adres}/workflows/definitions
      Çizim ekranı girişi: {giris.KullaniciAdi} / {giris.Sifre}
    ------------------------------------------------------------

    """));
app.Run();

// Çizim ekranının giriş formu dolu gelsin diye şifreyi verir. Yalnızca geliştirme ortamında ve isteği yapan bu bilgisayarsa çalışır.
static IResult YerelGiris(HttpContext c, Giris giris)
{
    c.Response.Headers.CacheControl = "no-store";
    var yerel = c.Connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip)
        && c.Request.Host.Host is "localhost" or "127.0.0.1"
        && !c.Request.Headers.Keys.Any(k => k is "Forwarded" || k.StartsWith("X-Forwarded-", StringComparison.OrdinalIgnoreCase));
    return yerel ? Results.Ok(new { giris.KullaniciAdi, giris.Sifre }) : Results.NotFound();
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
