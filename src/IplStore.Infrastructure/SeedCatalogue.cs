using IplStore.Application;
using IplStore.Domain;

namespace IplStore.Infrastructure;

public static class SeedCatalogue
{
    public static IReadOnlyList<Franchise> GetDefaultFranchises(DateTimeOffset nowUtc) =>
    [
        new Franchise { Id = "csk", Name = "Chennai Super Kings", Slug = "csk", IsActive = true, CreatedAtUtc = nowUtc },
        new Franchise { Id = "dc", Name = "Delhi Capitals", Slug = "dc", IsActive = true, CreatedAtUtc = nowUtc },
        new Franchise { Id = "gt", Name = "Gujarat Titans", Slug = "gt", IsActive = true, CreatedAtUtc = nowUtc },
        new Franchise { Id = "kkr", Name = "Kolkata Knight Riders", Slug = "kkr", IsActive = true, CreatedAtUtc = nowUtc },
        new Franchise { Id = "lsg", Name = "Lucknow Super Giants", Slug = "lsg", IsActive = true, CreatedAtUtc = nowUtc },
        new Franchise { Id = "mi", Name = "Mumbai Indians", Slug = "mi", IsActive = true, CreatedAtUtc = nowUtc },
        new Franchise { Id = "pbks", Name = "Punjab Kings", Slug = "pbks", IsActive = true, CreatedAtUtc = nowUtc },
        new Franchise { Id = "rr", Name = "Rajasthan Royals", Slug = "rr", IsActive = true, CreatedAtUtc = nowUtc },
        new Franchise { Id = "rcb", Name = "Royal Challengers Bengaluru", Slug = "rcb", IsActive = true, CreatedAtUtc = nowUtc },
        new Franchise { Id = "srh", Name = "Sunrisers Hyderabad", Slug = "srh", IsActive = true, CreatedAtUtc = nowUtc }
    ];

    public static IReadOnlyList<Product> GetDefaultProducts(DateTimeOffset nowUtc)
    {
        // Preserve the 6 original IDs/prices/stock for backwards-compatibility with v1/v2 tests.
        var products = new List<Product>
        {
            MakeProduct("mi-jersey", "mi", "MI Jersey", ProductType.Jersey, "Mumbai Indians", "Official Mumbai Indians 2026 match-day player edition jersey.", 1999.00m, 50, false, null, nowUtc),
            MakeProduct("csk-cap", "csk", "CSK Cap", ProductType.Cap, "Chennai Super Kings", "Official Chennai Super Kings embroidered yellow supporter cap.", 499.00m, 100, false, null, nowUtc),
            MakeProduct("rcb-flag", "rcb", "RCB Flag", ProductType.Flag, "Royal Challengers Bengaluru", "Large stadium supporter flag featuring the RCB crest.", 299.00m, 200, false, null, nowUtc),
            MakeProduct("kkr-signed-photo", "kkr", "KKR Signed Photo", ProductType.SignedPhotograph, "Kolkata Knight Riders", "Numbered limited-edition framed photograph signed by the KKR squad.", 4999.00m, 2, true, 2, nowUtc),
            MakeProduct("gt-jersey", "gt", "GT Jersey", ProductType.Jersey, "Gujarat Titans", "Official Gujarat Titans navy & gold replica fan jersey.", 1899.00m, 30, false, null, nowUtc),
            MakeProduct("rr-cap", "rr", "RR Cap", ProductType.Cap, "Rajasthan Royals", "Rajasthan Royals pink & royal blue supporter cap.", 549.00m, 40, false, null, nowUtc),
        };

        var franchises = GetDefaultFranchises(nowUtc);
        var templates = new (string Suffix, ProductType Type, string Desc, decimal Price, int Stock, bool Limited)[]
        {
            ("Jersey", ProductType.Jersey, "Official 2026 match-day supporter jersey.", 1799.00m, 45, false),
            ("Cap", ProductType.Cap, "Embroidered official team supporter cap.", 499.00m, 80, false),
            ("Flag", ProductType.Flag, "Stadium supporter waving flag.", 299.00m, 120, false),
            ("Signed Photo", ProductType.SignedPhotograph, "Limited-edition squad-signed framed photograph.", 4499.00m, 5, true),
            ("Training Hoodie", ProductType.Other, "Official team warm-up fleece hoodie.", 2499.00m, 25, false),
        };

        foreach (var f in franchises)
        {
            var code = f.Id.ToUpperInvariant();
            foreach (var tpl in templates)
            {
                var slug = tpl.Suffix.ToLowerInvariant().Replace(' ', '-');
                var id = $"{f.Id}-{slug}";
                if (products.Any(p => p.Id == id)) continue;

                products.Add(MakeProduct(
                    id,
                    f.Id,
                    $"{code} {tpl.Suffix}",
                    tpl.Type,
                    f.Name,
                    $"{f.Name} — {tpl.Desc}",
                    tpl.Price,
                    tpl.Stock,
                    tpl.Limited,
                    tpl.Limited ? tpl.Stock : null,
                    nowUtc));
            }
        }

        return products;
    }

