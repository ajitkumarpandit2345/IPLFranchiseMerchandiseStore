using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using IplStore.Application;
using IplStore.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace IplStore.IntegrationTests;

public sealed class InMemoryApiFactory : WebApplicationFactory<Program>
{
    private readonly int _searchLimit;

    public InMemoryApiFactory(int searchLimit = 100)
    {
        _searchLimit = searchLimit;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Cosmos:StorageProvider"] = "InMemory",
                ["RateLimiting:SearchPermitLimit"] = _searchLimit.ToString(),
                ["RateLimiting:CheckoutPermitLimit"] = "100",
                ["RateLimiting:WindowSeconds"] = "60"
            });
        });
    }
}

public class StoreApiTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task ExampleWalkthrough_EndToEnd_BehavesAsSpecified()
    {
        using var factory = new InMemoryApiFactory();
        var asha = factory.CreateClient();
        asha.DefaultRequestHeaders.Add("X-User-Id", "asha");

        // 1. Open product list with pageSize=2
        var page1 = await asha.GetFromJsonAsync<PagedResult<ProductDto>>("/api/v1/products?pageSize=2", JsonOpts);
        page1.Should().NotBeNull();
        page1!.Items.Should().HaveCount(2);
        page1.TotalCount.Should().BeGreaterThan(2);
        page1.NextPageToken.Should().NotBeNullOrWhiteSpace();

        var page2 = await asha.GetFromJsonAsync<PagedResult<ProductDto>>(
            $"/api/v1/products?pageSize=2&continuationToken={Uri.EscapeDataString(page1.NextPageToken!)}", JsonOpts);
        page2!.Items.Should().HaveCount(2);
        page2.Items.Select(x => x.Id).Should().NotIntersectWith(page1.Items.Select(x => x.Id));

        // 2. Search with type=Cap and franchise=Chennai Super Kings
        var cskSearch = await asha.GetFromJsonAsync<PagedResult<ProductDto>>(
            "/api/v1/products?type=Cap&franchise=Chennai%20Super%20Kings", JsonOpts);
        cskSearch!.Items.Should().ContainSingle(p => p.Name == "CSK Cap" && p.PriceInr == 499.00m && p.StockStatus == StockStatus.InStock);

        // 3. Asha adds 2 MI Jerseys (3998), 3 CSK Caps (1497 -> 5495), and 1 KKR Signed Photo twice with same X-Request-Id
        (await PutCartAsync(asha, "mi-jersey", 2, "req-1")).TotalInr.Should().Be(3998.00m);
        (await PutCartAsync(asha, "csk-cap", 3, "req-2")).TotalInr.Should().Be(5495.00m);

        var photoFirst = await PutCartWithResponseAsync(asha, "kkr-signed-photo", 1, "req-3");
        photoFirst.Headers.GetValues("X-Idempotency-Replayed").Should().ContainSingle("false");
        var photoFirstDto = await photoFirst.Content.ReadFromJsonAsync<CartDto>(JsonOpts);
        photoFirstDto!.TotalInr.Should().Be(10494.00m);

        var photoRetry = await PutCartWithResponseAsync(asha, "kkr-signed-photo", 1, "req-3");
        photoRetry.Headers.GetValues("X-Idempotency-Replayed").Should().ContainSingle("true");
        var photoRetryDto = await photoRetry.Content.ReadFromJsonAsync<CartDto>(JsonOpts);
        photoRetryDto!.TotalInr.Should().Be(10494.00m);

        // 4. Asha checks out with orderId
        var orderId = "order-asha-1";
        var checkout1 = await asha.PostAsJsonAsync("/api/v1/checkout", new CheckoutRequest(orderId));
        checkout1.StatusCode.Should().Be(HttpStatusCode.Created);
        var order1 = await checkout1.Content.ReadFromJsonAsync<OrderDto>(JsonOpts);
        order1!.TotalInr.Should().Be(10494.00m);

        // 5. Retried checkout with same orderId returns same order, no second order
        var checkout2 = await asha.PostAsJsonAsync("/api/v1/checkout", new CheckoutRequest(orderId));
        checkout2.StatusCode.Should().Be(HttpStatusCode.OK);
        checkout2.Headers.GetValues("X-Idempotency-Replayed").Should().ContainSingle("true");
        var order2 = await checkout2.Content.ReadFromJsonAsync<OrderDto>(JsonOpts);
        order2!.OrderId.Should().Be(order1.OrderId);

        // 6. Admin raises CSK Cap price to 549.00 using ETag; Asha's past order stays 499.00
        var cskCap = await asha.GetFromJsonAsync<ProductDto>("/api/v1/products/csk-cap", JsonOpts);
        var admin = factory.CreateClient();
        admin.DefaultRequestHeaders.Add("X-Role", "admin");
        admin.DefaultRequestHeaders.Add("X-Actor", "admin-user");
        var patchReq = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/admin/products/csk-cap")
        {
            Content = JsonContent.Create(new UpdateProductRequest(549.00m, null, "seasonal_price_update"))
        };
        patchReq.Headers.TryAddWithoutValidation("If-Match", cskCap!.ETag);
        var patchResp = await admin.SendAsync(patchReq);
        patchResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var updatedCap = await asha.GetFromJsonAsync<ProductDto>("/api/v1/products/csk-cap", JsonOpts);
        updatedCap!.PriceInr.Should().Be(549.00m);

        var history = await asha.GetFromJsonAsync<PagedResult<OrderDto>>("/api/v1/orders", JsonOpts);
        history!.Items.Should().ContainSingle();
        history.Items[0].TotalInr.Should().Be(10494.00m);
        history.Items[0].Lines.Single(l => l.ProductId == "csk-cap").UnitPriceInr.Should().Be(499.00m);

        // Verify audit trail recorded the price change
        var audit = await admin.GetFromJsonAsync<List<AuditLogDto>>("/api/v1/admin/products/csk-cap/audit", JsonOpts);
        audit.Should().Contain(a => a.Field == "PriceInr" && a.OldValue == "499.00" && a.NewValue == "549.00" && a.Reason == "seasonal_price_update");
    }

    [Fact]
    public async Task ConcurrentCheckout_ForLastLimitedEditionItem_AllowsOnlyOneAndKeepsLoserStateConsistent()
    {
        using var factory = new InMemoryApiFactory();
        var admin = factory.CreateClient();
        admin.DefaultRequestHeaders.Add("X-Role", "admin");

        // Set KKR Signed Photo stock to 1
        var photo = await admin.GetFromJsonAsync<ProductDto>("/api/v1/products/kkr-signed-photo", JsonOpts);
        var setStockReq = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/admin/products/kkr-signed-photo")
        {
            Content = JsonContent.Create(new UpdateProductRequest(null, 1, "limit_to_1"))
        };
        setStockReq.Headers.TryAddWithoutValidation("If-Match", photo!.ETag);
        (await admin.SendAsync(setStockReq)).EnsureSuccessStatusCode();

        var asha = factory.CreateClient();
        asha.DefaultRequestHeaders.Add("X-User-Id", "asha");
        var ravi = factory.CreateClient();
        ravi.DefaultRequestHeaders.Add("X-User-Id", "ravi");

        // Asha has MI Jersey (2) + KKR Signed Photo (1); Ravi has KKR Signed Photo (1)
        await PutCartAsync(asha, "mi-jersey", 2, "asha-req-1");
        await PutCartAsync(asha, "kkr-signed-photo", 1, "asha-req-2");
        await PutCartAsync(ravi, "kkr-signed-photo", 1, "ravi-req-1");

        // Fire both checkouts concurrently
        var t1 = asha.PostAsJsonAsync("/api/v1/checkout", new CheckoutRequest("order-asha-race"));
        var t2 = ravi.PostAsJsonAsync("/api/v1/checkout", new CheckoutRequest("order-ravi-race"));
        var responses = await Task.WhenAll(t1, t2);

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(1);

        // KKR Signed Photo stock must be exactly 0 (never negative)
        var photoAfter = await admin.GetFromJsonAsync<ProductDto>("/api/v1/products/kkr-signed-photo", JsonOpts);
        photoAfter!.StockQuantity.Should().Be(0);

        // If Ravi won, Asha's MI Jersey stock must NOT have been deducted (50 remains)
        if (responses[1].StatusCode == HttpStatusCode.Created)
        {
            var miAfter = await admin.GetFromJsonAsync<ProductDto>("/api/v1/products/mi-jersey", JsonOpts);
            miAfter!.StockQuantity.Should().Be(50);

            var ashaCart = await asha.GetFromJsonAsync<CartDto>("/api/v1/cart", JsonOpts);
            ashaCart!.Items.Should().HaveCount(2);
        }
        else
        {
            var raviCart = await ravi.GetFromJsonAsync<CartDto>("/api/v1/cart", JsonOpts);
            raviCart!.Items.Should().ContainSingle(i => i.ProductId == "kkr-signed-photo");
        }
    }

    [Fact]
    public async Task AdminUpdate_WithStaleETag_Returns412PreconditionFailed()
    {
        using var factory = new InMemoryApiFactory();
        var admin = factory.CreateClient();
        admin.DefaultRequestHeaders.Add("X-Role", "admin");

        var req = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/admin/products/csk-cap")
        {
            Content = JsonContent.Create(new UpdateProductRequest(599.00m, null, "stale_test"))
        };
        req.Headers.TryAddWithoutValidation("If-Match", "stale-etag-value");

        var resp = await admin.SendAsync(req);
        resp.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task PriceChangeAfterAdd_BlocksCheckoutUntilAccepted()
    {
        using var factory = new InMemoryApiFactory();
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-User-Id", "asha");
        await PutCartAsync(client, "csk-cap", 2, "req-price-1");

        // Admin updates price
        var cap = await client.GetFromJsonAsync<ProductDto>("/api/v1/products/csk-cap", JsonOpts);
        var admin = factory.CreateClient();
        admin.DefaultRequestHeaders.Add("X-Role", "admin");
        var patch = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/admin/products/csk-cap")
        {
            Content = JsonContent.Create(new UpdateProductRequest(549.00m, null, "price_hike"))
        };
        patch.Headers.TryAddWithoutValidation("If-Match", cap!.ETag);
        (await admin.SendAsync(patch)).EnsureSuccessStatusCode();

        // Cart flags price change and checkout is rejected
        var cart = await client.GetFromJsonAsync<CartDto>("/api/v1/cart", JsonOpts);
        cart!.HasPriceChanges.Should().BeTrue();
        cart.CanCheckout.Should().BeFalse();

        var rejected = await client.PostAsJsonAsync("/api/v1/checkout", new CheckoutRequest("order-blocked"));
        rejected.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // User accepts new total, then checkout succeeds
        var acceptReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/cart/accept-price");
        acceptReq.Headers.Add("X-Request-Id", "req-accept-1");
        (await client.SendAsync(acceptReq)).EnsureSuccessStatusCode();

        var confirmed = await client.PostAsJsonAsync("/api/v1/checkout", new CheckoutRequest("order-accepted"));
        confirmed.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task RateLimiter_ExcessSearchRequests_Returns429WithRetryAfter()
    {
        using var factory = new InMemoryApiFactory(searchLimit: 2);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-User-Id", "rate-user");

        (await client.GetAsync("/api/v1/products")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/api/v1/products")).StatusCode.Should().Be(HttpStatusCode.OK);

        var third = await client.GetAsync("/api/v1/products");
        third.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        third.Headers.Contains("Retry-After").Should().BeTrue();
    }

    private static async Task<CartDto> PutCartAsync(HttpClient client, string productId, int qty, string requestId)
    {
        var resp = await PutCartWithResponseAsync(client, productId, qty, requestId);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<CartDto>(JsonOpts))!;
    }

    private static Task<HttpResponseMessage> PutCartWithResponseAsync(HttpClient client, string productId, int qty, string requestId)
    {
        var req = new HttpRequestMessage(HttpMethod.Put, "/api/v1/cart/items")
        {
            Content = JsonContent.Create(new SetCartItemRequest(productId, qty))
        };
        req.Headers.Add("X-Request-Id", requestId);
        return client.SendAsync(req);
    }
}
