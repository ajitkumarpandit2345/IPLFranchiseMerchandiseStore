using IplStore.Application;
using IplStore.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace IplStore.Api.Controllers;

[ApiController]
[Route("api/v2/auth")]
public sealed class V2AuthController : ControllerBase
{
    private readonly AuthService _auth;

    public V2AuthController(AuthService auth) => _auth = auth;

    [HttpPost("signup")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> SignUp([FromBody] SignUpRequest request, CancellationToken ct)
    {
        var guestId = request.GuestId ?? Request.Headers["X-Guest-Id"].FirstOrDefault();
        var result = await _auth.SignUpAsync(request with { GuestId = guestId }, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var guestId = request.GuestId ?? Request.Headers["X-Guest-Id"].FirstOrDefault();
        var result = await _auth.LoginAsync(request with { GuestId = guestId }, ct);
        return Ok(result);
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserDto>> Me(CancellationToken ct)
    {
        var user = await _auth.GetMeAsync(HttpContext.GetAuthenticatedUserId(), ct);
        return Ok(user);
    }
}

[ApiController]
[Route("api/v2/me/addresses")]
[Authorize]
public sealed class V2AddressesController : ControllerBase
{
    private readonly AddressService _addresses;

    public V2AddressesController(AddressService addresses) => _addresses = addresses;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DeliveryAddressDto>>> List(CancellationToken ct)
    {
        return Ok(await _addresses.ListAsync(HttpContext.GetAuthenticatedUserId(), ct));
    }

    [HttpPost]
    public async Task<ActionResult<DeliveryAddressDto>> Add([FromBody] AddAddressRequest request, CancellationToken ct)
    {
        var created = await _addresses.AddAsync(HttpContext.GetAuthenticatedUserId(), request, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("{addressId}")]
    public async Task<ActionResult<DeliveryAddressDto>> Update(string addressId, [FromBody] AddAddressRequest request, CancellationToken ct)
    {
        return Ok(await _addresses.UpdateAsync(HttpContext.GetAuthenticatedUserId(), addressId, request, ct));
    }

    [HttpDelete("{addressId}")]
    public async Task<IActionResult> Delete(string addressId, CancellationToken ct)
    {
        await _addresses.DeleteAsync(HttpContext.GetAuthenticatedUserId(), addressId, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/v2/products")]
public sealed class V2ProductsController : ControllerBase
{
    private readonly FranchiseService _franchise;
    private readonly CatalogueService _catalogue;

    public V2ProductsController(FranchiseService franchise, CatalogueService catalogue)
    {
        _franchise = franchise;
        _catalogue = catalogue;
    }

    [HttpGet]
    [AllowAnonymous]
    [EnableRateLimiting("search")]
    public async Task<ActionResult<PagedResult<V2ProductDto>>> Search(
        [FromQuery] string? q,
        [FromQuery] ProductType? type,
        [FromQuery] string? franchise,
        [FromQuery] string? tenantId,
        [FromQuery] int pageSize = 8,
        [FromQuery] string? continuationToken = null,
        CancellationToken ct = default)
    {
        var result = await _franchise.SearchPublicPriceAscAsync(
            new V2ProductSearchQuery(q, type, franchise, tenantId, pageSize, continuationToken),
            ct);
        return Ok(result);
    }

    [HttpGet("{id}")]
    [AllowAnonymous]
    public async Task<ActionResult<ProductDto>> GetById(string id, CancellationToken ct)
    {
        var product = await _catalogue.GetByIdAsync(id, ct);
        if (!string.IsNullOrWhiteSpace(product.ETag))
            Response.Headers.ETag = product.ETag;
        return Ok(product);
    }
}

[ApiController]
[Route("api/v2/cart")]
public sealed class V2CartController : ControllerBase
{
    private readonly CartService _cart;

    public V2CartController(CartService cart) => _cart = cart;

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<CartDto>> Get(CancellationToken ct)
    {
        return Ok(await _cart.GetCartAsync(HttpContext.GetV2CartOwnerKey(), ct));
    }

    [HttpPut("items")]
    [AllowAnonymous]
    public async Task<ActionResult<CartDto>> SetItem([FromBody] SetCartItemRequest request, CancellationToken ct)
    {
        var requestId = Request.Headers["X-Request-Id"].FirstOrDefault() ?? string.Empty;
        var result = await _cart.SetItemAsync(HttpContext.GetV2CartOwnerKey(), requestId, request, ct);
        Response.Headers["X-Idempotency-Replayed"] = result.Replayed ? "true" : "false";
        return StatusCode(result.StatusCode, result.Body);
    }

    [HttpDelete("items/{productId}")]
    [AllowAnonymous]
    public async Task<ActionResult<CartDto>> RemoveItem(string productId, CancellationToken ct)
    {
        var requestId = Request.Headers["X-Request-Id"].FirstOrDefault() ?? string.Empty;
        var result = await _cart.RemoveItemAsync(HttpContext.GetV2CartOwnerKey(), requestId, productId, ct);
        Response.Headers["X-Idempotency-Replayed"] = result.Replayed ? "true" : "false";
        return StatusCode(result.StatusCode, result.Body);
    }

    [HttpPost("accept-price")]
    [AllowAnonymous]
    public async Task<ActionResult<CartDto>> AcceptPriceChanges(CancellationToken ct)
    {
        var requestId = Request.Headers["X-Request-Id"].FirstOrDefault() ?? string.Empty;
        var result = await _cart.AcceptPriceChangesAsync(HttpContext.GetV2CartOwnerKey(), requestId, ct);
        Response.Headers["X-Idempotency-Replayed"] = result.Replayed ? "true" : "false";
        return StatusCode(result.StatusCode, result.Body);
    }
}

[ApiController]
[Route("api/v2")]
[Authorize]
public sealed class V2CheckoutController : ControllerBase
{
    private readonly V2CheckoutService _checkout;
    private readonly OrderService _orders;

    public V2CheckoutController(V2CheckoutService checkout, OrderService orders)
    {
        _checkout = checkout;
        _orders = orders;
    }

    [HttpPost("payment-intent")]
    public async Task<ActionResult<PaymentIntentDto>> CreatePaymentIntent([FromBody] CheckoutRequest request, CancellationToken ct)
    {
        var intent = await _checkout.CreatePaymentIntentAsync(HttpContext.GetAuthenticatedUserId(), request.OrderId, ct);
        return Ok(intent);
    }

    [HttpPost("checkout")]
    [EnableRateLimiting("checkout")]
    public async Task<ActionResult<V2OrderDto>> Checkout([FromBody] V2CheckoutRequest request, CancellationToken ct)
    {
        var result = await _checkout.CheckoutAsync(
            HttpContext.GetAuthenticatedUserId(),
            request,
            HttpContext.GetCorrelationId(),
            ct);
        Response.Headers["X-Idempotency-Replayed"] = result.Replayed ? "true" : "false";
        return StatusCode(result.StatusCode, result.Body);
    }

    [HttpGet("orders")]
    public async Task<ActionResult<PagedResult<V2OrderDto>>> GetOrders(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? continuationToken = null,
        CancellationToken ct = default)
    {
        return Ok(await _orders.GetV2HistoryAsync(
            HttpContext.GetAuthenticatedUserId(),
            new OrderHistoryQuery(from, to, pageSize, continuationToken),
            ct));
    }
}

[ApiController]
[Route("api/v2/franchise")]
[Authorize(Roles = "FranchiseAdmin,SuperAdmin")]
public sealed class V2FranchiseController : ControllerBase
{
    private readonly FranchiseService _franchise;

    public V2FranchiseController(FranchiseService franchise) => _franchise = franchise;

    [HttpGet("products")]
    public async Task<ActionResult<IReadOnlyList<V2ProductDto>>> ListProducts([FromQuery] string? tenantId, CancellationToken ct)
    {
        var items = await _franchise.ListTenantProductsAsync(
            HttpContext.GetAuthenticatedRole(),
            HttpContext.GetAuthenticatedTenantId(),
            tenantId,
            ct);
        return Ok(items);
    }

    [HttpPost("products")]
    public async Task<ActionResult<V2ProductDto>> CreateProduct([FromBody] CreateProductRequest request, CancellationToken ct)
    {
        var created = await _franchise.CreateProductAsync(
            request,
            HttpContext.GetAuthenticatedUserId(),
            HttpContext.GetAuthenticatedRole(),
            HttpContext.GetAuthenticatedTenantId(),
            HttpContext.GetCorrelationId(),
            ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("products/{id}")]
    public async Task<ActionResult<V2ProductDto>> UpdateProduct(string id, [FromBody] UpdateFranchiseProductRequest request, CancellationToken ct)
    {
        var ifMatch = Request.Headers.IfMatch.FirstOrDefault() ?? string.Empty;
        var updated = await _franchise.UpdateProductAsync(
            id,
            request,
            ifMatch,
            HttpContext.GetAuthenticatedUserId(),
            HttpContext.GetAuthenticatedRole(),
            HttpContext.GetAuthenticatedTenantId(),
            HttpContext.GetCorrelationId(),
            ct);
        if (!string.IsNullOrWhiteSpace(updated.ETag))
            Response.Headers.ETag = updated.ETag;
        return Ok(updated);
    }

    [HttpDelete("products/{id}")]
    public async Task<IActionResult> DeleteProduct(string id, CancellationToken ct)
    {
        await _franchise.SoftDeleteProductAsync(
            id,
            HttpContext.GetAuthenticatedUserId(),
            HttpContext.GetAuthenticatedRole(),
            HttpContext.GetAuthenticatedTenantId(),
            HttpContext.GetCorrelationId(),
            ct);
        return NoContent();
    }

    [HttpGet("orders")]
    public async Task<ActionResult<IReadOnlyList<V2OrderDto>>> ListOrders([FromQuery] string? tenantId, CancellationToken ct)
    {
        var orders = await _franchise.ListTenantOrdersAsync(
            HttpContext.GetAuthenticatedRole(),
            HttpContext.GetAuthenticatedTenantId(),
            tenantId,
            ct);
        return Ok(orders);
    }

    [HttpPatch("orders/{orderId}/shipping")]
    public async Task<ActionResult<V2OrderDto>> UpdateShippingStatus(
        string orderId,
        [FromBody] UpdateShippingStatusRequest request,
        CancellationToken ct)
    {
        var updated = await _franchise.UpdateShippingStatusAsync(
            orderId,
            request,
            HttpContext.GetAuthenticatedUserId(),
            HttpContext.GetAuthenticatedRole(),
            HttpContext.GetAuthenticatedTenantId(),
            HttpContext.GetCorrelationId(),
            ct);
        return Ok(updated);
    }
}

[ApiController]
[Route("api/v2/admin")]
[Authorize(Roles = "SuperAdmin")]
public sealed class V2SuperAdminController : ControllerBase
{
    private readonly SuperAdminService _superAdmin;

    public V2SuperAdminController(SuperAdminService superAdmin) => _superAdmin = superAdmin;

    [HttpGet("franchises")]
    public async Task<ActionResult<IReadOnlyList<FranchiseDto>>> ListFranchises(CancellationToken ct) =>
        Ok(await _superAdmin.ListFranchisesAsync(ct));

    [HttpPost("franchises")]
    public async Task<ActionResult<FranchiseDto>> CreateFranchise([FromBody] CreateFranchiseRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _superAdmin.CreateFranchiseAsync(
            request,
            HttpContext.GetAuthenticatedUserId(),
            HttpContext.GetCorrelationId(),
            ct));

    [HttpPatch("franchises/{id}")]
    public async Task<ActionResult<FranchiseDto>> UpdateFranchise(string id, [FromBody] UpdateFranchiseRequest request, CancellationToken ct) =>
        Ok(await _superAdmin.UpdateFranchiseAsync(
            id,
            request,
            HttpContext.GetAuthenticatedUserId(),
            HttpContext.GetCorrelationId(),
            ct));

    [HttpGet("users")]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> ListUsers(CancellationToken ct) =>
        Ok(await _superAdmin.ListUsersAsync(ct));

    [HttpPost("users/franchise-admin")]
    public async Task<ActionResult<UserDto>> CreateFranchiseAdmin([FromBody] CreateFranchiseAdminRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _superAdmin.CreateFranchiseAdminAsync(
            request,
            HttpContext.GetAuthenticatedUserId(),
            HttpContext.GetCorrelationId(),
            ct));

    [HttpPatch("users/{userId}/status")]
    public async Task<ActionResult<UserDto>> UpdateUserStatus(
        string userId,
        [FromBody] UpdateUserStatusRequest request,
        CancellationToken ct) =>
        Ok(await _superAdmin.UpdateUserStatusAsync(
            userId,
            request,
            HttpContext.GetAuthenticatedUserId(),
            HttpContext.GetCorrelationId(),
            ct));

    [HttpGet("orders")]
    public async Task<ActionResult<IReadOnlyList<V2OrderDto>>> ListAllOrders(CancellationToken ct) =>
        Ok(await _superAdmin.ListAllOrdersAsync(ct));

    [HttpGet("audit")]
    public async Task<ActionResult<IReadOnlyList<AuditLogDto>>> ListAudit([FromQuery] int limit = 50, CancellationToken ct = default) =>
        Ok(await _superAdmin.ListAuditLogsAsync(limit, ct));
}
