using SatinAlma.Veri;

namespace SatinAlma.Ekranlar;

/// <summary>
/// Örnekte kullanıcı sağ üstteki listeden seçilir. Gerçek projede KullaniciId, giriş yapan kullanıcıdan
/// (AuthenticationStateProvider) gelmelidir.
/// </summary>
public class Oturum
{
    public List<Kullanici> Kullanicilar { get; set; } = [];
    public int KullaniciId { get; set; } = 1;

    public bool Uzman => Kullanicilar.Any(k => k.Id == KullaniciId && k.Rol == Roller.SatinAlmaUzmani);
    public string Ad(int? id) => Kullanicilar.FirstOrDefault(k => k.Id == id)?.Ad ?? "";
}
