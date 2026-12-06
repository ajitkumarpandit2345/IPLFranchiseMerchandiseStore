using IplStore.Domain;
using Newtonsoft.Json;

namespace IplStore.Infrastructure;

internal sealed class ProductDocument
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [JsonProperty("name")] public string Name { get; set; } = string.Empty;
    [JsonProperty("nameLower")] public string NameLower { get; set; } = string.Empty;
    [JsonProperty("type")] public string Type { get; set; } = string.Empty;
    [JsonProperty("franchise")] public string Franchise { get; set; } = string.Empty;
    [JsonProperty("description")] public string Description { get; set; } = string.Empty;
    [JsonProperty("priceInr")] public decimal PriceInr { get; set; }
    [JsonProperty("stockQuantity")] public int StockQuantity { get; set; }
    [JsonProperty("isLimitedEdition")] public bool IsLimitedEdition { get; set; }
    [JsonProperty("editionSize")] public int? EditionSize { get; set; }
    [JsonProperty("updatedAtUtc")] public DateTimeOffset UpdatedAtUtc { get; set; }
    [JsonProperty("_etag")] public string? ETag { get; set; }

    public Product ToDomain() => new()
    {
        Id = Id,
        Name = Name,
        NameLower = NameLower,
        Type = Enum.Parse<ProductType>(Type, ignoreCase: true),
        Franchise = Franchise,
        Description = Description,
        PriceInr = PriceInr,
        StockQuantity = StockQuantity,
        IsLimitedEdition = IsLimitedEdition,
        EditionSize = EditionSize,
        UpdatedAtUtc = UpdatedAtUtc,
        ETag = ETag ?? string.Empty
    };

    public static ProductDocument FromDomain(Product p) => new()
    {
        Id = p.Id,
        Name = p.Name,
        NameLower = p.Name.ToLowerInvariant(),
        Type = p.Type.ToString(),
        Franchise = p.Franchise,
        Description = p.Description,
        PriceInr = p.PriceInr,
        StockQuantity = p.StockQuantity,
        IsLimitedEdition = p.IsLimitedEdition,
        EditionSize = p.EditionSize,
        UpdatedAtUtc = p.UpdatedAtUtc
    };
}

internal sealed class CartDocument
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [JsonProperty("userId")] public string UserId { get; set; } = string.Empty;
    [JsonProperty("items")] public List<CartItem> Items { get; set; } = [];
    [JsonProperty("updatedAtUtc")] public DateTimeOffset UpdatedAtUtc { get; set; }
    [JsonProperty("_etag")] public string? ETag { get; set; }

    public Cart ToDomain() => new()
    {
        Id = Id,
        UserId = UserId,
        Items = Items.Select(i => new CartItem
        {
            ProductId = i.ProductId,
            ProductName = i.ProductName,
            UnitPriceAtAdd = i.UnitPriceAtAdd,
            Quantity = i.Quantity,
            PriceAccepted = i.PriceAccepted
        }).ToList(),
        UpdatedAtUtc = UpdatedAtUtc,
        ETag = ETag ?? string.Empty
    };

    public static CartDocument FromDomain(Cart c) => new()
    {
        Id = c.Id,
        UserId = c.UserId,
        Items = c.Items,
        UpdatedAtUtc = c.UpdatedAtUtc
    };
}

