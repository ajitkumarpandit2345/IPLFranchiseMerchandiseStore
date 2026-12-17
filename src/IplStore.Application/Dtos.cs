using IplStore.Domain;

namespace IplStore.Application;

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    string? NextPageToken,
    int? TotalCount,
    int PageSize);

public sealed record ProductDto(
    string Id,
    string Name,
    ProductType Type,
    string Franchise,
    string Description,
    decimal PriceInr,
    int StockQuantity,
    StockStatus StockStatus,
    bool IsLimitedEdition,
    int? EditionSize,
    DateTimeOffset UpdatedAtUtc,
    string ETag,
    // Backwards-compatible additive field (v1.1): existing clients ignoring unknown fields remain unaffected.
    decimal? ShippingEstimateInr = null);

public sealed record ProductSearchQuery(
    string? Q,
    ProductType? Type,
    string? Franchise,
    int PageSize = 10,
    string? ContinuationToken = null);

public sealed record UpdateProductRequest(
    decimal? PriceInr,
    int? StockQuantity,
    string? Reason);

public sealed record CartLineDto(
    string ProductId,
    string ProductName,
    decimal UnitPriceAtAdd,
    decimal CurrentUnitPrice,
    int Quantity,
    decimal LineTotalInr,
    int AvailableStock,
    bool PriceChanged,
    bool InsufficientStock);

public sealed record CartDto(
    string UserId,
    IReadOnlyList<CartLineDto> Items,
    decimal SubtotalInr,
    decimal ShippingInr,
    decimal TotalInr,
    bool HasPriceChanges,
    bool HasStockIssues,
    bool CanCheckout,
    DateTimeOffset UpdatedAtUtc);

public sealed record SetCartItemRequest(
    string ProductId,
    int Quantity);

public sealed record CheckoutRequest(
    string OrderId);

public sealed record OrderLineDto(
    string ProductId,
    string ProductName,
    decimal UnitPriceInr,
    int Quantity,
    decimal LineTotalInr,
    string? TenantId = null);

public sealed record OrderDto(
    string OrderId,
    string UserId,
    IReadOnlyList<OrderLineDto> Lines,
    decimal SubtotalInr,
    decimal ShippingInr,
    decimal TotalInr,
    DateTimeOffset CreatedAtUtc,
    OrderStatus Status);

public sealed record OrderHistoryQuery(
    DateTimeOffset? FromUtc,
    DateTimeOffset? ToUtc,
    int PageSize = 10,
    string? ContinuationToken = null);

public sealed record AuditLogDto(
    string Id,
    string EntityId,
    string Actor,
    DateTimeOffset TimestampUtc,
    string Field,
    string OldValue,
    string NewValue,
    string Reason,
    string CorrelationId);

public sealed record IdempotentResponse<T>(
    int StatusCode,
    T Body,
    bool Replayed);
