using System.Text.Json;
using IplStore.Domain;

namespace IplStore.Application;

public sealed class CartService
{
    private const string IdempotencyScope = "cart";
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private readonly ICartRepository _carts;
    private readonly IProductRepository _products;
    private readonly IIdempotencyStore _idempotency;
    private readonly IClock _clock;

    public CartService(
        ICartRepository carts,
        IProductRepository products,
        IIdempotencyStore idempotency,
        IClock clock)
    {
        _carts = carts;
        _products = products;
        _idempotency = idempotency;
        _clock = clock;
    }

    public async Task<CartDto> GetCartAsync(string userId, CancellationToken ct)
    {
        var cart = await _carts.GetAsync(userId, ct) ?? Cart.CreateNew(userId, _clock.UtcNow);
        return await BuildCartDtoAsync(cart, ct);
    }

    public async Task<IdempotentResponse<CartDto>> SetItemAsync(
        string userId,
        string requestId,
        SetCartItemRequest request,
        CancellationToken ct)
    {
        ValidateRequestId(requestId);
        if (string.IsNullOrWhiteSpace(request.ProductId))
        {
            throw new DomainValidationException(nameof(request.ProductId), "ProductId is required.");
        }

        var existingRecord = await _idempotency.GetAsync(userId, IdempotencyScope, requestId, ct);
        if (existingRecord is not null)
        {
            var replayed = JsonSerializer.Deserialize<CartDto>(existingRecord.ResponseJson, JsonOpts)!;
            return new IdempotentResponse<CartDto>(existingRecord.StatusCode, replayed, true);
        }

        var product = await _products.GetByIdAsync(request.ProductId, ct)
            ?? throw new ResourceNotFoundException("Product", request.ProductId);

        var now = _clock.UtcNow;
        var cart = await _carts.GetAsync(userId, ct) ?? Cart.CreateNew(userId, now);
        cart.SetItem(product, request.Quantity, now);
        await _carts.SaveAsync(cart, ct);

        var dto = await BuildCartDtoAsync(cart, ct);
        await SaveIdempotencyAsync(userId, requestId, 200, dto, now, ct);
        return new IdempotentResponse<CartDto>(200, dto, false);
    }

    public async Task<IdempotentResponse<CartDto>> RemoveItemAsync(
        string userId,
        string requestId,
        string productId,
        CancellationToken ct)
    {
        ValidateRequestId(requestId);
        var existingRecord = await _idempotency.GetAsync(userId, IdempotencyScope, requestId, ct);
        if (existingRecord is not null)
        {
            var replayed = JsonSerializer.Deserialize<CartDto>(existingRecord.ResponseJson, JsonOpts)!;
            return new IdempotentResponse<CartDto>(existingRecord.StatusCode, replayed, true);
        }

        var now = _clock.UtcNow;
        var cart = await _carts.GetAsync(userId, ct) ?? Cart.CreateNew(userId, now);
        cart.RemoveItem(productId, now);
        await _carts.SaveAsync(cart, ct);

        var dto = await BuildCartDtoAsync(cart, ct);
        await SaveIdempotencyAsync(userId, requestId, 200, dto, now, ct);
        return new IdempotentResponse<CartDto>(200, dto, false);
    }

    public async Task<IdempotentResponse<CartDto>> AcceptPriceChangesAsync(
        string userId,
        string requestId,
        CancellationToken ct)
    {
        ValidateRequestId(requestId);
        var existingRecord = await _idempotency.GetAsync(userId, IdempotencyScope, requestId, ct);
        if (existingRecord is not null)
        {
            var replayed = JsonSerializer.Deserialize<CartDto>(existingRecord.ResponseJson, JsonOpts)!;
            return new IdempotentResponse<CartDto>(existingRecord.StatusCode, replayed, true);
        }

        var now = _clock.UtcNow;
        var cart = await _carts.GetAsync(userId, ct) ?? Cart.CreateNew(userId, now);
        var liveProducts = await _products.GetByIdsAsync(cart.Items.Select(x => x.ProductId), ct);
        cart.AcceptPriceChanges(liveProducts, now);
        await _carts.SaveAsync(cart, ct);

        var dto = await BuildCartDtoAsync(cart, ct);
        await SaveIdempotencyAsync(userId, requestId, 200, dto, now, ct);
        return new IdempotentResponse<CartDto>(200, dto, false);
    }

    private async Task<CartDto> BuildCartDtoAsync(Cart cart, CancellationToken ct)
    {
        if (cart.Items.Count == 0)
        {
            return new CartDto(cart.UserId, [], 0m, 0m, 0m, false, false, false, cart.UpdatedAtUtc);
        }

        var liveProducts = await _products.GetByIdsAsync(cart.Items.Select(x => x.ProductId), ct);
        var lines = new List<CartLineDto>(cart.Items.Count);
        var hasPriceChanges = false;
        var hasStockIssues = false;

        foreach (var item in cart.Items)
        {
            liveProducts.TryGetValue(item.ProductId, out var product);
            var currentPrice = product?.PriceInr ?? item.UnitPriceAtAdd;
            var availableStock = product?.StockQuantity ?? 0;
            var priceChanged = product is not null && currentPrice != item.UnitPriceAtAdd;
            var insufficientStock = product is null || item.Quantity > availableStock;

            if (priceChanged) hasPriceChanges = true;
            if (insufficientStock) hasStockIssues = true;

            lines.Add(new CartLineDto(
                item.ProductId,
                product?.Name ?? item.ProductName,
                item.UnitPriceAtAdd,
                currentPrice,
                item.Quantity,
                decimal.Round(currentPrice * item.Quantity, 2),
                availableStock,
                priceChanged,
                insufficientStock));
        }

        var subtotal = lines.Sum(l => l.LineTotalInr);
        var shipping = PricingRules.CalculateShipping(subtotal);
        var total = subtotal + shipping;
        var canCheckout = lines.Count > 0 && !hasPriceChanges && !hasStockIssues;

        return new CartDto(
            cart.UserId,
            lines,
            subtotal,
            shipping,
            total,
            hasPriceChanges,
            hasStockIssues,
            canCheckout,
            cart.UpdatedAtUtc);
    }

    private async Task SaveIdempotencyAsync(
        string userId,
        string requestId,
        int statusCode,
        CartDto dto,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await _idempotency.SaveAsync(new IdempotencyRecord
        {
            Id = $"{IdempotencyScope}:{userId}:{requestId}",
            UserId = userId,
            Scope = IdempotencyScope,
            Key = requestId,
            StatusCode = statusCode,
            ResponseJson = JsonSerializer.Serialize(dto, JsonOpts),
            CreatedAtUtc = now,
            Ttl = 86400
        }, ct);
    }

    private static void ValidateRequestId(string requestId)
    {
        if (string.IsNullOrWhiteSpace(requestId))
        {
            throw new DomainValidationException("X-Request-Id", "X-Request-Id header is required for cart mutations.");
        }
    }
}
