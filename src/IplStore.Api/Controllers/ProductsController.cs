using IplStore.Application;
using IplStore.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace IplStore.Api.Controllers;

[ApiController]
[Route("api/v1/products")]
public sealed class ProductsController : ControllerBase
{
    private readonly CatalogueService _catalogue;

    public ProductsController(CatalogueService catalogue)
    {
        _catalogue = catalogue;
    }

    [HttpGet]
    [EnableRateLimiting("search")]
    public async Task<ActionResult<PagedResult<ProductDto>>> Search(
        [FromQuery] string? q,
        [FromQuery] ProductType? type,
        [FromQuery] string? franchise,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? continuationToken = null,
        CancellationToken ct = default)
    {
        var result = await _catalogue.SearchAsync(
            new ProductSearchQuery(q, type, franchise, pageSize, continuationToken),
            ct);
        return Ok(result);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ProductDto>> GetById(string id, CancellationToken ct)
    {
        var product = await _catalogue.GetByIdAsync(id, ct);
        if (!string.IsNullOrWhiteSpace(product.ETag))
        {
            Response.Headers.ETag = product.ETag;
        }
        return Ok(product);
    }
}

[ApiController]
[Route("api/v1/admin/products")]
public sealed class AdminProductsController : ControllerBase
{
    private readonly CatalogueService _catalogue;

    public AdminProductsController(CatalogueService catalogue)
    {
        _catalogue = catalogue;
    }

    [HttpPatch("{id}")]
    public async Task<ActionResult<ProductDto>> Update(
        string id,
        [FromBody] UpdateProductRequest request,
        CancellationToken ct)
    {
        if (!HttpContext.IsAdmin())
        {
            return Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Forbidden",
                detail: "Admin role (X-Role: admin) is required to update catalogue items.");
        }

        var ifMatch = Request.Headers.IfMatch.FirstOrDefault() ?? string.Empty;
        var actor = HttpContext.Request.Headers["X-Actor"].FirstOrDefault() ?? "admin";
        var updated = await _catalogue.UpdateProductAsync(
            id,
            request,
            ifMatch,
            actor,
            HttpContext.GetCorrelationId(),
            ct);

        if (!string.IsNullOrWhiteSpace(updated.ETag))
        {
            Response.Headers.ETag = updated.ETag;
        }
        return Ok(updated);
    }

    [HttpGet("{id}/audit")]
    public async Task<ActionResult<IReadOnlyList<AuditLogDto>>> GetAuditTrail(string id, CancellationToken ct)
    {
        if (!HttpContext.IsAdmin())
        {
            return Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Forbidden",
                detail: "Admin role (X-Role: admin) is required to view audit logs.");
        }

        var entries = await _catalogue.GetAuditTrailAsync(id, ct);
        return Ok(entries);
    }
}
