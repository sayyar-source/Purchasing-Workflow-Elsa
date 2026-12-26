using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;

namespace SatinAlma.Veri;

public enum BelgeTuru { Talep, Teklif }
public enum BelgeDurumu { Taslak, Onayda, Revizede, NetsisAktariliyor, NetsisHatasi, Onaylandi, Reddedildi, AkisHatasi }
public enum GorevTuru { Onay, Revize, NetsisHatasi }

public static class Roller
{
    public const string Calisan = "Calisan", SatinAlmaUzmani = "SatinAlmaUzmani", SatinAlmaMuduru = "SatinAlmaMuduru",
        Mudur = "Mudur", UstYonetici = "UstYonetici";

    public static readonly Dictionary<string, string> Adlar = new()
    {
        [Calisan] = "Çalışan", [Mudur] = "Müdür", [SatinAlmaUzmani] = "Satın alma uzmanı",
        [SatinAlmaMuduru] = "Satın alma müdürü", [UstYonetici] = "Üst yönetici"
    };
}

public class Kullanici
{
    public int Id { get; set; }
    public required string Ad { get; set; }
    public required string Unvan { get; set; }
    public required string Rol { get; set; }
    public int? AmirId { get; set; }
    /// <summary>Giriş adı, küçük harfle saklanır.</summary>
    public string KullaniciAdi { get; set; } = "";
    /// <summary>Şifrenin geri çevrilemeyen özeti. Boşsa kullanıcı şifreyle giremez.</summary>
    [JsonIgnore] public string? SifreOzeti { get; set; }
    /// <summary>Kullanıcı tanımlama ekranını açabilir.</summary>
    public bool Yonetici { get; set; }
    /// <summary>Kapatılan kullanıcı giremez ve yeni onaylarda aday olmaz. Geçmişi durur.</summary>
    public bool Aktif { get; set; } = true;
}

/// <summary>Talep veya teklif. Taslakken akışı yoktur, onaya gönderilince başlar. Onay süreci Elsa'da yürür, burada yalnızca belge ve son durumu durur.</summary>
public class Belge
{
    public int Id { get; set; }
    public BelgeTuru Tur { get; set; }
    public int? TalepId { get; set; }
    public int AcanId { get; set; }
    /// <summary>Ürün satırları. Belgeyle birlikte her zaman yüklenir, sırası Sira alanındadır.</summary>
    public List<Kalem> Kalemler { get; set; } = [];
    public decimal Tutar => Kalemler.Sum(k => k.Tutar);
    /// <summary>Listelerde görünen kısa ad, ör. "Hidrolik pompa ve 2 kalem daha".</summary>
    public string Ozet => Kalemler.MinBy(k => k.Sira)?.Urun + (Kalemler.Count > 1 ? $" ve {Kalemler.Count - 1} kalem daha" : "");
    public DateOnly? TeslimTarihi { get; set; }
    public string? ProjeKodu { get; set; }
    /// <summary>Teklifte satıcının Netsis cari kodu.</summary>
    public string? CariKodu { get; set; }
    public string? Aciklama { get; set; }
    public BelgeDurumu Durum { get; set; }
    public string? AkisId { get; set; }
    /// <summary>İlk denemede üretilir, tekrar denemede aynısı gönderilir. Böylece ikinci belge oluşmaz.</summary>
    public string? NetsisNo { get; set; }
    public DateTime? NetsisTarihi { get; set; }
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
}

/// <summary>Talebin veya teklifin bir ürün satırı.</summary>
public class Kalem
{
    public int BelgeId { get; set; }
    /// <summary>1'den başlar. Teklifin satırları talebin satırlarıyla aynı sıradadır.</summary>
    public int Sira { get; set; }
    public required string Urun { get; set; }
    public required string StokKodu { get; set; }
    public decimal Miktar { get; set; }
    public required string Birim { get; set; }
    public decimal BirimFiyat { get; set; }
    public decimal Tutar => Math.Round(Miktar * BirimFiyat, 2, MidpointRounding.AwayFromZero);
}

/// <summary>Bir kullanıcıdan karar bekleyen adım. YerImiId, Elsa akışının durduğu noktadır (bookmark).</summary>
public class Gorev
{
    public int Id { get; set; }
    public int BelgeId { get; set; }
    public GorevTuru Tur { get; set; }
    public required string Ad { get; set; }
    public required string YerImiId { get; set; }
    /// <summary>Karar verebilecek kullanıcılar. İlk karar veren görevi kapatır.</summary>
    public List<int> Adaylar { get; set; } = [];
    public DateTime Acildi { get; set; } = DateTime.UtcNow;
    public DateTime? Kapandi { get; set; }
}

public class Gecmis
{
    public int Id { get; set; }
    public int BelgeId { get; set; }
    public required string Adim { get; set; }
    public required string Islem { get; set; }
    public int? KullaniciId { get; set; }
    public string? Not { get; set; }
    public DateTime Zaman { get; set; } = DateTime.UtcNow;
}

/// <summary>Yalnızca sahte Netsis servisinin tablosu. Gerçek Netsis'e bağlanınca kullanılmaz.</summary>
public class SahteNetsisBelge
{
    public int Id { get; set; }
    public int FaturaTip { get; set; }
    public required string No { get; set; }
    public required string CariKod { get; set; }
    public string? Aciklama { get; set; }
    public required string Govde { get; set; }
    public DateTime Zaman { get; set; } = DateTime.UtcNow;
}

