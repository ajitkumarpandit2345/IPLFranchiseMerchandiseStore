namespace IplStore.Domain;

public sealed class CartItem
{
    public string ProductId { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public decimal UnitPriceAtAdd { get; set; }
    public int Quantity { get; set; }
    public bool PriceAccepted { get; set; } = true;
}

public sealed class Cart
{
    public const int MinQuantityPerLine = 1;
    public const int MaxQuantityPerLine = 10;

    public string Id { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public List<CartItem> Items { get; set; } = [];
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public string ETag { get; set; } = string.Empty;

    public static Cart CreateNew(string userId, DateTimeOffset nowUtc) => new()
    {
        Id = userId,
        UserId = userId,
        Items = [],
        UpdatedAtUtc = nowUtc
    };

    public void SetItem(Product product, int quantity, DateTimeOffset nowUtc)
    {
        if (quantity < MinQuantityPerLine || quantity > MaxQuantityPerLine)
        {
            throw new DomainValidationException(
                nameof(quantity),
                $"Quantity must be between {MinQuantityPerLine} and {MaxQuantityPerLine} per line.");
        }

        if (product.StockQuantity <= 0)
        {
            throw new CheckoutConflictException(
                $"'{product.Name}' is out of stock.",
                [new CheckoutLineFailure(product.Id, product.Name, "out_of_stock", "Product is out of stock.", quantity, 0)]);
        }

        if (quantity > product.StockQuantity)
        {
            throw new CheckoutConflictException(
                $"Requested quantity ({quantity}) exceeds available stock ({product.StockQuantity}) for '{product.Name}'.",
                [new CheckoutLineFailure(product.Id, product.Name, "insufficient_stock", $"Only {product.StockQuantity} left in stock.", quantity, product.StockQuantity)]);
        }

        var existing = Items.FirstOrDefault(x => x.ProductId == product.Id);
        if (existing is null)
        {
            Items.Add(new CartItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                UnitPriceAtAdd = product.PriceInr,
                Quantity = quantity,
                PriceAccepted = true
            });
        }
        else
        {
            existing.ProductName = product.Name;
            existing.UnitPriceAtAdd = product.PriceInr;
            existing.Quantity = quantity;
            existing.PriceAccepted = true;
        }

        UpdatedAtUtc = nowUtc;
    }

    public bool RemoveItem(string productId, DateTimeOffset nowUtc)
    {
        var removed = Items.RemoveAll(x => x.ProductId == productId) > 0;
        if (removed)
        {
            UpdatedAtUtc = nowUtc;
        }

        return removed;
    }

    public void AcceptPriceChanges(IReadOnlyDictionary<string, Product> liveProducts, DateTimeOffset nowUtc)
    {
        foreach (var item in Items)
        {
            if (liveProducts.TryGetValue(item.ProductId, out var product))
            {
                item.ProductName = product.Name;
                item.UnitPriceAtAdd = product.PriceInr;
                item.PriceAccepted = true;
            }
        }

        UpdatedAtUtc = nowUtc;
    }

    public void Clear(DateTimeOffset nowUtc)
    {
        Items.Clear();
        UpdatedAtUtc = nowUtc;
    }

    public void MergeFrom(Cart guestCart, IReadOnlyDictionary<string, Product> liveProducts, DateTimeOffset nowUtc)
    {
        foreach (var guestItem in guestCart.Items)
        {
            if (!liveProducts.TryGetValue(guestItem.ProductId, out var product) || product.IsDeleted || product.StockQuantity <= 0)
            {
                continue;
            }

            var existing = Items.FirstOrDefault(x => x.ProductId == guestItem.ProductId);
            var combined = (existing?.Quantity ?? 0) + guestItem.Quantity;
            var capped = Math.Min(combined, Math.Min(MaxQuantityPerLine, product.StockQuantity));
            if (capped < MinQuantityPerLine) continue;

            if (existing is null)
            {
                Items.Add(new CartItem
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    UnitPriceAtAdd = product.PriceInr,
                    Quantity = capped,
                    PriceAccepted = true
                });
            }
            else
            {
                existing.ProductName = product.Name;
                existing.UnitPriceAtAdd = product.PriceInr;
                existing.Quantity = capped;
                existing.PriceAccepted = true;
            }
        }

        UpdatedAtUtc = nowUtc;
    }
}
