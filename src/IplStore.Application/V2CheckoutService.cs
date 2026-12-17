using System.Text.Json;
using IplStore.Domain;

namespace IplStore.Application;

public sealed class V2CheckoutService
{
    private const string IdempotencyScope = "checkout-v2";
    private const int MaxETagRetries = 5;
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private readonly ICartRepository _carts;
    private readonly IProductRepository _products;
    private readonly IOrderRepository _orders;
    private readonly IUserRepository _users;
    private readonly IAuditRepository _audit;
    private readonly IIdempotencyStore _idempotency;
    private readonly ICheckoutSagaRepository _sagas;
    private readonly ITokenService _tokens;
    private readonly IClock _clock;

    public V2CheckoutService(
        ICartRepository carts,
        IProductRepository products,
        IOrderRepository orders,
        IUserRepository users,
        IAuditRepository audit,
        IIdempotencyStore idempotency,
        ICheckoutSagaRepository sagas,
        ITokenService tokens,
        IClock clock)
    {
        _carts = carts;
        _products = products;
        _orders = orders;
        _users = users;
        _audit = audit;
        _idempotency = idempotency;
        _sagas = sagas;
        _tokens = tokens;
        _clock = clock;
    }

    public async Task<PaymentIntentDto> CreatePaymentIntentAsync(string userId, string orderId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(orderId))
            throw new DomainValidationException(nameof(orderId), "OrderId is required.");

        var cart = await _carts.GetAsync(userId, ct);
        if (cart is null || cart.Items.Count == 0)
            throw new DomainValidationException("cart", "Cannot initiate payment for an empty cart.");