    private static Product MakeProduct(
        string id,
        string tenantId,
        string name,
        ProductType type,
        string franchise,
        string description,
        decimal priceInr,
        int stock,
        bool isLimited,
        int? editionSize,
        DateTimeOffset nowUtc) => new()
        {
            Id = id,
            TenantId = tenantId,
            Name = name,
            NameLower = name.ToLowerInvariant(),
            Type = type,
            Franchise = franchise,
            Description = description,
            PriceInr = priceInr,
            StockQuantity = stock,
            IsLimitedEdition = isLimited,
            EditionSize = editionSize,
            UpdatedAtUtc = nowUtc
        };

    public static IReadOnlyList<AppUser> GetDefaultUsers(DateTimeOffset nowUtc, IPasswordHasher hasher)
    {
        var users = new List<AppUser>
        {
            new()
            {
                Id = "super-admin",
                Email = "superadmin@iplstore.in",
                EmailLower = "superadmin@iplstore.in",
                FullName = "Platform Super Admin",
                PasswordHash = hasher.Hash("Super@123"),
                Role = UserRole.SuperAdmin,
                IsActive = true,
                CreatedAtUtc = nowUtc
            },
            new()
            {
                Id = "ajit-pandit",
                Email = "ajit.pandit@iplstore.in",
                EmailLower = "ajit.pandit@iplstore.in",
                FullName = "Ajit Pandit",
                PasswordHash = hasher.Hash("Shopper@123"),
                Role = UserRole.Shopper,
                IsActive = true,
                Addresses =
                [
                    new DeliveryAddress
                    {
                        Id = "addr-ajit-1",
                        Label = "Home",
                        RecipientName = "Ajit Pandit",
                        Phone = "+91-9876543210",
                        Line1 = "42 Marine Drive, Churchgate",
                        City = "Mumbai",
                        State = "Maharashtra",
                        PostalCode = "400020",
                        Country = "India",
                        IsDefault = true
                    }
                ],
                CreatedAtUtc = nowUtc
            },
            new()
            {
                Id = "keshav-pandit",
                Email = "keshav.pandit@iplstore.in",
                EmailLower = "keshav.pandit@iplstore.in",
                FullName = "Keshav Pandit",
                PasswordHash = hasher.Hash("Shopper@123"),
                Role = UserRole.Shopper,
                IsActive = true,
                Addresses =
                [
                    new DeliveryAddress
                    {
                        Id = "addr-keshav-1",
                        Label = "Home",
                        RecipientName = "Keshav Pandit",
                        Phone = "+91-9811122233",
                        Line1 = "18 Anna Salai, Teynampet",
                        City = "Chennai",
                        State = "Tamil Nadu",
                        PostalCode = "600018",
                        Country = "India",
                        IsDefault = true
                    }
                ],
                CreatedAtUtc = nowUtc
            }
        };

        foreach (var f in GetDefaultFranchises(nowUtc))
        {
            users.Add(new AppUser
            {
                Id = $"{f.Id}-admin",
                Email = $"{f.Id}.admin@iplstore.in",
                EmailLower = $"{f.Id}.admin@iplstore.in",
                FullName = $"{f.Id.ToUpperInvariant()} Franchise Manager",
                PasswordHash = hasher.Hash("Franchise@123"),
                Role = UserRole.FranchiseAdmin,
                TenantId = f.Id,
                IsActive = true,
                CreatedAtUtc = nowUtc
            });
        }

        return users;
    }
}
