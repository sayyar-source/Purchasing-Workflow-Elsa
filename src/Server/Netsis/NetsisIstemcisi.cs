using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using SatinAlma.Veri;

namespace SatinAlma.Netsis;

public class NetsisAyarlari
{
    /// <summary>Netsis REST adresi, ör. http://sunucu:7070/. Boşsa uygulamanın içindeki sahte servis kullanılır.</summary>
    public string? Adres { get; set; }
    /// <summary>Satın alma talebinde kullanılacak cari kod.</summary>
    public string TalepCariKodu { get; set; } = "";
    public int DepoKodu { get; set; } = 1;
    public string KullaniciAdi { get; set; } = "";
    public string Sifre { get; set; } = "";
    public string Sirket { get; set; } = "";
    public string SubeKodu { get; set; } = "0";
    public string DbKullanici { get; set; } = "";
    public string DbSifre { get; set; } = "";
}

/// <summary>Belgeyi Netsis REST servisine (api/v2/ItemSlips) yazar.</summary>
public class NetsisIstemcisi(HttpClient http, NetsisAyarlari ayar, ILogger<NetsisIstemcisi> log)
{
    private const int SaticiSiparisi = 6, AlisTalebi = 12; // TFaturaTip
    // Netsis aynı kullanıcının ikinci oturumunda ilkini düşürür, bu yüzden aktarımlar sırayla yapılır.
    private static readonly SemaphoreSlim Sira = new(1, 1);

    // Boş bırakılan teslim tarihi ve proje kodu hiç gönderilmez.
    private static readonly JsonSerializerOptions Bicim = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    /// <returns>Başarılıysa null, değilse kullanıcıya gösterilecek hata.</returns>
    public async Task<string?> YazAsync(Belge belge, CancellationToken ct)
    {
        await Sira.WaitAsync(ct);
        try
        {
            await OturumAcAsync(ct);
            try
            {
                return await GonderAsync(belge, ct);
            }
            finally
            {
                try { await http.GetAsync("api/v2/revoke", CancellationToken.None); }
                catch (HttpRequestException e) { log.LogWarning(e, "Netsis oturumu kapatılamadı."); }
            }
        }
        catch (Exception e) when (e is HttpRequestException or JsonException
                                  || e is OperationCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(e, "Netsis'e aktarılamadı: belge {BelgeId}", belge.Id);
            return "Netsis servisine ulaşılamadı veya beklenmeyen bir yanıt geldi.";
        }
        finally { Sira.Release(); }
    }

    private async Task<string?> GonderAsync(Belge belge, CancellationToken ct)
    {
        var tip = belge.Tur == BelgeTuru.Talep ? AlisTalebi : SaticiSiparisi;
        var cari = belge.CariKodu ?? ayar.TalepCariKodu;
        var teslim = belge.TeslimTarihi?.ToString("yyyy-MM-dd");
        var referans = $"WEB-{belge.Id}"; // Netsis ACIKLAMA alanı 20 karakterdir
        var yanit = await Oku(await http.PostAsJsonAsync("api/v2/ItemSlips", new
        {
            FaturaTip = tip,
            KayitliNumaraOtomatikGuncellensin = false, // true olursa tekrar deneme ikinci belge üretir
            FatUst = new
            {
                Tip = tip, TIPI = 2, CariKod = cari, FATIRS_NO = belge.NetsisNo,
                Tarih = belge.NetsisTarihi!.Value.ToString("yyyy-MM-dd"), ACIKLAMA = referans,
                SIPARIS_TEST = teslim, Proje_Kodu = belge.ProjeKodu
            },
            // Birim gönderilmez, Netsis miktarı stok kartının 1. ölçü birimiyle alır.
            Kalems = belge.Kalemler.OrderBy(k => k.Sira).Select(k => new
            {
                k.StokKodu, STra_GCMIK = k.Miktar, STra_BF = k.BirimFiyat, DEPO_KODU = ayar.DepoKodu,
                STra_testar = teslim, belge.ProjeKodu
            })
        }, Bicim, ct), ct);

        // Netsis iş kuralı hatasında da HTTP 200 döner, sonuç IsSuccessful alanındadır.
        if (yanit["IsSuccessful"]?.GetValue<bool>() == true) return null;
        var hata = yanit["ErrorDesc"]?.ToString() ?? "Netsis hata açıklaması göndermedi.";
        if (!hata.Contains("Hata Kodu : 402")) return hata;

        // 402: bu numara zaten var. Önceki denemede yazılmış olabilir, aynı belgeyse başarılı say.
        var kayitli = await Oku(await http.GetAsync($"api/v2/ItemSlips/{tip};{belge.NetsisNo};{Uri.EscapeDataString(cari)}", ct), ct);
        var ust = kayitli["Data"] is JsonObject data ? data["FatUst"] : null;
        return (ust?["ACIKLAMA"] ?? ust?["Aciklama"])?.ToString() == referans ? null : hata;
    }

    private async Task OturumAcAsync(CancellationToken ct)
    {
        var yanit = await http.PostAsync("api/v2/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "password", ["branchcode"] = ayar.SubeKodu, ["username"] = ayar.KullaniciAdi, ["password"] = ayar.Sifre,
            ["dbname"] = ayar.Sirket, ["dbuser"] = ayar.DbKullanici, ["dbpassword"] = ayar.DbSifre, ["dbtype"] = "0"
        }), ct);
        // Token yanıtı şifreyi düz metin içerir, asla loglanmamalı.
        var token = (await Oku(yanit, ct))["access_token"]?.ToString() ?? throw new HttpRequestException("Netsis oturumu açılamadı.");
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    private static async Task<JsonNode> Oku(HttpResponseMessage yanit, CancellationToken ct)
    {
        yanit.EnsureSuccessStatusCode();
        return await yanit.Content.ReadFromJsonAsync<JsonNode>(ct) ?? throw new HttpRequestException("Netsis boş yanıt döndürdü.");
    }
}
