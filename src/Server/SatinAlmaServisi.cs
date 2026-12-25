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

/// <summary>Belgeyi kaydeder, Elsa akışını başlatır ve verilen kararı akışa iletir.</summary>
public class SatinAlmaServisi(Db db, IWorkflowRuntime elsa, IWorkflowResumer devamEttirici)
{
    /// <summary>Talebi taslak olarak kaydeder, akış başlamaz. id verilirse var olan taslağı günceller.</summary>
    public async Task<int> TalepKaydetAsync(int kullaniciId, TalepIstegi i, int? id = null)
    {
        Kontrol(i.StokKodu, i.Miktar, i.BirimFiyat);
        if (string.IsNullOrWhiteSpace(i.Urun)) throw new KuralHatasi("Ürün adı yazın.");
        var belge = id is null
            ? db.Belgeler.Add(new Belge { Tur = BelgeTuru.Talep, AcanId = kullaniciId, StokKodu = "", Urun = "" }).Entity
            : await TaslakAsync(id.Value, kullaniciId, BelgeTuru.Talep);
        (belge.StokKodu, belge.Urun, belge.Miktar, belge.BirimFiyat, belge.Aciklama) =
            (i.StokKodu.Trim(), i.Urun.Trim(), i.Miktar, i.BirimFiyat, i.Aciklama);
        await db.SaveChangesAsync();
        return belge.Id;
    }

    /// <summary>Onaylanmış talebe teklifi taslak olarak kaydeder. Stok, ürün ve miktar talepten gelir.</summary>
    public async Task<int> TeklifKaydetAsync(int kullaniciId, int talepId, TeklifIstegi i, int? id = null)
    {
        var talep = await db.Belgeler.SingleOrDefaultAsync(b => b.Id == talepId && b.Tur == BelgeTuru.Talep)
                    ?? throw new KuralHatasi("Talep bulunamadı.");
        Kontrol(talep.StokKodu, talep.Miktar, i.BirimFiyat);
        if (string.IsNullOrWhiteSpace(i.CariKodu)) throw new KuralHatasi("Satıcının cari kodunu yazın.");
        Belge belge;
        if (id is null)
        {
            if (talep.Durum != BelgeDurumu.Onaylandi) throw new KuralHatasi("Yalnızca onaylanmış talebe teklif açılır.");
            if (!await db.Kullanicilar.AnyAsync(k => k.Id == kullaniciId && k.Rol == Roller.SatinAlmaUzmani))
                throw new KuralHatasi("Teklifi satın alma uzmanı açar.");
            if (await db.Belgeler.AnyAsync(b => b.TalepId == talepId && b.Durum != BelgeDurumu.Reddedildi && b.Durum != BelgeDurumu.AkisHatasi))
                throw new KuralHatasi("Bu talebin taslak, açık veya onaylanmış bir teklifi var.");
            belge = db.Belgeler.Add(new Belge
            {
                Tur = BelgeTuru.Teklif, TalepId = talepId, AcanId = kullaniciId,
                StokKodu = talep.StokKodu, Urun = talep.Urun, Miktar = talep.Miktar
            }).Entity;
        }
        else
        {
            belge = await TaslakAsync(id.Value, kullaniciId, BelgeTuru.Teklif);
            if (belge.TalepId != talepId) throw new KuralHatasi("Teklif bu talebe ait değil.");
        }
        (belge.CariKodu, belge.BirimFiyat, belge.Aciklama) = (i.CariKodu.Trim(), i.BirimFiyat, i.Aciklama);
        await db.SaveChangesAsync();
        return belge.Id;
    }

    public async Task TaslakSilAsync(int id, int kullaniciId)
    {
        db.Belgeler.Remove(await TaslakAsync(id, kullaniciId));
        await db.SaveChangesAsync();
    }

    /// <summary>Formu akışa bağlayan yer. Akışa yalnızca belge numarası verilir, gerisini akış belgeden okur.</summary>
    public async Task OnayaGonderAsync(int id, int kullaniciId)
    {
        var belge = await TaslakAsync(id, kullaniciId);
        var akis = await elsa.CreateClientAsync();

        // Düğmeye iki kez basılırsa akış bir kez başlar.
        var gonderildi = await db.Belgeler.Where(b => b.Id == id && b.Durum == BelgeDurumu.Taslak).ExecuteUpdateAsync(s => s
            .SetProperty(b => b.Durum, BelgeDurumu.Onayda).SetProperty(b => b.AkisId, akis.WorkflowInstanceId));
        if (gonderildi == 0) throw new KuralHatasi("Bu belge zaten onaya gönderilmiş.");

        db.Yaz(id, belge.Tur.ToString(), "Onaya gönderildi", kullaniciId);
        await db.SaveChangesAsync();
        try
        {
            await akis.CreateAndRunInstanceAsync(new CreateAndRunWorkflowInstanceRequest
            {
                // Her zaman yayındaki son çizim kullanılır. Başlamış akışlar kendi çizimleriyle biter.
                WorkflowDefinitionHandle = WorkflowDefinitionHandle.ByDefinitionId(HazirAkislar.AkisAdi(belge.Tur), VersionOptions.Published),
                Name = $"{belge.Tur} {belge.Id}: {belge.Urun}",
                CorrelationId = $"{belge.Tur}-{belge.Id}",
                Input = new Dictionary<string, object> { [SatinAlmaKutusu.BelgeIdGirdisi] = belge.Id }
            });
        }
        catch
        {
            // Akış hiç başlamadıysa (ör. yayından kaldırılmış) belge taslağa döner, tekrar gönderilebilir.
            var geriAlindi = await db.Belgeler.Where(b => b.Id == id && b.Durum == BelgeDurumu.Onayda && !db.Gorevler.Any(g => g.BelgeId == id))
                .ExecuteUpdateAsync(s => s.SetProperty(b => b.Durum, BelgeDurumu.Taslak).SetProperty(b => b.AkisId, (string?)null));
            if (geriAlindi > 0) await db.Gecmis.Where(g => g.BelgeId == id).ExecuteDeleteAsync();
            throw;
        }
    }

    private async Task<Belge> TaslakAsync(int id, int kullaniciId, BelgeTuru? tur = null)
    {
        var belge = await db.Belgeler.SingleOrDefaultAsync(b => b.Id == id && (tur == null || b.Tur == tur))
                    ?? throw new KuralHatasi("Belge bulunamadı.");
        if (belge.AcanId != kullaniciId) throw new KuralHatasi("Taslağı yalnızca açan kişi değiştirebilir veya gönderebilir.");
        if (belge.Durum != BelgeDurumu.Taslak) throw new KuralHatasi("Bu belge zaten onaya gönderilmiş.");
        return belge;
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
