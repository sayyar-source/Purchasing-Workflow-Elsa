using SatinAlma.Veri;

namespace SatinAlma.Ekranlar;

/// <summary>Giriş yapan kullanıcı ve ekranda ad göstermek için kullanıcı listesi. AnaDuzen doldurur.</summary>
public class Oturum
{
    public List<Kullanici> Kullanicilar { get; set; } = [];
    public int KullaniciId { get; set; }

    public Kullanici? Kullanici => Kullanicilar.FirstOrDefault(k => k.Id == KullaniciId);
    public bool Uzman => Kullanici?.Rol == Roller.SatinAlmaUzmani;
    public string Ad(int? id) => Kullanicilar.FirstOrDefault(k => k.Id == id)?.Ad ?? "";
}
