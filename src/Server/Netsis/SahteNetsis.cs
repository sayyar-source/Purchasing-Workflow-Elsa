using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SatinAlma.Veri;

namespace SatinAlma.Netsis;

/// <summary>
/// Netsis kurulu olmadan denemek için ItemSlips servisinin küçük bir taklidi.
/// Gerçek Netsis gibi iş kuralı hatasında HTTP 200 döner, aynı numarayı ikinci kez kabul etmez.
/// </summary>
public static class SahteNetsis
{
    private static volatile bool _acik = true;
    public static bool Acik { get => _acik; set => _acik = value; }

    public static void MapSahteNetsis(this WebApplication app)
    {
        app.MapGet("/api/sahte-netsis", async (Db db) => new
        {
            Acik = _acik,
            Belgeler = await db.SahteNetsis.OrderByDescending(x => x.Id).ToListAsync()
        });
        app.MapPost("/api/sahte-netsis/{durum}", (string durum) => { _acik = durum == "ac"; return Results.NoContent(); });

        var api = app.MapGroup("/sahte-netsis/api/v2").DisableAntiforgery();
        api.AddEndpointFilter(async (c, next) => _acik ? await next(c) : Results.StatusCode(503));
        api.MapPost("/token", () => new { access_token = "sahte", token_type = "bearer", expires_in = 1199 });
        api.MapGet("/revoke", () => Basarili(null));
        api.MapPost("/ItemSlips", async (JsonObject govde, Db db) =>
        {
            var ust = govde["FatUst"]!;
            var no = ust["FATIRS_NO"]?.ToString() ?? "";
            var cari = ust["CariKod"]?.ToString() ?? "";
            var tip = govde["FaturaTip"]!.GetValue<int>();
            if (no.Length != 15) return Hatali(700, "Belge numarası 15 karakter olmalıdır.");
            if (!cari.StartsWith("320-")) return Hatali(500, $"{cari} için cari kod bulunamadı");
            var gecersiz = govde["Kalems"]!.AsArray().Select(k => k!["StokKodu"]!.ToString()).FirstOrDefault(s => !s.StartsWith("STK"));
            if (gecersiz is not null) return Hatali(203, $"Kalem :{gecersiz} Geçersiz kalem bilgisi");
            if (await db.SahteNetsis.AnyAsync(x => x.FaturaTip == tip && x.No == no && x.CariKod == cari))
                return Hatali(402, $"{no} Nolu Evrak Daha önceden kaydedilmiş");
            db.SahteNetsis.Add(new SahteNetsisBelge
            {
                FaturaTip = tip, No = no, CariKod = cari, Aciklama = ust["ACIKLAMA"]?.ToString(), Govde = govde.ToJsonString()
            });
            await db.SaveChangesAsync();
            return Basarili(govde.DeepClone());
        });
        api.MapGet("/ItemSlips/{anahtar}", async (string anahtar, Db db) =>
        {
            var p = anahtar.Split(';');
            var belge = p.Length == 3 && int.TryParse(p[0], out var tip)
                ? await db.SahteNetsis.SingleOrDefaultAsync(x => x.FaturaTip == tip && x.No == p[1] && x.CariKod == p[2]) : null;
            return belge is null ? Hatali(401, "İlgili başlık kaydı bulunamadı") : Basarili(JsonNode.Parse(belge.Govde));
        });
    }

    private static IResult Basarili(JsonNode? data) =>
        Results.Json(new JsonObject { ["IsSuccessful"] = true, ["Data"] = data });

    private static IResult Hatali(int kod, string mesaj) =>
        Results.Json(new JsonObject { ["IsSuccessful"] = false, ["ErrorCode"] = "101", ["ErrorDesc"] = $"Hata Kodu : {kod} {mesaj}" });
}