        var liveProducts = await _products.GetByIdsAsync(cart.Items.Select(x => x.ProductId), ct);
        var subtotal = cart.Items.Sum(i => (liveProducts.TryGetValue(i.ProductId, out var p) ? p.PriceInr : i.UnitPriceAtAdd) * i.Quantity);
        var total = decimal.Round(subtotal + PricingRules.CalculateShipping(subtotal), 2);
        return _tokens.CreatePaymentIntent(userId, orderId, total);
    }

    public async Task<IdempotentResponse<V2OrderDto>> CheckoutAsync(
        string userId,
        V2CheckoutRequest request,
        string correlationId,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.OrderId))
            throw new DomainValidationException(nameof(request.OrderId), "OrderId is required.");

        // 1. Idempotency replay
        var existingIdempotency = await _idempotency.GetAsync(userId, IdempotencyScope, request.OrderId, ct);
        if (existingIdempotency is not null)
        {
            var replayed = JsonSerializer.Deserialize<V2OrderDto>(existingIdempotency.ResponseJson, JsonOpts)!;
            return new IdempotentResponse<V2OrderDto>(200, replayed, true);
        }

        var existingOrder = await _orders.GetByOrderIdAsync(userId, request.OrderId, ct);
        if (existingOrder is not null)
            return new IdempotentResponse<V2OrderDto>(200, ToV2OrderDto(existingOrder), true);

        // 2. Resolve & validate delivery address
        var user = await _users.GetByIdAsync(userId, ct)
            ?? throw new ResourceNotFoundException("User", userId);

        DeliveryAddress shippingAddress;
        if (!string.IsNullOrWhiteSpace(request.AddressId))
        {
            shippingAddress = user.Addresses.FirstOrDefault(a => a.Id == request.AddressId)
                ?? throw new ResourceNotFoundException("DeliveryAddress", request.AddressId);
        }
        else if (request.CustomAddress is not null)
        {
            shippingAddress = new DeliveryAddress
            {
                Id = $"addr-{Guid.NewGuid():N}"[..16],
                Label = string.IsNullOrWhiteSpace(request.CustomAddress.Label) ? (request.CustomAddress.IsLiveLocation ? "Live Location" : "Custom") : request.CustomAddress.Label.Trim(),
                RecipientName = request.CustomAddress.RecipientName.Trim(),
                Phone = request.CustomAddress.Phone.Trim(),
                Line1 = request.CustomAddress.Line1.Trim(),
                City = request.CustomAddress.City.Trim(),
                State = request.CustomAddress.State.Trim(),
                PostalCode = request.CustomAddress.PostalCode.Trim(),
                Country = string.IsNullOrWhiteSpace(request.CustomAddress.Country) ? "India" : request.CustomAddress.Country.Trim(),
                Latitude = request.CustomAddress.Latitude,
                Longitude = request.CustomAddress.Longitude,
                IsLiveLocation = request.CustomAddress.IsLiveLocation
            };
            shippingAddress.Validate();
        }
        else
        {
            throw new DomainValidationException("address", "A saved addressId or customAddress is required to place an order.");
        }

        // 3. Load & pre-validate cart
        var cart = await _carts.GetAsync(userId, ct);
        if (cart is null || cart.Items.Count == 0)
            throw new DomainValidationException("cart", "Cannot checkout an empty cart.");

        var liveProducts = await _products.GetByIdsAsync(cart.Items.Select(x => x.ProductId), ct);
        var failures = new List<CheckoutLineFailure>();

        foreach (var item in cart.Items)
        {
            if (!liveProducts.TryGetValue(item.ProductId, out var product) || product.IsDeleted)
            {
                failures.Add(new CheckoutLineFailure(item.ProductId, item.ProductName, "product_not_found", "Product is no longer available.", item.Quantity, 0));
                continue;
            }
            if (product.PriceInr != item.UnitPriceAtAdd)
            {
                failures.Add(new CheckoutLineFailure(item.ProductId, product.Name, "price_changed", $"Price changed from ₹{item.UnitPriceAtAdd:F2} to ₹{product.PriceInr:F2}.", item.Quantity, product.StockQuantity));
            }
            if (product.StockQuantity < item.Quantity)
            {
                failures.Add(new CheckoutLineFailure(item.ProductId, product.Name, product.StockQuantity == 0 ? "out_of_stock" : "insufficient_stock", $"Requested {item.Quantity}, available {product.StockQuantity}.", item.Quantity, product.StockQuantity));
            }
        }

        if (failures.Count > 0)
            throw new CheckoutConflictException("Checkout rejected due to stock or price conflicts.", failures);

        var now = _clock.UtcNow;
        var saga = new CheckoutSaga
        {
            Id = $"{userId}:{request.OrderId}",
            OrderId = request.OrderId,
            UserId = userId,
            Status = SagaStatus.Pending,
            UpdatedAtUtc = now
        };
        await _sagas.SaveAsync(saga, ct);

        // 4. Deduct stock with ETag optimistic concurrency & Saga compensation
        var deducted = new List<(string ProductId, string TenantId, string ProductName, int Quantity, decimal UnitPriceInr)>();
        try
        {
            foreach (var item in cart.Items)
            {
                var updated = await DeductWithRetryAsync(item.ProductId, item.Quantity, now, ct);
                deducted.Add((updated.Id, updated.TenantId, updated.Name, item.Quantity, updated.PriceInr));
            }

            saga.Status = SagaStatus.StockReserved;
            saga.UpdatedAtUtc = _clock.UtcNow;
            await _sagas.SaveAsync(saga, ct);

            // 5. Verify secured payment signature
            var subtotal = deducted.Sum(d => decimal.Round(d.UnitPriceInr * d.Quantity, 2));
            var shipping = PricingRules.CalculateShipping(subtotal);
            var total = subtotal + shipping;

            if (string.IsNullOrWhiteSpace(request.PaymentIntentId) ||
                string.IsNullOrWhiteSpace(request.PaymentSignature) ||
                !_tokens.VerifyPaymentSignature(userId, request.OrderId, total, request.PaymentIntentId, request.PaymentSignature))
            {
                throw new DomainValidationException("payment", "Payment verification failed or signature is invalid.");
            }

            saga.Status = SagaStatus.PaymentVerified;
            saga.UpdatedAtUtc = _clock.UtcNow;
            await _sagas.SaveAsync(saga, ct);

            // 6. Persist immutable Order
            var orderLines = deducted.Select(d => new OrderLine
            {
                ProductId = d.ProductId,
                TenantId = d.TenantId,
                ProductName = d.ProductName,
                UnitPriceInr = d.UnitPriceInr,
                Quantity = d.Quantity,
                LineTotalInr = decimal.Round(d.UnitPriceInr * d.Quantity, 2)
            }).ToList();

            var order = new Order
            {
                Id = request.OrderId,
                OrderId = request.OrderId,
                UserId = userId,
                TenantIds = orderLines.Select(l => l.TenantId).Distinct().ToList(),
                Lines = orderLines,
                ShippingAddress = shippingAddress,
                Payment = new PaymentSummary
                {
                    PaymentIntentId = request.PaymentIntentId,
                    Method = "HmacVerifiedToken",
                    Status = "Verified",
                    VerifiedAtUtc = _clock.UtcNow
                },
                SubtotalInr = subtotal,
                ShippingInr = shipping,
                TotalInr = total,
                CreatedAtUtc = now,
                Status = OrderStatus.Confirmed,
                ShippingStatus = ShippingStatus.OrderPlaced,
                ShippingUpdatedAtUtc = now,
                TrackingHistory =
                [
                    new ShippingTrackingEntry
                    {
                        Status = ShippingStatus.OrderPlaced,
                        UpdatedBy = userId,
                        Note = "Order confirmed and placed.",
                        TimestampUtc = now
                    }
                ]
            };

            await _orders.CreateAsync(order, ct);

            foreach (var d in deducted)
            {
                var current = await _products.GetByIdAsync(d.ProductId, ct);
                var currentStock = current?.StockQuantity ?? 0;
                await _audit.AppendAsync(new AuditLogEntry
                {
                    Id = Guid.NewGuid().ToString("N"),
                    TenantId = d.TenantId,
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

            cart.Clear(now);
            await _carts.SaveAsync(cart, ct);

            saga.Status = SagaStatus.Completed;
            saga.UpdatedAtUtc = _clock.UtcNow;
            await _sagas.SaveAsync(saga, ct);

            var dto = ToV2OrderDto(order);
            await _idempotency.SaveAsync(new IdempotencyRecord
            {
                Id = $"{IdempotencyScope}:{userId}:{request.OrderId}",
                UserId = userId,
                Scope = IdempotencyScope,
                Key = request.OrderId,
                StatusCode = 201,
                ResponseJson = JsonSerializer.Serialize(dto, JsonOpts),
                CreatedAtUtc = now,
                Ttl = 604800
            }, ct);

            return new IdempotentResponse<V2OrderDto>(201, dto, false);
        }
        catch
        {
            saga.Status = SagaStatus.Compensating;
            saga.UpdatedAtUtc = _clock.UtcNow;
            await _sagas.SaveAsync(saga, ct);

            await CompensateAsync(deducted, userId, request.OrderId, correlationId, ct);

            saga.Status = SagaStatus.Failed;
            saga.UpdatedAtUtc = _clock.UtcNow;
            await _sagas.SaveAsync(saga, ct);
            throw;
        }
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
            }
        }

        throw new ConcurrencyConflictException($"High contention on product '{productId}'. Please retry checkout.");
    }

    private async Task CompensateAsync(
        List<(string ProductId, string TenantId, string ProductName, int Quantity, decimal UnitPriceInr)> deducted,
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
                        TenantId = item.TenantId,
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
                }
            }
        }
    }

    public static V2OrderDto ToV2OrderDto(Order o, string? filterTenantId = null)
    {
        var lines = string.IsNullOrWhiteSpace(filterTenantId)
            ? o.Lines
            : o.Lines.Where(l => string.Equals(l.TenantId, filterTenantId, StringComparison.OrdinalIgnoreCase)).ToList();

        return new V2OrderDto(
            o.OrderId,
            o.UserId,
            o.TenantIds,
            lines.Select(l => new OrderLineDto(l.ProductId, l.ProductName, l.UnitPriceInr, l.Quantity, l.LineTotalInr, l.TenantId)).ToList(),
            o.ShippingAddress is null ? null : AddressService.ToDto(o.ShippingAddress),
            o.Payment,
            o.SubtotalInr,
            o.ShippingInr,
            o.TotalInr,
            o.CreatedAtUtc,
            o.Status,
            o.ShippingStatus,
            o.ShippingUpdatedAtUtc == default ? o.CreatedAtUtc : o.ShippingUpdatedAtUtc,
            o.TrackingHistory.Select(t => new ShippingTrackingEntryDto(t.Status, t.UpdatedBy, t.Note, t.TimestampUtc)).ToList());
    }
}
