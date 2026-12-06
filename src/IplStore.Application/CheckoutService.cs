using System.Text.Json;
using IplStore.Domain;

namespace IplStore.Application;

public sealed class CheckoutService
{
    private const string IdempotencyScope = "checkout";
    private const int MaxETagRetries = 5;
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private readonly ICartRepository _carts;
    private readonly IProductRepository _products;
    private readonly IOrderRepository _orders;
    private readonly IAuditRepository _audit;
    private readonly IIdempotencyStore _idempotency;
    private readonly IClock _clock;

    public CheckoutService(
        ICartRepository carts,
        IProductRepository products,
        IOrderRepository orders,
        IAuditRepository audit,
        IIdempotencyStore idempotency,
        IClock clock)
    {
        _carts = carts;
        _products = products;
        _orders = orders;
        _audit = audit;
        _idempotency = idempotency;
        _clock = clock;
    }

    public async Task<IdempotentResponse<OrderDto>> CheckoutAsync(
        string userId,
        CheckoutRequest request,
        string correlationId,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.OrderId))
        {
            throw new DomainValidationException(nameof(request.OrderId), "OrderId is required.");
        }

        // 1. Idempotency replay check
        var existingIdempotency = await _idempotency.GetAsync(userId, IdempotencyScope, request.OrderId, ct);
        if (existingIdempotency is not null)
        {
            var replayed = JsonSerializer.Deserialize<OrderDto>(existingIdempotency.ResponseJson, JsonOpts)!;
            return new IdempotentResponse<OrderDto>(200, replayed, true);
        }

        var existingOrder = await _orders.GetByOrderIdAsync(userId, request.OrderId, ct);
        if (existingOrder is not null)
        {
            return new IdempotentResponse<OrderDto>(200, OrderService.ToDto(existingOrder), true);
        }

        // 2. Load cart
        var cart = await _carts.GetAsync(userId, ct);
        if (cart is null || cart.Items.Count == 0)
        {
            throw new DomainValidationException("cart", "Cannot checkout an empty cart.");
        }

        // 3. Pre-validate all lines against live catalogue before deducting any stock
        var liveProducts = await _products.GetByIdsAsync(cart.Items.Select(x => x.ProductId), ct);
        var preFailures = new List<CheckoutLineFailure>();

        foreach (var item in cart.Items)
        {
            if (!liveProducts.TryGetValue(item.ProductId, out var product))
            {
                preFailures.Add(new CheckoutLineFailure(
                    item.ProductId,
                    item.ProductName,
                    "product_not_found",
                    "Product is no longer available.",
                    item.Quantity,
                    0));
                continue;
            }

            if (product.PriceInr != item.UnitPriceAtAdd)
            {
                preFailures.Add(new CheckoutLineFailure(
                    item.ProductId,
                    product.Name,
                    "price_changed",
                    $"Price changed from ₹{item.UnitPriceAtAdd:F2} to ₹{product.PriceInr:F2}. Please accept the new total.",
                    item.Quantity,
                    product.StockQuantity));
            }

            if (product.StockQuantity < item.Quantity)
            {
                preFailures.Add(new CheckoutLineFailure(
                    item.ProductId,
                    product.Name,
                    product.StockQuantity == 0 ? "out_of_stock" : "insufficient_stock",
                    product.StockQuantity == 0
                        ? $"'{product.Name}' is out of stock."
                        : $"Requested {item.Quantity}, only {product.StockQuantity} left in stock.",
                    item.Quantity,
                    product.StockQuantity));
            }
        }

        if (preFailures.Count > 0)
        {
            throw new CheckoutConflictException("Checkout rejected due to stock or price conflicts.", preFailures);
        }

        // 4. Optimistic concurrency stock deduction with Saga compensation on partial failure
        var deducted = new List<(string ProductId, string ProductName, int Quantity, decimal UnitPriceInr)>();
        var now = _clock.UtcNow;

        try
        {
            foreach (var item in cart.Items)
            {
                var updatedProduct = await DeductWithRetryAsync(item.ProductId, item.Quantity, now, ct);
                deducted.Add((updatedProduct.Id, updatedProduct.Name, item.Quantity, updatedProduct.PriceInr));
            }
        }
        catch (CheckoutConflictException ex)
        {
            await CompensateDeductionsAsync(deducted, userId, request.OrderId, correlationId, ct);
            throw new CheckoutConflictException(ex.Message, ex.FailingLines);
        }
        catch
        {
            await CompensateDeductionsAsync(deducted, userId, request.OrderId, correlationId, ct);
            throw;
        }

        // 5. Persist immutable order snapshot
        var orderLines = deducted.Select(d => new OrderLine
        {
            ProductId = d.ProductId,
            ProductName = d.ProductName,
            UnitPriceInr = d.UnitPriceInr,
            Quantity = d.Quantity,
            LineTotalInr = decimal.Round(d.UnitPriceInr * d.Quantity, 2)
        }).ToList();

        var subtotal = orderLines.Sum(l => l.LineTotalInr);
        var shipping = PricingRules.CalculateShipping(subtotal);
        var total = subtotal + shipping;

        var order = new Order
        {
            Id = request.OrderId,
            OrderId = request.OrderId,
            UserId = userId,
            Lines = orderLines,
            SubtotalInr = subtotal,
            ShippingInr = shipping,
            TotalInr = total,
            CreatedAtUtc = now,
            Status = OrderStatus.Confirmed
        };

        await _orders.CreateAsync(order, ct);

        // 6. Write audit entries for order stock deductions
        foreach (var d in deducted)
        {
            var currentProduct = await _products.GetByIdAsync(d.ProductId, ct);
            var currentStock = currentProduct?.StockQuantity ?? 0;
            await _audit.AppendAsync(new AuditLogEntry
            {
                Id = Guid.NewGuid().ToString("N"),
                EntityId = d.ProductId,
                EntityType = "Product",
                Actor = userId,
                TimestampUtc = now,
                Field = nameof(Product.StockQuantity),
                OldValue = (currentStock + d.Quantity).ToString(),
                NewValue = currentStock.ToString(),
                Reason = $"{AuditReasons.Order}:{request.OrderId}",
                CorrelationId = correlationId
            }, ct);
        }

        // 7. Clear cart & store idempotency record
        cart.Clear(now);
        await _carts.SaveAsync(cart, ct);

        var orderDto = OrderService.ToDto(order);
        await _idempotency.SaveAsync(new IdempotencyRecord
        {
            Id = $"{IdempotencyScope}:{userId}:{request.OrderId}",
            UserId = userId,
            Scope = IdempotencyScope,
            Key = request.OrderId,
            StatusCode = 201,
            ResponseJson = JsonSerializer.Serialize(orderDto, JsonOpts),
            CreatedAtUtc = now,
            Ttl = 604800 // 7 days
        }, ct);

        return new IdempotentResponse<OrderDto>(201, orderDto, false);
    }

    private async Task<Product> DeductWithRetryAsync(string productId, int quantity, DateTimeOffset now, CancellationToken ct)
    {
        for (var attempt = 0; attempt < MaxETagRetries; attempt++)
        {
            var product = await _products.GetByIdAsync(productId, ct)
                ?? throw new CheckoutConflictException(
                    $"Product '{productId}' not found.",
                    [new CheckoutLineFailure(productId, productId, "product_not_found", "Product no longer exists.", quantity, 0)]);

            product.DeductStock(quantity, now);

            try
            {
                return await _products.ReplaceWithETagAsync(product, product.ETag, ct);
            }
            catch (ConcurrencyConflictException) when (attempt < MaxETagRetries - 1)
            {
                // Another concurrent checkout modified this product; re-read fresh stock & ETag and retry.
            }
        }

        throw new ConcurrencyConflictException($"High contention on product '{productId}'. Please retry checkout.");
    }

    private async Task CompensateDeductionsAsync(
        List<(string ProductId, string ProductName, int Quantity, decimal UnitPriceInr)> deducted,
        string userId,
        string orderId,
        string correlationId,
        CancellationToken ct)
    {
        for (var i = deducted.Count - 1; i >= 0; i--)
        {
            var item = deducted[i];
            for (var attempt = 0; attempt < MaxETagRetries; attempt++)
            {
                var product = await _products.GetByIdAsync(item.ProductId, ct);
                if (product is null) break;

                var now = _clock.UtcNow;
                var oldStock = product.RestoreStock(item.Quantity, now);
                try
                {
                    await _products.ReplaceWithETagAsync(product, product.ETag, ct);
                    await _audit.AppendAsync(new AuditLogEntry
                    {
                        Id = Guid.NewGuid().ToString("N"),
                        EntityId = product.Id,
                        EntityType = "Product",
                        Actor = userId,
                        TimestampUtc = now,
                        Field = nameof(Product.StockQuantity),
                        OldValue = oldStock.ToString(),
                        NewValue = product.StockQuantity.ToString(),
                        Reason = $"{AuditReasons.OrderCompensation}:{orderId}",
                        CorrelationId = correlationId
                    }, ct);
                    break;
                }
                catch (ConcurrencyConflictException) when (attempt < MaxETagRetries - 1)
                {
                    // Retry compensation on ETag conflict
                }
            }
        }
    }
}
