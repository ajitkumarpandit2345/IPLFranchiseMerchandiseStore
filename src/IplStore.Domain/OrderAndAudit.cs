namespace IplStore.Domain;

public sealed class PaymentSummary
{
    public string PaymentIntentId { get; set; } = string.Empty;
    public string Method { get; set; } = "SecuredToken";
    public string Status { get; set; } = "Verified";
    public DateTimeOffset VerifiedAtUtc { get; set; }
}

public sealed class OrderLine
{
    public string ProductId { get; set; } = string.Empty;
    public string TenantId { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public decimal UnitPriceInr { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotalInr { get; set; }
}

public enum ShippingStatus
{
    OrderPlaced,
    Packed,
    Shipped,
    OutForDelivery,
    Delivered
}

public sealed class ShippingTrackingEntry
{
    public ShippingStatus Status { get; set; } = ShippingStatus.OrderPlaced;
    public string UpdatedBy { get; set; } = "system";
    public string Note { get; set; } = string.Empty;
    public DateTimeOffset TimestampUtc { get; set; }
}

public sealed class Order
{
    public string Id { get; set; } = string.Empty;
    public string OrderId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public List<string> TenantIds { get; set; } = [];
    public List<OrderLine> Lines { get; set; } = [];
    public DeliveryAddress? ShippingAddress { get; set; }
    public PaymentSummary? Payment { get; set; }
    public decimal SubtotalInr { get; set; }
    public decimal ShippingInr { get; set; }
    public decimal TotalInr { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Confirmed;
    public ShippingStatus ShippingStatus { get; set; } = ShippingStatus.OrderPlaced;
    public DateTimeOffset ShippingUpdatedAtUtc { get; set; }
    public List<ShippingTrackingEntry> TrackingHistory { get; set; } = [];
}

public enum SagaStatus
{
    Pending,
    StockReserved,
    PaymentVerified,
    Completed,
    Compensating,
    Failed
}

public sealed class CheckoutSaga
{
    public string Id { get; set; } = string.Empty;
    public string OrderId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public SagaStatus Status { get; set; } = SagaStatus.Pending;
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public int Ttl { get; set; } = 86400;
}

public sealed class AuditLogEntry
{
    public string Id { get; set; } = string.Empty;
    public string TenantId { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string Actor { get; set; } = string.Empty;
    public DateTimeOffset TimestampUtc { get; set; }
    public string Field { get; set; } = string.Empty;
    public string OldValue { get; set; } = string.Empty;
    public string NewValue { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string CorrelationId { get; set; } = string.Empty;
}

public sealed class IdempotencyRecord
{
    public string Id { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string Scope { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public string ResponseJson { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public int Ttl { get; set; } = 86400;
}
