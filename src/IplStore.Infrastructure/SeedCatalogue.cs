using IplStore.Domain;

namespace IplStore.Infrastructure;

public static class SeedCatalogue
{
    public static IReadOnlyList<Product> GetDefaultProducts(DateTimeOffset nowUtc) =>
    [
        new Product
        {
            Id = "mi-jersey",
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
}
