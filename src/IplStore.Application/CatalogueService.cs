using IplStore.Domain;

namespace IplStore.Application;

public sealed class CatalogueService
{
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 50;

    private readonly IProductRepository _products;
    private readonly IAuditRepository _audit;
    private readonly IClock _clock;

    public CatalogueService(IProductRepository products, IAuditRepository audit, IClock clock)
    {
        _products = products;
        _audit = audit;
        _clock = clock;
    }

    public async Task<PagedResult<ProductDto>> SearchAsync(ProductSearchQuery query, CancellationToken ct)
    {
        var pageSize = Math.Clamp(query.PageSize <= 0 ? DefaultPageSize : query.PageSize, 1, MaxPageSize);
        var normalizedQuery = query with
        {
            Q = string.IsNullOrWhiteSpace(query.Q) ? null : query.Q.Trim(),
            Franchise = string.IsNullOrWhiteSpace(query.Franchise) ? null : query.Franchise.Trim(),
            PageSize = pageSize
        };

        var result = await _products.SearchAsync(normalizedQuery, ct);
        return new PagedResult<ProductDto>(
            result.Items.Select(ToDto).ToList(),
            result.NextPageToken,
            result.TotalCount,
            result.PageSize);
    }

    public async Task<ProductDto> GetByIdAsync(string id, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new DomainValidationException(nameof(id), "Product ID is required.");
        }

        var product = await _products.GetByIdAsync(id, ct)
            ?? throw new ResourceNotFoundException("Product", id);

        return ToDto(product);
    }

    public async Task<ProductDto> UpdateProductAsync(
        string id,
        UpdateProductRequest request,
        string ifMatchETag,
        string actor,
        string correlationId,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(ifMatchETag))
        {
            throw new DomainValidationException("If-Match", "If-Match ETag header is required for price or stock updates.");
        }

        if (request.PriceInr is null && request.StockQuantity is null)
        {
            throw new DomainValidationException("request", "At least one of priceInr or stockQuantity must be provided.");
        }

        var product = await _products.GetByIdAsync(id, ct)
            ?? throw new ResourceNotFoundException("Product", id);

        if (!string.Equals(product.ETag, ifMatchETag, StringComparison.Ordinal))
        {
            throw new ConcurrencyConflictException($"ETag mismatch for product '{id}'. Reload and retry with the latest ETag.");
        }

        var now = _clock.UtcNow;
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? AuditReasons.ManualAdjustment : request.Reason.Trim();
        var auditEntries = new List<AuditLogEntry>();

        if (request.PriceInr.HasValue)
        {
            var oldPrice = product.UpdatePrice(request.PriceInr.Value, now);
            if (oldPrice != product.PriceInr)
            {
                auditEntries.Add(new AuditLogEntry
                {
                    Id = Guid.NewGuid().ToString("N"),
                    EntityId = product.Id,
                    EntityType = "Product",
                    Actor = actor,
                    TimestampUtc = now,
                    Field = nameof(Product.PriceInr),
                    OldValue = oldPrice.ToString("F2"),
                    NewValue = product.PriceInr.ToString("F2"),
                    Reason = reason,
                    CorrelationId = correlationId
                });
            }
        }

        if (request.StockQuantity.HasValue)
        {
            var oldStock = product.AdjustStock(request.StockQuantity.Value, now);
            if (oldStock != product.StockQuantity)
            {
                auditEntries.Add(new AuditLogEntry
                {
                    Id = Guid.NewGuid().ToString("N"),
                    EntityId = product.Id,
                    EntityType = "Product",
                    Actor = actor,
                    TimestampUtc = now,
                    Field = nameof(Product.StockQuantity),
                    OldValue = oldStock.ToString(),
                    NewValue = product.StockQuantity.ToString(),
                    Reason = reason,
                    CorrelationId = correlationId
                });
            }
        }

        var updated = await _products.ReplaceWithETagAsync(product, ifMatchETag, ct);
        foreach (var entry in auditEntries)
        {
            await _audit.AppendAsync(entry, ct);
        }

        return ToDto(updated);
    }

    public async Task<IReadOnlyList<AuditLogDto>> GetAuditTrailAsync(string productId, CancellationToken ct)
    {
        var entries = await _audit.ListByEntityAsync(productId, ct);
        return entries
            .OrderByDescending(x => x.TimestampUtc)
            .Select(x => new AuditLogDto(
                x.Id,
                x.EntityId,
                x.Actor,
                x.TimestampUtc,
                x.Field,
                x.OldValue,
                x.NewValue,
                x.Reason,
                x.CorrelationId))
            .ToList();
    }

    public static ProductDto ToDto(Product p) => new(
        p.Id,
        p.Name,
        p.Type,
        p.Franchise,
        p.Description,
        p.PriceInr,
        p.StockQuantity,
        p.GetStockStatus(),
        p.IsLimitedEdition,
        p.EditionSize,
        p.UpdatedAtUtc,
        p.ETag,
        PricingRules.CalculateShipping(p.PriceInr));
}
