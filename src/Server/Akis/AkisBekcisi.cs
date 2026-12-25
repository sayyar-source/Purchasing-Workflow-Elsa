using Elsa.Mediator.Contracts;
using Elsa.Workflows;
using Elsa.Workflows.Notifications;
using Microsoft.EntityFrameworkCore;
using SatinAlma.Veri;

namespace SatinAlma.Akis;

/// <summary>
/// Akış hata alırsa ya da bir oku bağlı olmadığı için sonuçsuz biterse belge "Onayda" görünüp unutulmasın diye
/// durumu "Akış hatası" yapar.
/// </summary>
public class AkisBekcisi(Db db) : INotificationHandler<WorkflowExecuted>
{
    private static readonly BelgeDurumu[] Biten = [BelgeDurumu.Onaylandi, BelgeDurumu.Reddedildi, BelgeDurumu.AkisHatasi];

    public async Task HandleAsync(WorkflowExecuted olay, CancellationToken ct)
    {
        var hatali = olay.WorkflowState.SubStatus == WorkflowSubStatus.Faulted || olay.WorkflowState.Incidents.Count > 0;
        if (!hatali && olay.WorkflowState.Status != WorkflowStatus.Finished) return;
        if (!olay.WorkflowExecutionContext.Properties.TryGetValue(SatinAlmaKutusu.BelgeIdGirdisi, out var id)
            && !olay.WorkflowExecutionContext.Input.TryGetValue(SatinAlmaKutusu.BelgeIdGirdisi, out id)) return;

        var belgeId = Convert.ToInt32(id!.ToString());
        db.ChangeTracker.Clear(); // yarım kalmış değişiklikler kaydedilmesin
        var belge = await db.Belgeler.SingleOrDefaultAsync(b => b.Id == belgeId, ct);
        if (belge is null || Biten.Contains(belge.Durum)) return;

        belge.Durum = BelgeDurumu.AkisHatasi;
        db.Yaz(belgeId, "Akış durdu", "Hata", not: olay.WorkflowState.Incidents.LastOrDefault()?.Message
            ?? "Akış \"Belge sonucu\" kutusuna ulaşmadan bitti. Çizimde bağlanmamış bir ok var.");
        await db.SaveChangesAsync(ct);
    }
}
