using IplStore.Domain;

namespace IplStore.Application;

public sealed class FranchiseService
{
    private readonly IProductRepository _products;
    private readonly IFranchiseRepository _franchises;
    private readonly IOrderRepository _orders;
    private readonly IAuditRepository _audit;
    private readonly IClock _clock;

    public FranchiseService(
        IProductRepository products,
        IFranchiseRepository franchises,
        IOrderRepository orders,
        IAuditRepository audit,
        IClock clock)
    {
        _products = products;
        _franchises = franchises;
        _orders = orders;
        _audit = audit;
        _clock = clock;
    }

    public async Task<PagedResult<V2ProductDto>> SearchPublicPriceAscAsync(V2ProductSearchQuery query, CancellationToken ct)
    {
        var pageSize = Math.Clamp(query.PageSize <= 0 ? CatalogueService.DefaultPageSize : query.PageSize, 1, CatalogueService.MaxPageSize);
        var normalized = query with
        {
            Q = string.IsNullOrWhiteSpace(query.Q) ? null : query.Q.Trim(),
            Franchise = string.IsNullOrWhiteSpace(query.Franchise) ? null : query.Franchise.Trim(),
            TenantId = string.IsNullOrWhiteSpace(query.TenantId) ? null : query.TenantId.Trim().ToLowerInvariant(),
            PageSize = pageSize
        };

        var result = await _products.SearchPriceAscAsync(normalized, ct);
        return new PagedResult<V2ProductDto>(
            result.Items.Select(ToDto).ToList(),
            result.NextPageToken,
            result.TotalCount,
            result.PageSize);
    }

    public async Task<IReadOnlyList<V2ProductDto>> ListTenantProductsAsync(
        string callerRole,
        string? callerTenantId,
        string? requestedTenantId,
        CancellationToken ct)
    {
        var tenantId = ResolveTenantId(callerRole, callerTenantId, requestedTenantId);
        var items = await _products.ListByTenantAsync(tenantId, includeDeleted: false, ct);
        return items.Select(ToDto).ToList();
    }

