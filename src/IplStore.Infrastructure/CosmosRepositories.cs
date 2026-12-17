using System.Net;
using IplStore.Application;
using IplStore.Domain;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IplStore.Infrastructure;

public sealed class CosmosProductRepository : IProductRepository
{
    private readonly Container _container;
    private readonly ILogger<CosmosProductRepository> _logger;

    public CosmosProductRepository(CosmosClient client, IOptions<CosmosOptions> options, ILogger<CosmosProductRepository> logger)
    {
        _container = client.GetContainer(options.Value.DatabaseName, CosmosContainers.Products);
        _logger = logger;
    }

    public async Task<PagedResult<Product>> SearchAsync(ProductSearchQuery query, CancellationToken ct)
    {
        var filters = new List<string>();
        var parameters = new List<(string Name, object Value)>();

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            filters.Add("CONTAINS(c.nameLower, @q)");
            parameters.Add(("@q", query.Q.ToLowerInvariant()));
        }

        if (query.Type.HasValue)
        {
            filters.Add("c.type = @type");
            parameters.Add(("@type", query.Type.Value.ToString()));
        }

        if (!string.IsNullOrWhiteSpace(query.Franchise))
        {
            filters.Add("STRINGEQUALS(c.franchise, @franchise, true)");
            parameters.Add(("@franchise", query.Franchise));
        }

        var whereClause = filters.Count > 0 ? $"WHERE {string.Join(" AND ", filters)} " : string.Empty;
        var sql = $"SELECT * FROM c {whereClause}ORDER BY c.id ASC";
        var countSql = $"SELECT VALUE COUNT(1) FROM c {whereClause}";

        var queryDef = new QueryDefinition(sql);
        var countDef = new QueryDefinition(countSql);
        foreach (var (name, value) in parameters)
        {
            queryDef = queryDef.WithParameter(name, value);
            countDef = countDef.WithParameter(name, value);
        }

        var items = new List<Product>();
        string? nextToken = null;
        using var iterator = _container.GetItemQueryIterator<ProductDocument>(
            queryDef,
            continuationToken: query.ContinuationToken,
            requestOptions: new QueryRequestOptions { MaxItemCount = query.PageSize });

        if (iterator.HasMoreResults)
        {
            var page = await iterator.ReadNextAsync(ct);
            _logger.LogInformation("Product search consumed {RU:F2} RUs", page.RequestCharge);
            items.AddRange(page.Select(d => d.ToDomain()));
            nextToken = page.ContinuationToken;
        }

        int? totalCount = null;
        using var countIterator = _container.GetItemQueryIterator<int>(countDef);
        if (countIterator.HasMoreResults)
        {
            var countPage = await countIterator.ReadNextAsync(ct);
            totalCount = countPage.FirstOrDefault();
        }

