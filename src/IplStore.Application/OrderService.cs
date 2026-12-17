using IplStore.Domain;

namespace IplStore.Application;

public sealed class OrderService
{
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 50;

    private readonly IOrderRepository _orders;

    public OrderService(IOrderRepository orders)
    {
        _orders = orders;
    }

    public async Task<PagedResult<OrderDto>> GetHistoryAsync(string userId, OrderHistoryQuery query, CancellationToken ct)
    {
        if (query.FromUtc.HasValue && query.ToUtc.HasValue && query.FromUtc > query.ToUtc)
        {
            throw new DomainValidationException("dateRange", "'from' date cannot be later than 'to' date.");
        }

        var pageSize = Math.Clamp(query.PageSize <= 0 ? DefaultPageSize : query.PageSize, 1, MaxPageSize);
        var normalized = query with { PageSize = pageSize };
        var result = await _orders.ListByUserAsync(userId, normalized, ct);

        return new PagedResult<OrderDto>(
            result.Items.Select(ToDto).ToList(),
            result.NextPageToken,
            result.TotalCount,
            result.PageSize);
    }

    public async Task<PagedResult<V2OrderDto>> GetV2HistoryAsync(string userId, OrderHistoryQuery query, CancellationToken ct)
    {
        if (query.FromUtc.HasValue && query.ToUtc.HasValue && query.FromUtc > query.ToUtc)
        {
            throw new DomainValidationException("dateRange", "'from' date cannot be later than 'to' date.");
        }

        var pageSize = Math.Clamp(query.PageSize <= 0 ? DefaultPageSize : query.PageSize, 1, MaxPageSize);
        var normalized = query with { PageSize = pageSize };
        var result = await _orders.ListByUserAsync(userId, normalized, ct);

        return new PagedResult<V2OrderDto>(
            result.Items.Select(o => V2CheckoutService.ToV2OrderDto(o)).ToList(),
            result.NextPageToken,
            result.TotalCount,
            result.PageSize);
    }

    public async Task<OrderDto> GetByIdAsync(string userId, string orderId, CancellationToken ct)
    {
        var order = await _orders.GetByOrderIdAsync(userId, orderId, ct)
            ?? throw new ResourceNotFoundException("Order", orderId);

        return ToDto(order);
    }

    public static OrderDto ToDto(Order o) => new(
        o.OrderId,
        o.UserId,
        o.Lines.Select(l => new OrderLineDto(l.ProductId, l.ProductName, l.UnitPriceInr, l.Quantity, l.LineTotalInr)).ToList(),
        o.SubtotalInr,
        o.ShippingInr,
        o.TotalInr,
        o.CreatedAtUtc,
        o.Status);
}
