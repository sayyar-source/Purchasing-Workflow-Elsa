using Elsa.Workflows.Models;
using Elsa.Workflows.Runtime;
using Elsa.Workflows.Runtime.Messages;
using Elsa.Common.Models;
using Microsoft.EntityFrameworkCore;
using SatinAlma.Akis;
using SatinAlma.Veri;

namespace SatinAlma;

public class KuralHatasi(string mesaj) : Exception(mesaj);

public record TalepIstegi(string StokKodu, string Urun, int Miktar, decimal BirimFiyat, string? Aciklama);
public record TeklifIstegi(string CariKodu, decimal BirimFiyat, string? Aciklama);
public record KararIstegi(string Karar, string? Not, DuzeltmeIstegi? Duzeltme);
public record DuzeltmeIstegi(string StokKodu, int Miktar, decimal BirimFiyat, string? CariKodu, string? Aciklama);

/// <summary>Belgeyi açar, Elsa akışını başlatır ve verilen kararı akışa iletir.</summary>
public class SatinAlmaServisi(Db db, IWorkflowRuntime elsa, IWorkflowResumer devamEttirici)
{
    public async Task<int> TalepAcAsync(int kullaniciId, TalepIstegi i)
    {
        Kontrol(i.StokKodu, i.Miktar, i.BirimFiyat);
        if (string.IsNullOrWhiteSpace(i.Urun)) throw new KuralHatasi("Ürün adı yazın.");
        return await BaslatAsync(new Belge
        {
            Tur = BelgeTuru.Talep, AcanId = kullaniciId, StokKodu = i.StokKodu.Trim(), Urun = i.Urun.Trim(),
            Miktar = i.Miktar, BirimFiyat = i.BirimFiyat, Aciklama = i.Aciklama
        });
    }

    public async Task<int> TeklifAcAsync(int kullaniciId, int talepId, TeklifIstegi i)
    {
        var talep = await db.Belgeler.SingleOrDefaultAsync(b => b.Id == talepId && b.Tur == BelgeTuru.Talep)
                    ?? throw new KuralHatasi("Talep bulunamadı.");
        if (talep.Durum != BelgeDurumu.Onaylandi) throw new KuralHatasi("Yalnızca onaylanmış talebe teklif açılır.");
        if (!await db.Kullanicilar.AnyAsync(k => k.Id == kullaniciId && k.Rol == Roller.SatinAlmaUzmani))
            throw new KuralHatasi("Teklifi satın alma uzmanı açar.");
        if (await db.Belgeler.AnyAsync(b => b.TalepId == talepId && b.Durum != BelgeDurumu.Reddedildi && b.Durum != BelgeDurumu.AkisHatasi))
            throw new KuralHatasi("Bu talebin açık veya onaylanmış bir teklifi var.");
        Kontrol(talep.StokKodu, talep.Miktar, i.BirimFiyat);
        if (string.IsNullOrWhiteSpace(i.CariKodu)) throw new KuralHatasi("Satıcının cari kodunu yazın.");
        return await BaslatAsync(new Belge
        {
            Tur = BelgeTuru.Teklif, TalepId = talepId, AcanId = kullaniciId, StokKodu = talep.StokKodu, Urun = talep.Urun,
            Miktar = talep.Miktar, BirimFiyat = i.BirimFiyat, CariKodu = i.CariKodu.Trim(), Aciklama = i.Aciklama
        });
    }