    public async Task<V2ProductDto> CreateProductAsync(
        CreateProductRequest request,
        string callerUserId,
        string callerRole,
        string? callerTenantId,
        string correlationId,
        CancellationToken ct)
    {
        var tenantId = ResolveTenantId(callerRole, callerTenantId, request.TenantId);
        var franchise = await _franchises.GetByIdAsync(tenantId, ct)
            ?? throw new ResourceNotFoundException("Franchise", tenantId);

        if (!franchise.IsActive)
            throw new ForbiddenAccessException($"Franchise '{franchise.Name}' is currently suspended.");

        if (string.IsNullOrWhiteSpace(request.Name))
            throw new DomainValidationException(nameof(request.Name), "Product name is required.");
        PricingRules.ValidateInr(request.PriceInr, nameof(request.PriceInr));
        if (request.StockQuantity < 0)
            throw new DomainValidationException(nameof(request.StockQuantity), "Stock quantity cannot be negative.");

        var normalizedName = request.Name.Trim().ToLowerInvariant();
        var existingTenantProducts = await _products.ListByTenantAsync(tenantId, includeDeleted: false, ct);
        if (existingTenantProducts.Any(p => string.Equals(p.NameLower, normalizedName, StringComparison.Ordinal)))
            throw new DomainValidationException(nameof(request.Name), $"Product '{request.Name.Trim()}' already exists in this franchise.");

        var now = _clock.UtcNow;
        var slug = new string(request.Name.Trim().ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
        var product = new Product
        {
            Id = $"{tenantId}-{slug}-{Guid.NewGuid():N}"[..Math.Min(40, $"{tenantId}-{slug}-{Guid.NewGuid():N}".Length)],
            TenantId = tenantId,
            Name = request.Name.Trim(),
            NameLower = request.Name.Trim().ToLowerInvariant(),
            Type = request.Type,
            Franchise = franchise.Name,
            Description = request.Description?.Trim() ?? string.Empty,
            PriceInr = request.PriceInr,
            StockQuantity = request.StockQuantity,
            IsLimitedEdition = request.IsLimitedEdition,
            EditionSize = request.EditionSize,
            IsDeleted = false,
            CreatedBy = callerUserId,
            UpdatedAtUtc = now
        };

        var created = await _products.UpsertAsync(product, ct);
        await _audit.AppendAsync(new AuditLogEntry
        {
            Id = Guid.NewGuid().ToString("N"),
            TenantId = tenantId,
            EntityId = created.Id,
            EntityType = "Product",
            Actor = callerUserId,
            TimestampUtc = now,
            Field = "Created",
            OldValue = string.Empty,
            NewValue = $"{created.Name} @ ₹{created.PriceInr:F2} (stock {created.StockQuantity})",
            Reason = "franchise_create",
            CorrelationId = correlationId
        }, ct);

        return ToDto(created);
    }

    public async Task<V2ProductDto> UpdateProductAsync(
        string productId,
        UpdateFranchiseProductRequest request,
        string ifMatchETag,
        string callerUserId,
        string callerRole,
        string? callerTenantId,
        string correlationId,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(ifMatchETag))
            throw new DomainValidationException("If-Match", "If-Match ETag header is required.");

        var product = await _products.GetByIdAsync(productId, ct)
            ?? throw new ResourceNotFoundException("Product", productId);

        EnsureTenantAccess(callerRole, callerTenantId, product.TenantId);

        if (product.IsDeleted)
            throw new ResourceNotFoundException("Product", productId);

        if (!string.Equals(product.ETag, ifMatchETag, StringComparison.Ordinal))
            throw new ConcurrencyConflictException($"ETag mismatch for product '{productId}'. Reload and retry.");

        var now = _clock.UtcNow;
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? AuditReasons.ManualAdjustment : request.Reason.Trim();
        var auditEntries = new List<AuditLogEntry>();

        if (!string.IsNullOrWhiteSpace(request.Name) && request.Name.Trim() != product.Name)
        {
            auditEntries.Add(BuildAudit(product.TenantId, product.Id, callerUserId, now, nameof(Product.Name), product.Name, request.Name.Trim(), reason, correlationId));
            product.Name = request.Name.Trim();
            product.NameLower = product.Name.ToLowerInvariant();
        }

        if (request.Type.HasValue && request.Type.Value != product.Type)
        {
            auditEntries.Add(BuildAudit(product.TenantId, product.Id, callerUserId, now, nameof(Product.Type), product.Type.ToString(), request.Type.Value.ToString(), reason, correlationId));
            product.Type = request.Type.Value;
        }

        if (request.Description is not null && request.Description.Trim() != product.Description)
        {
            product.Description = request.Description.Trim();
        }

        if (request.PriceInr.HasValue)
        {
            var oldPrice = product.UpdatePrice(request.PriceInr.Value, now);
            if (oldPrice != product.PriceInr)
                auditEntries.Add(BuildAudit(product.TenantId, product.Id, callerUserId, now, nameof(Product.PriceInr), oldPrice.ToString("F2"), product.PriceInr.ToString("F2"), reason, correlationId));
        }

        if (request.StockQuantity.HasValue)
        {
            var oldStock = product.AdjustStock(request.StockQuantity.Value, now);
            if (oldStock != product.StockQuantity)
                auditEntries.Add(BuildAudit(product.TenantId, product.Id, callerUserId, now, nameof(Product.StockQuantity), oldStock.ToString(), product.StockQuantity.ToString(), reason, correlationId));
        }

        product.UpdatedAtUtc = now;
        var updated = await _products.ReplaceWithETagAsync(product, ifMatchETag, ct);
        foreach (var entry in auditEntries)
            await _audit.AppendAsync(entry, ct);

        return ToDto(updated);
    }

    public async Task SoftDeleteProductAsync(
        string productId,
        string callerUserId,
        string callerRole,
        string? callerTenantId,
        string correlationId,
        CancellationToken ct)
    {
        var product = await _products.GetByIdAsync(productId, ct)
            ?? throw new ResourceNotFoundException("Product", productId);

        EnsureTenantAccess(callerRole, callerTenantId, product.TenantId);

        if (product.IsDeleted) return;

        var now = _clock.UtcNow;
        product.IsDeleted = true;
        product.UpdatedAtUtc = now;
        await _products.ReplaceWithETagAsync(product, product.ETag, ct);

        await _audit.AppendAsync(
            BuildAudit(product.TenantId, product.Id, callerUserId, now, nameof(Product.IsDeleted), "false", "true", "franchise_delete", correlationId),
            ct);
    }

