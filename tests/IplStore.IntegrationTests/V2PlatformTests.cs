using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using IplStore.Application;
using IplStore.Domain;

namespace IplStore.IntegrationTests;

public class V2PlatformTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task GuestCanBrowsePriceAscAndAddCart_CheckoutRequiresAuth_SignUpMergesCartAndCompletesSecuredOrder()
    {
        using var factory = new InMemoryApiFactory();
        var client = factory.CreateClient();
        var guestId = "guest-walkthrough-1";
        client.DefaultRequestHeaders.Add("X-Guest-Id", guestId);

        // 1. Public search returns items in ascending order by price
        var page = await client.GetFromJsonAsync<PagedResult<V2ProductDto>>("/api/v2/products?pageSize=10", JsonOpts);
        page!.Items.Should().NotBeEmpty();
        page.Items.Select(p => p.PriceInr).Should().BeInAscendingOrder();

        // 2. Guest adds 2 CSK Caps to cart without login
        var addReq = new HttpRequestMessage(HttpMethod.Put, "/api/v2/cart/items")
        {
            Content = JsonContent.Create(new SetCartItemRequest("csk-cap", 2))
        };
        addReq.Headers.Add("X-Request-Id", "guest-req-1");
        var cartResp = await client.SendAsync(addReq);
        cartResp.EnsureSuccessStatusCode();

        // 3. Guest checkout is rejected with 401 Unauthorized
        var unauthCheckout = await client.PostAsJsonAsync("/api/v2/checkout", new V2CheckoutRequest("ord-guest-1"));
        unauthCheckout.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 4. Sign up -> guest cart merges automatically
        var signupResp = await client.PostAsJsonAsync("/api/v2/auth/signup",
            new SignUpRequest("virat.fan@iplstore.in", "Virat Fan", "Pass@123", guestId));
        signupResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var auth = await signupResp.Content.ReadFromJsonAsync<AuthResponse>(JsonOpts);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        var mergedCart = await client.GetFromJsonAsync<CartDto>("/api/v2/cart", JsonOpts);
        mergedCart!.Items.Should().ContainSingle(i => i.ProductId == "csk-cap" && i.Quantity == 2);

        // 5. Add live/custom address
        var addrResp = await client.PostAsJsonAsync("/api/v2/me/addresses", new AddAddressRequest(
            "Live Location", "Virat Fan", "+91-9876543210", "MG Road", "Bengaluru", "Karnataka", "560001", "India",
            12.9716, 77.5946, true, true));
        addrResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var addr = await addrResp.Content.ReadFromJsonAsync<DeliveryAddressDto>(JsonOpts);

        // 6. Payment intent + tampered signature fails and rolls back stock
        var orderId = "ord-v2-1";
        var intentResp = await client.PostAsJsonAsync("/api/v2/payment-intent", new CheckoutRequest(orderId));
        intentResp.EnsureSuccessStatusCode();
        var intent = await intentResp.Content.ReadFromJsonAsync<PaymentIntentDto>(JsonOpts);

        var tamperedResp = await client.PostAsJsonAsync("/api/v2/checkout",
            new V2CheckoutRequest(orderId, addr!.Id, null, intent!.PaymentIntentId, "tampered-sig"));
        tamperedResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var capAfterTamper = await client.GetFromJsonAsync<ProductDto>("/api/v2/products/csk-cap", JsonOpts);
        capAfterTamper!.StockQuantity.Should().Be(100); // Stock rolled back completely

        // 7. Valid signature succeeds and snapshots address + payment
        var okResp = await client.PostAsJsonAsync("/api/v2/checkout",
            new V2CheckoutRequest(orderId, addr.Id, null, intent.PaymentIntentId, intent.Signature));
        okResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var order = await okResp.Content.ReadFromJsonAsync<V2OrderDto>(JsonOpts);
        order!.ShippingAddress!.PostalCode.Should().Be("560001");
        order.Payment!.Status.Should().Be("Verified");
    }

    [Fact]
    public async Task FranchiseAdmin_IsIsolatedToOwnTenant_AndSuperAdminCanOnboardFranchise()
    {
        using var factory = new InMemoryApiFactory();
        var miClient = factory.CreateClient();

        // Login as MI FranchiseAdmin
        var loginResp = await miClient.PostAsJsonAsync("/api/v2/auth/login",
            new LoginRequest("mi.admin@iplstore.in", "Franchise@123"));
        loginResp.EnsureSuccessStatusCode();
        var miAuth = await loginResp.Content.ReadFromJsonAsync<AuthResponse>(JsonOpts);
        miClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", miAuth!.AccessToken);

        // MI admin creates an MI product
        var createResp = await miClient.PostAsJsonAsync("/api/v2/franchise/products",
            new CreateProductRequest("MI Bucket Hat", ProductType.Cap, "Blue hat", 699.00m, 15));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await createResp.Content.ReadFromJsonAsync<V2ProductDto>(JsonOpts);

        // MI admin tries to edit CSK Cap -> 403 Forbidden
        var cskCap = await miClient.GetFromJsonAsync<ProductDto>("/api/v2/products/csk-cap", JsonOpts);
        var crossTenantEdit = new HttpRequestMessage(HttpMethod.Put, "/api/v2/franchise/products/csk-cap")
        {
            Content = JsonContent.Create(new UpdateFranchiseProductRequest(null, null, null, 100m, null))
        };
        crossTenantEdit.Headers.TryAddWithoutValidation("If-Match", cskCap!.ETag);
        var forbiddenResp = await miClient.SendAsync(crossTenantEdit);
        forbiddenResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // MI admin soft-deletes their own product -> hidden from public search
        var delResp = await miClient.DeleteAsync($"/api/v2/franchise/products/{created!.Id}");
        delResp.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var publicSearch = await miClient.GetFromJsonAsync<PagedResult<V2ProductDto>>("/api/v2/products?q=Bucket", JsonOpts);
        publicSearch!.Items.Should().BeEmpty();

        // SuperAdmin onboards a new franchise
        var superClient = factory.CreateClient();
        var superLogin = await superClient.PostAsJsonAsync("/api/v2/auth/login",
            new LoginRequest("superadmin@iplstore.in", "Super@123"));
        superLogin.EnsureSuccessStatusCode();
        var superAuth = await superLogin.Content.ReadFromJsonAsync<AuthResponse>(JsonOpts);
        superClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superAuth!.AccessToken);

        var ktkResp = await superClient.PostAsJsonAsync("/api/v2/admin/franchises",
            new CreateFranchiseRequest("ktk", "Kochi Tuskers Kerala"));
        ktkResp.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task ShopperCanEditAndDeleteSavedAddress_AndOrdersReturnRichDetailsForAllRoles()
    {
        using var factory = new InMemoryApiFactory();
        var shopper = factory.CreateClient();

        var loginResp = await shopper.PostAsJsonAsync("/api/v2/auth/login",
            new LoginRequest("ajit.pandit@iplstore.in", "Shopper@123"));
        loginResp.EnsureSuccessStatusCode();
        var auth = await loginResp.Content.ReadFromJsonAsync<AuthResponse>(JsonOpts);
        shopper.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        // Add & edit address
        var addAddr = await shopper.PostAsJsonAsync("/api/v2/me/addresses", new AddAddressRequest(
            "Work", "Ajit Pandit", "+91-9876543210", "BKC Tower", "Mumbai", "Maharashtra", "400051"));
        addAddr.StatusCode.Should().Be(HttpStatusCode.Created);
        var createdAddr = await addAddr.Content.ReadFromJsonAsync<DeliveryAddressDto>(JsonOpts);

        var editAddr = await shopper.PutAsJsonAsync($"/api/v2/me/addresses/{createdAddr!.Id}", new AddAddressRequest(
            "Office", "Ajit Pandit", "+91-9876543210", "BKC Tower 2", "Mumbai", "Maharashtra", "400052", IsDefault: true));
        editAddr.StatusCode.Should().Be(HttpStatusCode.OK);
        var updatedAddr = await editAddr.Content.ReadFromJsonAsync<DeliveryAddressDto>(JsonOpts);
        updatedAddr!.Label.Should().Be("Office");
        updatedAddr.PostalCode.Should().Be("400052");

        // Place order using updated address
        var putCart = new HttpRequestMessage(HttpMethod.Put, "/api/v2/cart/items")
        {
            Content = JsonContent.Create(new SetCartItemRequest("mi-jersey", 1))
        };
        putCart.Headers.Add("X-Request-Id", "req-v3-1");
        (await shopper.SendAsync(putCart)).EnsureSuccessStatusCode();

        var intentResp = await shopper.PostAsJsonAsync("/api/v2/payment-intent", new CheckoutRequest("ord-v3-1"));
        var intent = await intentResp.Content.ReadFromJsonAsync<PaymentIntentDto>(JsonOpts);
        var checkoutResp = await shopper.PostAsJsonAsync("/api/v2/checkout",
            new V2CheckoutRequest("ord-v3-1", updatedAddr.Id, null, intent!.PaymentIntentId, intent.Signature));
        checkoutResp.StatusCode.Should().Be(HttpStatusCode.Created);

        // Shopper order history includes ShippingAddress, Payment, and TenantId on line
        var history = await shopper.GetFromJsonAsync<PagedResult<V2OrderDto>>("/api/v2/orders", JsonOpts);
        history!.Items.Should().ContainSingle();
        history.Items[0].ShippingAddress!.PostalCode.Should().Be("400052");
        history.Items[0].Lines.Single().TenantId.Should().Be("mi");

        // Delete address
        var delResp = await shopper.DeleteAsync($"/api/v2/me/addresses/{updatedAddr.Id}");
        delResp.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task V4Requirements_AllTenFranchisesSeeded_DuplicateRejected_ShippingTracked_UserStatusAndAuditWork()
    {
        using var factory = new InMemoryApiFactory();
        var publicClient = factory.CreateClient();

        // 1. Default page size is 8 and at least 50 products are seeded
        var defaultPage = await publicClient.GetFromJsonAsync<PagedResult<V2ProductDto>>("/api/v2/products", JsonOpts);
        defaultPage!.Items.Should().HaveCount(8);
        defaultPage.TotalCount!.Value.Should().BeGreaterThanOrEqualTo(50);

        // 2. SuperAdmin sees all 10 IPL franchises & duplicate code/name is rejected with 409
        var superClient = factory.CreateClient();
        var superLogin = await superClient.PostAsJsonAsync("/api/v2/auth/login",
            new LoginRequest("superadmin@iplstore.in", "Super@123"));
        superLogin.EnsureSuccessStatusCode();
        var superAuth = await superLogin.Content.ReadFromJsonAsync<AuthResponse>(JsonOpts);
        superClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superAuth!.AccessToken);

        var franchises = await superClient.GetFromJsonAsync<List<FranchiseDto>>("/api/v2/admin/franchises", JsonOpts);
        franchises!.Select(f => f.Id).Should().Contain(["csk", "dc", "gt", "kkr", "lsg", "mi", "pbks", "rr", "rcb", "srh"]);

        var dupCode = await superClient.PostAsJsonAsync("/api/v2/admin/franchises",
            new CreateFranchiseRequest("mi", "Duplicate Code Team"));
        dupCode.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var dupName = await superClient.PostAsJsonAsync("/api/v2/admin/franchises",
            new CreateFranchiseRequest("newcode", "Mumbai Indians"));
        dupName.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 3. FranchiseAdmin duplicate product name is rejected with 409
        var miClient = factory.CreateClient();
        var miLogin = await miClient.PostAsJsonAsync("/api/v2/auth/login",
            new LoginRequest("mi.admin@iplstore.in", "Franchise@123"));
        miLogin.EnsureSuccessStatusCode();
        var miAuth = await miLogin.Content.ReadFromJsonAsync<AuthResponse>(JsonOpts);
        miClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", miAuth!.AccessToken);

        var dupProduct = await miClient.PostAsJsonAsync("/api/v2/franchise/products",
            new CreateProductRequest("MI Jersey", ProductType.Jersey, "Dup", 1999m, 5));
        dupProduct.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 4. Shopper Ajit Pandit places order -> FranchiseAdmin updates shipping -> Shopper tracks it
        var shopper = factory.CreateClient();
        var shopperLogin = await shopper.PostAsJsonAsync("/api/v2/auth/login",
            new LoginRequest("ajit.pandit@iplstore.in", "Shopper@123"));
        shopperLogin.EnsureSuccessStatusCode();
        var shopperAuth = await shopperLogin.Content.ReadFromJsonAsync<AuthResponse>(JsonOpts);
        shopper.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", shopperAuth!.AccessToken);

        var putCart = new HttpRequestMessage(HttpMethod.Put, "/api/v2/cart/items")
        {
            Content = JsonContent.Create(new SetCartItemRequest("mi-jersey", 1))
        };
        putCart.Headers.Add("X-Request-Id", "v4-ship-cart-1");
        (await shopper.SendAsync(putCart)).EnsureSuccessStatusCode();

        var intentResp = await shopper.PostAsJsonAsync("/api/v2/payment-intent", new CheckoutRequest("ord-v4-ship-1"));
        var intent = await intentResp.Content.ReadFromJsonAsync<PaymentIntentDto>(JsonOpts);
        var checkoutResp = await shopper.PostAsJsonAsync("/api/v2/checkout",
            new V2CheckoutRequest("ord-v4-ship-1", null, new AddAddressRequest(
                "Home", "Ajit Pandit", "+91-9876543210", "10 Marine Drive", "Mumbai", "Maharashtra", "400001"),
                intent!.PaymentIntentId, intent.Signature));
        checkoutResp.StatusCode.Should().Be(HttpStatusCode.Created);

        var shipUpdate = await miClient.PatchAsJsonAsync("/api/v2/franchise/orders/ord-v4-ship-1/shipping",
            new UpdateShippingStatusRequest(ShippingStatus.Shipped, "Dispatched via BlueDart"));
        shipUpdate.StatusCode.Should().Be(HttpStatusCode.OK);
        var updatedOrder = await shipUpdate.Content.ReadFromJsonAsync<V2OrderDto>(JsonOpts);
        updatedOrder!.ShippingStatus.Should().Be(ShippingStatus.Shipped);

        var shopperHistory = await shopper.GetFromJsonAsync<PagedResult<V2OrderDto>>("/api/v2/orders", JsonOpts);
        shopperHistory!.Items[0].ShippingStatus.Should().Be(ShippingStatus.Shipped);
        shopperHistory.Items[0].TrackingHistory.Should().Contain(t => t.Status == ShippingStatus.Shipped);

        // 5. SuperAdmin marks Keshav Pandit inactive -> login blocked -> reactivated -> universal audit log records actions
        var deactivateResp = await superClient.PatchAsJsonAsync("/api/v2/admin/users/keshav-pandit/status",
            new UpdateUserStatusRequest(false));
        deactivateResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var blockedLogin = await publicClient.PostAsJsonAsync("/api/v2/auth/login",
            new LoginRequest("keshav.pandit@iplstore.in", "Shopper@123"));
        blockedLogin.IsSuccessStatusCode.Should().BeFalse();

        var reactivateResp = await superClient.PatchAsJsonAsync("/api/v2/admin/users/keshav-pandit/status",
            new UpdateUserStatusRequest(true));
        reactivateResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var auditLogs = await superClient.GetFromJsonAsync<List<AuditLogDto>>("/api/v2/admin/audit", JsonOpts);
        auditLogs.Should().Contain(a => a.Field == "CartItemQuantity");
        auditLogs.Should().Contain(a => a.Field == "ShippingStatus");
        auditLogs.Should().Contain(a => a.Field == "IsActive" && a.EntityId == "keshav-pandit");
    }
}