    private async Task<int> BaslatAsync(Belge belge)
    {
        db.Belgeler.Add(belge);
        await db.SaveChangesAsync();
        db.Yaz(belge.Id, belge.Tur == BelgeTuru.Talep ? "Talep açıldı" : "Teklif açıldı", "Açıldı", belge.AcanId);
        var akis = await elsa.CreateClientAsync();
        belge.AkisId = akis.WorkflowInstanceId;
        await db.SaveChangesAsync();
        await akis.CreateAndRunInstanceAsync(new CreateAndRunWorkflowInstanceRequest
        {
            // Her zaman yayındaki son çizim kullanılır. Başlamış akışlar kendi çizimleriyle biter.
            WorkflowDefinitionHandle = WorkflowDefinitionHandle.ByDefinitionId(HazirAkislar.AkisAdi(belge.Tur), VersionOptions.Published),
            Name = $"{belge.Tur} {belge.Id}: {belge.Urun}",
            CorrelationId = $"{belge.Tur}-{belge.Id}",
            Input = new Dictionary<string, object> { [SatinAlmaKutusu.BelgeIdGirdisi] = belge.Id }
        });
        return belge.Id;
    }

    public async Task KararVerAsync(int gorevId, int kullaniciId, KararIstegi i)
    {
        var gorev = await db.Gorevler.SingleOrDefaultAsync(g => g.Id == gorevId) ?? throw new KuralHatasi("Görev bulunamadı.");
        if (!gorev.Adaylar.Contains(kullaniciId)) throw new KuralHatasi("Bu adımda karar verme yetkiniz yok.");
        string[] izinli = gorev.Tur switch
        {
            GorevTuru.Onay => [Onay.Onayla, Onay.Reddet, Onay.Revize],
            GorevTuru.Revize => [RevizeBekle.TekrarGonderildi],
            _ => [NetsisHatasiBekle.TekrarDene, NetsisHatasiBekle.Vazgec]
        };
        if (!izinli.Contains(i.Karar)) throw new KuralHatasi("Bu adımda bu karar verilemez.");
        if (i.Karar is Onay.Reddet or Onay.Revize && string.IsNullOrWhiteSpace(i.Not))
            throw new KuralHatasi("Reddetme ve revize için açıklama yazın.");
        if (i.Duzeltme is not null && gorev.Tur == GorevTuru.Onay) throw new KuralHatasi("Onay adımında belge değiştirilemez.");
        if (i.Duzeltme is { } d) Kontrol(d.StokKodu, d.Miktar, d.BirimFiyat);

        // İki kişi aynı anda karar verirse yalnızca biri görevi kapatabilir.
        var kapandi = await db.Gorevler.Where(g => g.Id == gorevId && g.Kapandi == null)
            .ExecuteUpdateAsync(s => s.SetProperty(g => g.Kapandi, DateTime.UtcNow));
        if (kapandi == 0) throw new KuralHatasi("Bu adımda karar zaten verilmiş.");

        if (i.Duzeltme is { } yeni)
        {
            var belge = await db.Belgeler.SingleAsync(b => b.Id == gorev.BelgeId);
            belge.StokKodu = yeni.StokKodu.Trim();
            if (belge.Tur == BelgeTuru.Teklif && !string.IsNullOrWhiteSpace(yeni.CariKodu)) belge.CariKodu = yeni.CariKodu.Trim();
            // Netsis hatasında yalnızca kodlar düzeltilir. Miktar ve fiyat onaylandığı gibi kalır.
            if (gorev.Tur == GorevTuru.Revize)
                (belge.Miktar, belge.BirimFiyat, belge.Aciklama) = (yeni.Miktar, yeni.BirimFiyat, yeni.Aciklama);
        }
        db.Yaz(gorev.BelgeId, gorev.Ad, i.Karar, kullaniciId, i.Not);
        await db.SaveChangesAsync();

        var sonuc = await devamEttirici.ResumeAsync(gorev.YerImiId, new Dictionary<string, object> { [SatinAlmaKutusu.KararGirdisi] = i.Karar });
        if (sonuc is null) throw new InvalidOperationException($"Akış devam ettirilemedi: görev {gorevId}.");
    }

    private static void Kontrol(string stokKodu, int miktar, decimal fiyat)
    {
        if (string.IsNullOrWhiteSpace(stokKodu)) throw new KuralHatasi("Stok kodunu yazın.");
        if (miktar <= 0 || fiyat <= 0) throw new KuralHatasi("Miktar ve fiyat sıfırdan büyük olmalı.");
    }
}
