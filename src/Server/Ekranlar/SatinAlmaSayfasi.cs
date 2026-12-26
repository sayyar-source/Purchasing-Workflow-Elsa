using Microsoft.AspNetCore.Components;
using SatinAlma.Veri;

namespace SatinAlma.Ekranlar;

/// <summary>Ekranların ortak kısmı: düğmeleri kilitleyerek iş yapma, hatayı gösterme, kendiliğinden yenileme.</summary>
public abstract class SatinAlmaSayfasi : ComponentBase, IDisposable
{
    [Inject] protected Islem Islem { get; set; } = null!;
    [Inject] protected Oturum Oturum { get; set; } = null!;
    [Inject] protected NavigationManager Git { get; set; } = null!;
    [Inject] private ILogger<SatinAlmaSayfasi> Log { get; set; } = null!;

    protected string? Hata { get; set; }
    protected bool Mesgul { get; private set; }
    protected int Ben => Oturum.KullaniciId;
    private readonly CancellationTokenSource kapandi = new();

    /// <summary>İş sürerken düğmeler kilitlenir. İş kuralı hatası ekranda gösterilir.</summary>
    protected async Task Calistir(Func<Task> is_)
    {
        if (Mesgul) return;
        (Mesgul, Hata) = (true, null);
        try { await is_(); }
        catch (KuralHatasi e) { Hata = e.Message; }
        catch (Exception e)
        {
            Log.LogError(e, "İşlem tamamlanamadı");
            Hata = "İşlem tamamlanamadı. Komut penceresindeki hataya bakın.";
        }
        finally { Mesgul = false; }
    }

    /// <summary>Başkasının verdiği karar ve arka plandaki Netsis aktarımı ekrana yansısın diye sayfa açıkken tekrarlar.</summary>
    protected async void Yenile(Func<Task> yukle)
    {
        using var saat = new PeriodicTimer(TimeSpan.FromSeconds(2));
        try
        {
            while (await saat.WaitForNextTickAsync(kapandi.Token))
                if (!Mesgul) await InvokeAsync(async () => { await yukle(); StateHasChanged(); });
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Log.LogError(e, "Ekran yenilenemedi"); }
    }

    public void Dispose()
    {
        kapandi.Cancel();
        GC.SuppressFinalize(this);
    }

    public static string DurumAdi(BelgeDurumu d) => d switch
    {
        BelgeDurumu.Taslak => "Taslak",
        BelgeDurumu.Onayda => "Onay bekliyor",
        BelgeDurumu.Revizede => "Revizede",
        BelgeDurumu.NetsisAktariliyor => "Netsis'e aktarılıyor",
        BelgeDurumu.NetsisHatasi => "Netsis hatası",
        BelgeDurumu.Onaylandi => "Onaylandı",
        BelgeDurumu.Reddedildi => "Reddedildi",
        _ => "Akış hatası"
    };

    public static string Tl(decimal tutar) => tutar.ToString("C", System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));

    /// <summary>Miktarı gereksiz sıfırlar olmadan yazar, ör. 2 veya 1,5.</summary>
    public static string Sayi(decimal d) => d.ToString("#,0.####", System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));

    /// <summary>Sondaki sıfırları atar, sayı kutusunda 2.0 yerine 2 görünür.</summary>
    public static decimal Sade(decimal d) => d / 1.0000000000000000000000000000m;

    public static string FormAdresi(Belge b) => $"satinalma/{(b.Tur == BelgeTuru.Talep ? "talep" : "teklif")}/{b.Id}";
}
