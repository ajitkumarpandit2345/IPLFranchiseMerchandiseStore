using IplStore.Application;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace IplStore.Api.Controllers;

[ApiController]
[Route("api/v1/cart")]
public sealed class CartController : ControllerBase
{
    private readonly CartService _cart;

    public CartController(CartService cart)
    {
        _cart = cart;
    }

    [HttpGet]
    public async Task<ActionResult<CartDto>> Get(CancellationToken ct)
    {
        var cart = await _cart.GetCartAsync(HttpContext.GetUserId(), ct);
        return Ok(cart);
    }

    [HttpPut("items")]
    public async Task<ActionResult<CartDto>> SetItem(
        [FromBody] SetCartItemRequest request,
        CancellationToken ct)
    {
        var requestId = Request.Headers["X-Request-Id"].FirstOrDefault() ?? string.Empty;
        var result = await _cart.SetItemAsync(HttpContext.GetUserId(), requestId, request, ct);
        Response.Headers["X-Idempotency-Replayed"] = result.Replayed ? "true" : "false";
        return StatusCode(result.StatusCode, result.Body);
    }

    [HttpDelete("items/{productId}")]
    public async Task<ActionResult<CartDto>> RemoveItem(string productId, CancellationToken ct)
    {
        var requestId = Request.Headers["X-Request-Id"].FirstOrDefault() ?? string.Empty;
        var result = await _cart.RemoveItemAsync(HttpContext.GetUserId(), requestId, productId, ct);
        Response.Headers["X-Idempotency-Replayed"] = result.Replayed ? "true" : "false";
        return StatusCode(result.StatusCode, result.Body);
    }

    [HttpPost("accept-price")]
    public async Task<ActionResult<CartDto>> AcceptPriceChanges(CancellationToken ct)
    {
        var requestId = Request.Headers["X-Request-Id"].FirstOrDefault() ?? string.Empty;
        var result = await _cart.AcceptPriceChangesAsync(HttpContext.GetUserId(), requestId, ct);
        Response.Headers["X-Idempotency-Replayed"] = result.Replayed ? "true" : "false";
        return StatusCode(result.StatusCode, result.Body);
    }
}

[ApiController]
[Route("api/v1")]
public sealed class CheckoutController : ControllerBase
{
    private readonly CheckoutService _checkout;
    private readonly OrderService _orders;

    public CheckoutController(CheckoutService checkout, OrderService orders)
    {
        _checkout = checkout;
        _orders = orders;
    }

    [HttpPost("checkout")]
    [EnableRateLimiting("checkout")]
    public async Task<ActionResult<OrderDto>> Checkout(
        [FromBody] CheckoutRequest request,
        CancellationToken ct)
    {
        var result = await _checkout.CheckoutAsync(
            HttpContext.GetUserId(),
            request,
            HttpContext.GetCorrelationId(),
            ct);

        Response.Headers["X-Idempotency-Replayed"] = result.Replayed ? "true" : "false";
        return StatusCode(result.StatusCode, result.Body);
    }

    [HttpGet("orders")]
    public async Task<ActionResult<PagedResult<OrderDto>>> GetOrders(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? continuationToken = null,
        CancellationToken ct = default)
    {
        var result = await _orders.GetHistoryAsync(
            HttpContext.GetUserId(),
            new OrderHistoryQuery(from, to, pageSize, continuationToken),
            ct);
        return Ok(result);
    }

    [HttpGet("orders/{orderId}")]
    public async Task<ActionResult<OrderDto>> GetOrderById(string orderId, CancellationToken ct)
    {
        var order = await _orders.GetByIdAsync(HttpContext.GetUserId(), orderId, ct);
        return Ok(order);
    }
}