        return new PagedResult<Product>(items, nextToken, totalCount, query.PageSize);
    }

    public async Task<PagedResult<Product>> SearchPriceAscAsync(V2ProductSearchQuery query, CancellationToken ct)
    {
        var filters = new List<string> { "(NOT IS_DEFINED(c.isDeleted) OR c.isDeleted = false)" };
        var parameters = new List<(string Name, object Value)>();

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            filters.Add("CONTAINS(c.nameLower, @q)");
            parameters.Add(("@q", query.Q.ToLowerInvariant()));
        }
        if (query.Type.HasValue)
        {
            filters.Add("c.type = @type");
            parameters.Add(("@type", query.Type.Value.ToString()));
        }
        if (!string.IsNullOrWhiteSpace(query.Franchise))
        {
            filters.Add("STRINGEQUALS(c.franchise, @franchise, true)");
            parameters.Add(("@franchise", query.Franchise));
        }
        if (!string.IsNullOrWhiteSpace(query.TenantId))
        {
            filters.Add("c.tenantId = @tenantId");
            parameters.Add(("@tenantId", query.TenantId));
        }

        var whereClause = $"WHERE {string.Join(" AND ", filters)} ";
        var sql = $"SELECT * FROM c {whereClause}ORDER BY c.priceInr ASC, c.id ASC";
        var countSql = $"SELECT VALUE COUNT(1) FROM c {whereClause}";

        var queryDef = new QueryDefinition(sql);
        var countDef = new QueryDefinition(countSql);
        foreach (var (name, value) in parameters)
        {
            queryDef = queryDef.WithParameter(name, value);
            countDef = countDef.WithParameter(name, value);
        }

        var items = new List<Product>();
        string? nextToken = null;
        using var iterator = _container.GetItemQueryIterator<ProductDocument>(
            queryDef,
            continuationToken: query.ContinuationToken,
            requestOptions: new QueryRequestOptions { MaxItemCount = query.PageSize });

        if (iterator.HasMoreResults)
        {
            var page = await iterator.ReadNextAsync(ct);
            items.AddRange(page.Select(d => d.ToDomain()));
            nextToken = page.ContinuationToken;
        }

        int? totalCount = null;
        using var countIterator = _container.GetItemQueryIterator<int>(countDef);
        if (countIterator.HasMoreResults)
        {
            var countPage = await countIterator.ReadNextAsync(ct);
            totalCount = countPage.FirstOrDefault();
        }

        return new PagedResult<Product>(items, nextToken, totalCount, query.PageSize);
    }

    public async Task<IReadOnlyList<Product>> ListByTenantAsync(string tenantId, bool includeDeleted, CancellationToken ct)
    {
        var sql = includeDeleted
            ? "SELECT * FROM c WHERE c.tenantId = @tenantId ORDER BY c.priceInr ASC"
            : "SELECT * FROM c WHERE c.tenantId = @tenantId AND (NOT IS_DEFINED(c.isDeleted) OR c.isDeleted = false) ORDER BY c.priceInr ASC";

        var queryDef = new QueryDefinition(sql).WithParameter("@tenantId", tenantId);
        var items = new List<Product>();
        using var iterator = _container.GetItemQueryIterator<ProductDocument>(queryDef);
        while (iterator.HasMoreResults)
        {
            var page = await iterator.ReadNextAsync(ct);
            items.AddRange(page.Select(d => d.ToDomain()));
        }
        return items;
    }

    public async Task<Product?> GetByIdAsync(string id, CancellationToken ct)
    {
        try
        {
            var response = await _container.ReadItemAsync<ProductDocument>(id, new PartitionKey(id), cancellationToken: ct);
            _logger.LogDebug("Read product {ProductId} consumed {RU:F2} RUs", id, response.RequestCharge);
            return response.Resource.ToDomain();
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<IReadOnlyDictionary<string, Product>> GetByIdsAsync(IEnumerable<string> ids, CancellationToken ct)
    {
        var distinctIds = ids.Distinct().ToArray();
        if (distinctIds.Length == 0)
        {
            return new Dictionary<string, Product>();
        }

        var tasks = distinctIds.Select(id => GetByIdAsync(id, ct));
        var results = await Task.WhenAll(tasks);
        return results.Where(p => p is not null).ToDictionary(p => p!.Id, p => p!);
    }

    public async Task<Product> UpsertAsync(Product product, CancellationToken ct)
    {
        var doc = ProductDocument.FromDomain(product);
        var response = await _container.UpsertItemAsync(doc, new PartitionKey(doc.Id), cancellationToken: ct);
        return response.Resource.ToDomain();
    }

    public async Task<Product> ReplaceWithETagAsync(Product product, string etag, CancellationToken ct)
    {
        var doc = ProductDocument.FromDomain(product);
        try
        {
            var response = await _container.ReplaceItemAsync(
                doc,
                doc.Id,
                new PartitionKey(doc.Id),
                new ItemRequestOptions { IfMatchEtag = etag },
                ct);
            _logger.LogDebug("Replaced product {ProductId} consumed {RU:F2} RUs", doc.Id, response.RequestCharge);
            return response.Resource.ToDomain();
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.PreconditionFailed)
        {
            throw new ConcurrencyConflictException($"Optimistic concurrency conflict updating product '{product.Id}'.");
        }
    }
}

public sealed class CosmosCartRepository : ICartRepository
{
    private readonly Container _container;

    public CosmosCartRepository(CosmosClient client, IOptions<CosmosOptions> options)
    {
        _container = client.GetContainer(options.Value.DatabaseName, CosmosContainers.Carts);
    }

    public async Task<Cart?> GetAsync(string userId, CancellationToken ct)
    {
        try
        {
            var response = await _container.ReadItemAsync<CartDocument>(userId, new PartitionKey(userId), cancellationToken: ct);
            return response.Resource.ToDomain();
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<Cart> SaveAsync(Cart cart, CancellationToken ct)
    {
        var doc = CartDocument.FromDomain(cart);
        var response = await _container.UpsertItemAsync(doc, new PartitionKey(doc.UserId), cancellationToken: ct);
        return response.Resource.ToDomain();
    }
}

public sealed class CosmosOrderRepository : IOrderRepository
{
    private readonly Container _container;

    public CosmosOrderRepository(CosmosClient client, IOptions<CosmosOptions> options)
    {
        _container = client.GetContainer(options.Value.DatabaseName, CosmosContainers.Orders);
    }

    public async Task<Order> CreateAsync(Order order, CancellationToken ct)
    {
        var doc = OrderDocument.FromDomain(order);
        var response = await _container.CreateItemAsync(doc, new PartitionKey(doc.UserId), cancellationToken: ct);
        return response.Resource.ToDomain();
    }

    public async Task<Order> UpdateAsync(Order order, CancellationToken ct)
    {
        var doc = OrderDocument.FromDomain(order);
        var response = await _container.UpsertItemAsync(doc, new PartitionKey(doc.UserId), cancellationToken: ct);
        return response.Resource.ToDomain();
    }

    public async Task<Order?> GetByOrderIdAsync(string userId, string orderId, CancellationToken ct)
    {
        try
        {
            var response = await _container.ReadItemAsync<OrderDocument>(orderId, new PartitionKey(userId), cancellationToken: ct);
            return response.Resource.ToDomain();
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<Order?> GetByIdGlobalAsync(string orderId, CancellationToken ct)
    {
        var queryDef = new QueryDefinition("SELECT * FROM c WHERE c.orderId = @orderId")
            .WithParameter("@orderId", orderId);
        using var iterator = _container.GetItemQueryIterator<OrderDocument>(queryDef);
        if (iterator.HasMoreResults)
        {
            var page = await iterator.ReadNextAsync(ct);
            return page.FirstOrDefault()?.ToDomain();
        }
        return null;
    }

    public async Task<PagedResult<Order>> ListByUserAsync(string userId, OrderHistoryQuery query, CancellationToken ct)
    {
        var filters = new List<string> { "c.userId = @userId" };
        var parameters = new List<(string Name, object Value)> { ("@userId", userId) };

        if (query.FromUtc.HasValue)
        {
            filters.Add("c.createdAtUtc >= @fromUtc");
            parameters.Add(("@fromUtc", query.FromUtc.Value));
        }

        if (query.ToUtc.HasValue)
        {
            filters.Add("c.createdAtUtc <= @toUtc");
            parameters.Add(("@toUtc", query.ToUtc.Value));
        }

        var sql = $"SELECT * FROM c WHERE {string.Join(" AND ", filters)} ORDER BY c.createdAtUtc DESC";
        var queryDef = new QueryDefinition(sql);
        foreach (var (name, value) in parameters)
        {
            queryDef = queryDef.WithParameter(name, value);
        }

        var items = new List<Order>();
        string? nextToken = null;

        using var iterator = _container.GetItemQueryIterator<OrderDocument>(
            queryDef,
            continuationToken: query.ContinuationToken,
            requestOptions: new QueryRequestOptions
            {
                PartitionKey = new PartitionKey(userId),
                MaxItemCount = query.PageSize
            });

        if (iterator.HasMoreResults)
        {
            var page = await iterator.ReadNextAsync(ct);
            items.AddRange(page.Select(d => d.ToDomain()));
            nextToken = page.ContinuationToken;
        }

        return new PagedResult<Order>(items, nextToken, null, query.PageSize);
    }

    public async Task<IReadOnlyList<Order>> ListByTenantAsync(string tenantId, CancellationToken ct)
    {
        var queryDef = new QueryDefinition("SELECT * FROM c WHERE ARRAY_CONTAINS(c.tenantIds, @tenantId) ORDER BY c.createdAtUtc DESC")
            .WithParameter("@tenantId", tenantId);
        var items = new List<Order>();
        using var iterator = _container.GetItemQueryIterator<OrderDocument>(queryDef);
        while (iterator.HasMoreResults)
        {
            var page = await iterator.ReadNextAsync(ct);
            items.AddRange(page.Select(d => d.ToDomain()));
        }
        return items;
    }

    public async Task<IReadOnlyList<Order>> ListAllAsync(CancellationToken ct)
    {
        var queryDef = new QueryDefinition("SELECT * FROM c ORDER BY c.createdAtUtc DESC");
        var items = new List<Order>();
        using var iterator = _container.GetItemQueryIterator<OrderDocument>(queryDef);
        while (iterator.HasMoreResults)
        {
            var page = await iterator.ReadNextAsync(ct);
            items.AddRange(page.Select(d => d.ToDomain()));
        }
        return items;
    }
}

public sealed class CosmosAuditRepository : IAuditRepository
{
    private readonly Container _container;

    public CosmosAuditRepository(CosmosClient client, IOptions<CosmosOptions> options)
    {
        _container = client.GetContainer(options.Value.DatabaseName, CosmosContainers.AuditLogs);
    }

    public async Task AppendAsync(AuditLogEntry entry, CancellationToken ct)
    {
        var doc = AuditDocument.FromDomain(entry);
        await _container.CreateItemAsync(doc, new PartitionKey(doc.EntityId), cancellationToken: ct);
    }

    public async Task<IReadOnlyList<AuditLogEntry>> ListByEntityAsync(string entityId, CancellationToken ct)
    {
        var queryDef = new QueryDefinition("SELECT * FROM c WHERE c.entityId = @entityId ORDER BY c.timestampUtc DESC")
            .WithParameter("@entityId", entityId);

        var items = new List<AuditLogEntry>();
        using var iterator = _container.GetItemQueryIterator<AuditDocument>(
            queryDef,
            requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(entityId) });

        while (iterator.HasMoreResults)
        {
            var page = await iterator.ReadNextAsync(ct);
            items.AddRange(page.Select(d => d.ToDomain()));
        }

        return items;
    }

    public async Task<IReadOnlyList<AuditLogEntry>> ListAllAsync(int limit, CancellationToken ct)
    {
        var queryDef = new QueryDefinition("SELECT TOP @limit * FROM c ORDER BY c.timestampUtc DESC")
            .WithParameter("@limit", limit);
        var items = new List<AuditLogEntry>();
        using var iterator = _container.GetItemQueryIterator<AuditDocument>(queryDef);
        while (iterator.HasMoreResults)
        {
            var page = await iterator.ReadNextAsync(ct);
            items.AddRange(page.Select(d => d.ToDomain()));
        }
        return items;
    }
}

public sealed class CosmosIdempotencyStore : IIdempotencyStore
{
    private readonly Container _container;

    public CosmosIdempotencyStore(CosmosClient client, IOptions<CosmosOptions> options)
    {
        _container = client.GetContainer(options.Value.DatabaseName, CosmosContainers.Idempotency);
    }

    public async Task<IdempotencyRecord?> GetAsync(string userId, string scope, string key, CancellationToken ct)
    {
        var id = $"{scope}:{userId}:{key}";
        try
        {
            var response = await _container.ReadItemAsync<IdempotencyDocument>(id, new PartitionKey(userId), cancellationToken: ct);
            return response.Resource.ToDomain();
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task SaveAsync(IdempotencyRecord record, CancellationToken ct)
    {
        var doc = IdempotencyDocument.FromDomain(record);
        await _container.UpsertItemAsync(doc, new PartitionKey(doc.UserId), cancellationToken: ct);
    }
}

public sealed class CosmosUserRepository : IUserRepository
{
    private readonly Container _container;

    public CosmosUserRepository(CosmosClient client, IOptions<CosmosOptions> options)
    {
        _container = client.GetContainer(options.Value.DatabaseName, CosmosContainers.Users);
    }

    public async Task<AppUser?> GetByIdAsync(string id, CancellationToken ct)
    {
        try
        {
            var resp = await _container.ReadItemAsync<UserDocument>(id, new PartitionKey(id), cancellationToken: ct);
            return resp.Resource.ToDomain();
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<AppUser?> GetByEmailAsync(string email, CancellationToken ct)
    {
        var queryDef = new QueryDefinition("SELECT * FROM c WHERE c.emailLower = @email")
            .WithParameter("@email", email.Trim().ToLowerInvariant());
        using var iterator = _container.GetItemQueryIterator<UserDocument>(queryDef);
        if (iterator.HasMoreResults)
        {
            var page = await iterator.ReadNextAsync(ct);
            return page.FirstOrDefault()?.ToDomain();
        }
        return null;
    }

    public async Task<AppUser> CreateAsync(AppUser user, CancellationToken ct)
    {
        var doc = UserDocument.FromDomain(user);
        var resp = await _container.CreateItemAsync(doc, new PartitionKey(doc.Id), cancellationToken: ct);
        return resp.Resource.ToDomain();
    }

    public async Task<AppUser> UpdateAsync(AppUser user, CancellationToken ct)
    {
        var doc = UserDocument.FromDomain(user);
        var resp = await _container.UpsertItemAsync(doc, new PartitionKey(doc.Id), cancellationToken: ct);
        return resp.Resource.ToDomain();
    }

    public async Task<IReadOnlyList<AppUser>> ListAsync(CancellationToken ct)
    {
        var items = new List<AppUser>();
        using var iterator = _container.GetItemQueryIterator<UserDocument>("SELECT * FROM c");
        while (iterator.HasMoreResults)
        {
            var page = await iterator.ReadNextAsync(ct);
            items.AddRange(page.Select(d => d.ToDomain()));
        }
        return items;
    }
}

public sealed class CosmosFranchiseRepository : IFranchiseRepository
{
    private readonly Container _container;

    public CosmosFranchiseRepository(CosmosClient client, IOptions<CosmosOptions> options)
    {
        _container = client.GetContainer(options.Value.DatabaseName, CosmosContainers.Franchises);
    }

    public async Task<Franchise?> GetByIdAsync(string id, CancellationToken ct)
    {
        try
        {
            var resp = await _container.ReadItemAsync<FranchiseDocument>(id, new PartitionKey(id), cancellationToken: ct);
            return resp.Resource.ToDomain();
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<Franchise>> ListAsync(CancellationToken ct)
    {
        var items = new List<Franchise>();
        using var iterator = _container.GetItemQueryIterator<FranchiseDocument>("SELECT * FROM c ORDER BY c.name ASC");
        while (iterator.HasMoreResults)
        {
            var page = await iterator.ReadNextAsync(ct);
            items.AddRange(page.Select(d => d.ToDomain()));
        }
        return items;
    }

    public async Task<Franchise> CreateAsync(Franchise franchise, CancellationToken ct)
    {
        var doc = FranchiseDocument.FromDomain(franchise);
        var resp = await _container.CreateItemAsync(doc, new PartitionKey(doc.Id), cancellationToken: ct);
        return resp.Resource.ToDomain();
    }

    public async Task<Franchise> UpdateAsync(Franchise franchise, CancellationToken ct)
    {
        var doc = FranchiseDocument.FromDomain(franchise);
        var resp = await _container.UpsertItemAsync(doc, new PartitionKey(doc.Id), cancellationToken: ct);
        return resp.Resource.ToDomain();
    }
}

public sealed class CosmosCheckoutSagaRepository : ICheckoutSagaRepository
{
    private readonly Container _container;

    public CosmosCheckoutSagaRepository(CosmosClient client, IOptions<CosmosOptions> options)
    {
        _container = client.GetContainer(options.Value.DatabaseName, CosmosContainers.CheckoutSagas);
    }

    public async Task<CheckoutSaga?> GetAsync(string userId, string orderId, CancellationToken ct)
    {
        var id = $"{userId}:{orderId}";
        try
        {
            var resp = await _container.ReadItemAsync<CheckoutSagaDocument>(id, new PartitionKey(userId), cancellationToken: ct);
            return resp.Resource.ToDomain();
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task SaveAsync(CheckoutSaga saga, CancellationToken ct)
    {
        var doc = CheckoutSagaDocument.FromDomain(saga);
        await _container.UpsertItemAsync(doc, new PartitionKey(doc.UserId), cancellationToken: ct);
    }
}