public class Db(DbContextOptions<Db> options) : DbContext(options)
{
    public DbSet<Kullanici> Kullanicilar => Set<Kullanici>();
    public DbSet<Belge> Belgeler => Set<Belge>();
    public DbSet<Gorev> Gorevler => Set<Gorev>();
    public DbSet<Gecmis> Gecmis => Set<Gecmis>();
    public DbSet<SahteNetsisBelge> SahteNetsis => Set<SahteNetsisBelge>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Kullanici>().HasIndex(x => x.KullaniciAdi).IsUnique();
        b.Entity<Belge>().Property(x => x.Tur).HasConversion<string>();
        b.Entity<Belge>().Property(x => x.Durum).HasConversion<string>();
        b.Entity<Belge>().HasMany(x => x.Kalemler).WithOne().HasForeignKey(x => x.BelgeId);
        b.Entity<Belge>().Navigation(x => x.Kalemler).AutoInclude();
        b.Entity<Kalem>().ToTable("Kalemler").HasKey(x => new { x.BelgeId, x.Sira });
        b.Entity<Gorev>().Property(x => x.Tur).HasConversion<string>();
        b.Entity<Gorev>().HasIndex(x => x.YerImiId).IsUnique();
        b.Entity<SahteNetsisBelge>().HasIndex(x => new { x.FaturaTip, x.No, x.CariKod }).IsUnique();
    }

    public void Yaz(int belgeId, string adim, string islem, int? kullaniciId = null, string? not = null) =>
        Gecmis.Add(new Gecmis { BelgeId = belgeId, Adim = adim, Islem = islem, KullaniciId = kullaniciId, Not = not });

    /// <summary>Tabloları oluşturur. Önceki sürümlerde oluşmuş veritabanını veri silmeden yeniler.</summary>
    public async Task HazirlaAsync()
    {
        if (await Database.EnsureCreatedAsync()) return;
        if (!await AlanVarAsync("Kullanicilar", "KullaniciAdi")) await KullaniciGirisiEkleAsync();
        if (await AlanVarAsync("Belgeler", "StokKodu")) await KalemlereTasiAsync();
    }

    private Task<bool> AlanVarAsync(string tablo, string alan) =>
        Database.SqlQuery<string>($"SELECT name AS Value FROM pragma_table_info({tablo})").AnyAsync(a => a == alan);

    /// <summary>Tek ürünlü eski belgeleri, bir satırlı belge olarak Kalemler tablosuna taşır.</summary>
    private async Task KalemlereTasiAsync()
    {
        await using var islem = await Database.BeginTransactionAsync();
        await Database.ExecuteSqlRawAsync("""
            CREATE TABLE Kalemler (
                BelgeId INTEGER NOT NULL,
                Sira INTEGER NOT NULL,
                Urun TEXT NOT NULL,
                StokKodu TEXT NOT NULL,
                Miktar TEXT NOT NULL,
                Birim TEXT NOT NULL,
                BirimFiyat TEXT NOT NULL,
                CONSTRAINT PK_Kalemler PRIMARY KEY (BelgeId, Sira),
                CONSTRAINT FK_Kalemler_Belgeler_BelgeId FOREIGN KEY (BelgeId) REFERENCES Belgeler (Id) ON DELETE CASCADE
            );
            INSERT INTO Kalemler (BelgeId, Sira, Urun, StokKodu, Miktar, Birim, BirimFiyat)
                SELECT Id, 1, Urun, StokKodu, Miktar, 'Adet', BirimFiyat FROM Belgeler;
            ALTER TABLE Belgeler DROP COLUMN Urun;
            ALTER TABLE Belgeler DROP COLUMN StokKodu;
            ALTER TABLE Belgeler DROP COLUMN Miktar;
            ALTER TABLE Belgeler DROP COLUMN BirimFiyat;
            ALTER TABLE Belgeler ADD COLUMN TeslimTarihi TEXT NULL;
            ALTER TABLE Belgeler ADD COLUMN ProjeKodu TEXT NULL;
            """);
        await islem.CommitAsync();
    }

    private async Task KullaniciGirisiEkleAsync()
    {
        await using var islem = await Database.BeginTransactionAsync();
        await Database.ExecuteSqlRawAsync("""
            ALTER TABLE Kullanicilar ADD COLUMN KullaniciAdi TEXT NOT NULL DEFAULT '';
            ALTER TABLE Kullanicilar ADD COLUMN SifreOzeti TEXT NULL;
            ALTER TABLE Kullanicilar ADD COLUMN Yonetici INTEGER NOT NULL DEFAULT 0;
            ALTER TABLE Kullanicilar ADD COLUMN Aktif INTEGER NOT NULL DEFAULT 1;
            """);
        string[] adlar = ["ayse", "burak", "mehmet", "elif", "can", "murat", "zeynep"];
        foreach (var k in await Kullanicilar.OrderBy(k => k.Id).ToListAsync())
        {
            k.KullaniciAdi = k.Id <= adlar.Length ? adlar[k.Id - 1] : $"kullanici{k.Id}";
            k.Yonetici = k.Rol == Roller.UstYonetici;
        }
        await SaveChangesAsync();
        await Database.ExecuteSqlRawAsync("CREATE UNIQUE INDEX IX_Kullanicilar_KullaniciAdi ON Kullanicilar (KullaniciAdi)");
        await islem.CommitAsync();
    }
}
