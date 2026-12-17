using IplStore.Application;
using IplStore.Domain;

namespace IplStore.Infrastructure;

public static class SeedCatalogue
{
    public static IReadOnlyList<Franchise> GetDefaultFranchises(DateTimeOffset nowUtc) =>
    [
        new Franchise { Id = "mi", Name = "Mumbai Indians", Slug = "mi", IsActive = true, CreatedAtUtc = nowUtc },
        new Franchise { Id = "csk", Name = "Chennai Super Kings", Slug = "csk", IsActive = true, CreatedAtUtc = nowUtc },
        new Franchise { Id = "rcb", Name = "Royal Challengers Bengaluru", Slug = "rcb", IsActive = true, CreatedAtUtc = nowUtc },
        new Franchise { Id = "kkr", Name = "Kolkata Knight Riders", Slug = "kkr", IsActive = true, CreatedAtUtc = nowUtc },
        new Franchise { Id = "gt", Name = "Gujarat Titans", Slug = "gt", IsActive = true, CreatedAtUtc = nowUtc },
        new Franchise { Id = "rr", Name = "Rajasthan Royals", Slug = "rr", IsActive = true, CreatedAtUtc = nowUtc }
    ];

    public static IReadOnlyList<Product> GetDefaultProducts(DateTimeOffset nowUtc) =>
    [
        new Product
        {
            Id = "mi-jersey",
            TenantId = "mi",
            Name = "MI Jersey",
            NameLower = "mi jersey",
            Type = ProductType.Jersey,
            Franchise = "Mumbai Indians",
            Description = "Official Mumbai Indians 2026 match-day player edition jersey in breathable moisture-wicking fabric.",
            PriceInr = 1999.00m,
            StockQuantity = 50,
            IsLimitedEdition = false,
            UpdatedAtUtc = nowUtc
        },
        new Product
        {
            Id = "csk-cap",
            TenantId = "csk",
            Name = "CSK Cap",
            NameLower = "csk cap",
            Type = ProductType.Cap,
            Franchise = "Chennai Super Kings",
            Description = "Official Chennai Super Kings embroidered yellow supporter cap with adjustable strap.",
            PriceInr = 499.00m,
            StockQuantity = 100,
            IsLimitedEdition = false,
            UpdatedAtUtc = nowUtc
        },
        new Product
        {
            Id = "rcb-flag",
            TenantId = "rcb",
            Name = "RCB Flag",
            NameLower = "rcb flag",
            Type = ProductType.Flag,
            Franchise = "Royal Challengers Bengaluru",
            Description = "Large stadium supporter flag featuring the Royal Challengers Bengaluru crest.",
            PriceInr = 299.00m,
            StockQuantity = 200,
            IsLimitedEdition = false,
            UpdatedAtUtc = nowUtc
        },
        new Product
        {
            Id = "kkr-signed-photo",
            TenantId = "kkr",
            Name = "KKR Signed Photo",
            NameLower = "kkr signed photo",
            Type = ProductType.SignedPhotograph,
            Franchise = "Kolkata Knight Riders",
            Description = "Numbered limited-edition framed photograph signed by the Kolkata Knight Riders squad.",
            PriceInr = 4999.00m,
            StockQuantity = 2,
            IsLimitedEdition = true,
            EditionSize = 2,
            UpdatedAtUtc = nowUtc
        },
        new Product
        {
            Id = "gt-jersey",
            TenantId = "gt",
            Name = "GT Jersey",
            NameLower = "gt jersey",
            Type = ProductType.Jersey,
            Franchise = "Gujarat Titans",
            Description = "Official Gujarat Titans navy & gold replica fan jersey.",
            PriceInr = 1899.00m,
            StockQuantity = 30,
            IsLimitedEdition = false,
            UpdatedAtUtc = nowUtc
        },
        new Product
        {
            Id = "rr-cap",
            TenantId = "rr",
            Name = "RR Cap",
            NameLower = "rr cap",
            Type = ProductType.Cap,
            Franchise = "Rajasthan Royals",
            Description = "Rajasthan Royals pink & royal blue supporter cap.",
            PriceInr = 549.00m,
            StockQuantity = 40,
            IsLimitedEdition = false,
            UpdatedAtUtc = nowUtc
        }
    ];

    public static IReadOnlyList<AppUser> GetDefaultUsers(DateTimeOffset nowUtc, IPasswordHasher hasher) =>
    [
        new AppUser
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
        new AppUser
        {
            Id = "mi-admin",
            Email = "mi.admin@iplstore.in",
            EmailLower = "mi.admin@iplstore.in",
            FullName = "MI Franchise Manager",
            PasswordHash = hasher.Hash("Franchise@123"),
            Role = UserRole.FranchiseAdmin,
            TenantId = "mi",
            IsActive = true,
            CreatedAtUtc = nowUtc
        },
        new AppUser
        {
            Id = "csk-admin",
            Email = "csk.admin@iplstore.in",
            EmailLower = "csk.admin@iplstore.in",
            FullName = "CSK Franchise Manager",
            PasswordHash = hasher.Hash("Franchise@123"),
            Role = UserRole.FranchiseAdmin,
            TenantId = "csk",
            IsActive = true,
            CreatedAtUtc = nowUtc
        },
        new AppUser
        {
            Id = "asha",
            Email = "asha@iplstore.in",
            EmailLower = "asha@iplstore.in",
            FullName = "Asha Sharma",
            PasswordHash = hasher.Hash("Shopper@123"),
            Role = UserRole.Shopper,
            IsActive = true,
            Addresses =
            [
                new DeliveryAddress
                {
                    Id = "addr-asha-1",
                    Label = "Home",
                    RecipientName = "Asha Sharma",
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
        new AppUser
        {
            Id = "ravi",
            Email = "ravi@iplstore.in",
            EmailLower = "ravi@iplstore.in",
            FullName = "Ravi Verma",
            PasswordHash = hasher.Hash("Shopper@123"),
            Role = UserRole.Shopper,
            IsActive = true,
            Addresses =
            [
                new DeliveryAddress
                {
                    Id = "addr-ravi-1",
                    Label = "Home",
                    RecipientName = "Ravi Verma",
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
    ];
}