internal sealed class OrderDocument
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [JsonProperty("orderId")] public string OrderId { get; set; } = string.Empty;
    [JsonProperty("userId")] public string UserId { get; set; } = string.Empty;
    [JsonProperty("lines")] public List<OrderLine> Lines { get; set; } = [];
    [JsonProperty("subtotalInr")] public decimal SubtotalInr { get; set; }
    [JsonProperty("shippingInr")] public decimal ShippingInr { get; set; }
    [JsonProperty("totalInr")] public decimal TotalInr { get; set; }
    [JsonProperty("createdAtUtc")] public DateTimeOffset CreatedAtUtc { get; set; }
    [JsonProperty("status")] public string Status { get; set; } = OrderStatus.Confirmed.ToString();

    public Order ToDomain() => new()
    {
        Id = Id,
        OrderId = OrderId,
        UserId = UserId,
        Lines = Lines,
        SubtotalInr = SubtotalInr,
        ShippingInr = ShippingInr,
        TotalInr = TotalInr,
        CreatedAtUtc = CreatedAtUtc,
        Status = Enum.Parse<OrderStatus>(Status, ignoreCase: true)
    };

    public static OrderDocument FromDomain(Order o) => new()
    {
        Id = o.Id,
        OrderId = o.OrderId,
        UserId = o.UserId,
        Lines = o.Lines,
        SubtotalInr = o.SubtotalInr,
        ShippingInr = o.ShippingInr,
        TotalInr = o.TotalInr,
        CreatedAtUtc = o.CreatedAtUtc,
        Status = o.Status.ToString()
    };
}

internal sealed class AuditDocument
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [JsonProperty("entityId")] public string EntityId { get; set; } = string.Empty;
    [JsonProperty("entityType")] public string EntityType { get; set; } = string.Empty;
    [JsonProperty("actor")] public string Actor { get; set; } = string.Empty;
    [JsonProperty("timestampUtc")] public DateTimeOffset TimestampUtc { get; set; }
    [JsonProperty("field")] public string Field { get; set; } = string.Empty;
    [JsonProperty("oldValue")] public string OldValue { get; set; } = string.Empty;
    [JsonProperty("newValue")] public string NewValue { get; set; } = string.Empty;
    [JsonProperty("reason")] public string Reason { get; set; } = string.Empty;
    [JsonProperty("correlationId")] public string CorrelationId { get; set; } = string.Empty;

    public AuditLogEntry ToDomain() => new()
    {
        Id = Id,
        EntityId = EntityId,
        EntityType = EntityType,
        Actor = Actor,
        TimestampUtc = TimestampUtc,
        Field = Field,
        OldValue = OldValue,
        NewValue = NewValue,
        Reason = Reason,
        CorrelationId = CorrelationId
    };

    public static AuditDocument FromDomain(AuditLogEntry e) => new()
    {
        Id = e.Id,
        EntityId = e.EntityId,
        EntityType = e.EntityType,
        Actor = e.Actor,
        TimestampUtc = e.TimestampUtc,
        Field = e.Field,
        OldValue = e.OldValue,
        NewValue = e.NewValue,
        Reason = e.Reason,
        CorrelationId = e.CorrelationId
    };
}

internal sealed class IdempotencyDocument
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [JsonProperty("userId")] public string UserId { get; set; } = string.Empty;
    [JsonProperty("scope")] public string Scope { get; set; } = string.Empty;
    [JsonProperty("key")] public string Key { get; set; } = string.Empty;
    [JsonProperty("statusCode")] public int StatusCode { get; set; }
    [JsonProperty("responseJson")] public string ResponseJson { get; set; } = string.Empty;
    [JsonProperty("createdAtUtc")] public DateTimeOffset CreatedAtUtc { get; set; }
    [JsonProperty("ttl")] public int Ttl { get; set; }

    public IdempotencyRecord ToDomain() => new()
    {
        Id = Id,
        UserId = UserId,
        Scope = Scope,
        Key = Key,
        StatusCode = StatusCode,
        ResponseJson = ResponseJson,
        CreatedAtUtc = CreatedAtUtc,
        Ttl = Ttl
    };

    public static IdempotencyDocument FromDomain(IdempotencyRecord r) => new()
    {
        Id = r.Id,
        UserId = r.UserId,
        Scope = r.Scope,
        Key = r.Key,
        StatusCode = r.StatusCode,
        ResponseJson = r.ResponseJson,
        CreatedAtUtc = r.CreatedAtUtc,
        Ttl = r.Ttl
    };
}
