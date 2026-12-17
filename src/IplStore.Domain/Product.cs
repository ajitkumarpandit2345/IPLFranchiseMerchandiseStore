namespace IplStore.Domain;

public sealed class Product
{
    public string Id { get; set; } = string.Empty;
    public string TenantId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NameLower { get; set; } = string.Empty;
    public ProductType Type { get; set; }
    public string Franchise { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal PriceInr { get; set; }
    public int StockQuantity { get; set; }
    public bool IsLimitedEdition { get; set; }
    public int? EditionSize { get; set; }
    public bool IsDeleted { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public string ETag { get; set; } = string.Empty;

    public StockStatus GetStockStatus() => StockQuantity switch
    {
        <= 0 => StockStatus.OutOfStock,
        <= 5 => StockStatus.LowStock,
        _ => StockStatus.InStock
    };

    public decimal UpdatePrice(decimal newPriceInr, DateTimeOffset nowUtc)
    {
        PricingRules.ValidateInr(newPriceInr, nameof(newPriceInr));
        var oldPrice = PriceInr;
        PriceInr = newPriceInr;
        UpdatedAtUtc = nowUtc;
        return oldPrice;
    }

    public int AdjustStock(int newStockQuantity, DateTimeOffset nowUtc)
    {
        if (newStockQuantity < 0)
        {
            throw new DomainValidationException(nameof(newStockQuantity), "Stock quantity cannot be negative.");
        }

        var oldStock = StockQuantity;
        StockQuantity = newStockQuantity;
        UpdatedAtUtc = nowUtc;
        return oldStock;
    }

    public int DeductStock(int quantity, DateTimeOffset nowUtc)
    {
        if (quantity <= 0)
        {
            throw new DomainValidationException(nameof(quantity), "Deduction quantity must be positive.");
        }

        if (StockQuantity < quantity)
        {
            throw new CheckoutConflictException(
                $"Insufficient stock for '{Name}'.",
                [new CheckoutLineFailure(Id, Name, "insufficient_stock", $"Requested {quantity}, available {StockQuantity}.", quantity, StockQuantity)]);
        }

        var oldStock = StockQuantity;
        StockQuantity -= quantity;
        UpdatedAtUtc = nowUtc;
        return oldStock;
    }

    public int RestoreStock(int quantity, DateTimeOffset nowUtc)
    {
        if (quantity <= 0)
        {
            throw new DomainValidationException(nameof(quantity), "Restore quantity must be positive.");
        }

        var oldStock = StockQuantity;
        StockQuantity += quantity;
        UpdatedAtUtc = nowUtc;
        return oldStock;
    }
}