    public async Task<IReadOnlyList<V2OrderDto>> ListTenantOrdersAsync(
        string callerRole,
        string? callerTenantId,
        string? requestedTenantId,
        CancellationToken ct)
    {
        var tenantId = ResolveTenantId(callerRole, callerTenantId, requestedTenantId);
        var orders = await _orders.ListByTenantAsync(tenantId, ct);
        return orders
            .OrderByDescending(o => o.CreatedAtUtc)
            .Select(o => V2CheckoutService.ToV2OrderDto(o, tenantId))
            .ToList();
    }

    public async Task<V2OrderDto> UpdateShippingStatusAsync(
        string orderId,
        UpdateShippingStatusRequest request,
        string callerUserId,
        string callerRole,
        string? callerTenantId,
        string correlationId,
        CancellationToken ct)
    {
        var order = await _orders.GetByIdGlobalAsync(orderId, ct)
            ?? throw new ResourceNotFoundException("Order", orderId);

        var isSuperAdmin = string.Equals(callerRole, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase);
        if (!isSuperAdmin)
        {
            if (string.IsNullOrWhiteSpace(callerTenantId) ||
                !order.TenantIds.Contains(callerTenantId, StringComparer.OrdinalIgnoreCase))
            {
                throw new ForbiddenAccessException("You can only update shipping status for orders containing your franchise's items.");
            }
        }

        var now = _clock.UtcNow;
        var oldStatus = order.ShippingStatus;
        order.ShippingStatus = request.Status;
        order.ShippingUpdatedAtUtc = now;
        order.TrackingHistory.Add(new ShippingTrackingEntry
        {
            Status = request.Status,
            UpdatedBy = callerUserId,
            Note = string.IsNullOrWhiteSpace(request.Note) ? $"Updated to {request.Status}" : request.Note.Trim(),
            TimestampUtc = now
        });

        await _orders.UpdateAsync(order, ct);

        await _audit.AppendAsync(new AuditLogEntry
        {
            Id = Guid.NewGuid().ToString("N"),
            TenantId = callerTenantId ?? "platform",
            EntityId = order.OrderId,
            EntityType = "Order",
            Actor = callerUserId,
            TimestampUtc = now,
            Field = nameof(Order.ShippingStatus),
            OldValue = oldStatus.ToString(),
            NewValue = request.Status.ToString(),
            Reason = "shipping_status_update",
            CorrelationId = correlationId
        }, ct);

        return V2CheckoutService.ToV2OrderDto(order, isSuperAdmin ? null : callerTenantId);
    }

    private static string ResolveTenantId(string callerRole, string? callerTenantId, string? requestedTenantId)
    {
        if (string.Equals(callerRole, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(requestedTenantId))
                throw new DomainValidationException("tenantId", "SuperAdmin must specify a target tenantId.");
            return requestedTenantId.Trim().ToLowerInvariant();
        }

        if (string.IsNullOrWhiteSpace(callerTenantId))
            throw new ForbiddenAccessException("FranchiseAdmin account is not linked to a franchise.");

        if (!string.IsNullOrWhiteSpace(requestedTenantId) &&
            !string.Equals(requestedTenantId.Trim(), callerTenantId.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new ForbiddenAccessException("Cross-franchise access is forbidden.");
        }

        return callerTenantId.Trim().ToLowerInvariant();
    }

    private static void EnsureTenantAccess(string callerRole, string? callerTenantId, string productTenantId)
    {
        if (string.Equals(callerRole, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase))
            return;

        if (!string.Equals(callerTenantId, productTenantId, StringComparison.OrdinalIgnoreCase))
            throw new ForbiddenAccessException("You cannot modify products belonging to another franchise.");
    }

    private static AuditLogEntry BuildAudit(
        string tenantId,
        string entityId,
        string actor,
        DateTimeOffset now,
        string field,
        string oldValue,
        string newValue,
        string reason,
        string correlationId) => new()
        {
            Id = Guid.NewGuid().ToString("N"),
            TenantId = tenantId,
            EntityId = entityId,
            EntityType = "Product",
            Actor = actor,
            TimestampUtc = now,
            Field = field,
            OldValue = oldValue,
            NewValue = newValue,
            Reason = reason,
            CorrelationId = correlationId
        };

    public static V2ProductDto ToDto(Product p) => new(
        p.Id,
        p.TenantId,
        p.Name,
        p.Type,
        p.Franchise,
        p.Description,
        p.PriceInr,
        p.StockQuantity,
        p.GetStockStatus(),
        p.IsLimitedEdition,
        p.EditionSize,
        p.IsDeleted,
        p.UpdatedAtUtc,
        p.ETag,
        PricingRules.CalculateShipping(p.PriceInr));
}
