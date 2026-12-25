using SatinAlma.Veri;

namespace SatinAlma.Ekranlar;

/// <summary>
/// Blazor Server'da sayfaya enjekte edilen DbContext sekme kapanana kadar yaşar: eski veri gösterir ve iki iş çakışınca hata verir.
/// Bu yüzden her iş kendi kapsamında çalışır. Formlar SatinAlmaServisi'ni doğrudan değil, bunun üzerinden çağırır.
/// </summary>
public class Islem(IServiceScopeFactory kapsamlar)
{
    public async Task<T> Yap<T>(Func<SatinAlmaServisi, Task<T>> is_)
    {
        await using var kapsam = kapsamlar.CreateAsyncScope();
        return await is_(kapsam.ServiceProvider.GetRequiredService<SatinAlmaServisi>());
    }

    public Task Yap(Func<SatinAlmaServisi, Task> is_) => Yap(async s => { await is_(s); return true; });

    public async Task<T> Oku<T>(Func<Db, Task<T>> sorgu)
    {
        await using var kapsam = kapsamlar.CreateAsyncScope();
        return await sorgu(kapsam.ServiceProvider.GetRequiredService<Db>());
    }
}
