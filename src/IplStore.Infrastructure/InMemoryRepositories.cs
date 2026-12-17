using System.Collections.Concurrent;
using System.Text;
using IplStore.Application;
using IplStore.Domain;

namespace IplStore.Infrastructure;

/// <summary>
/// Thread-safe in-memory storage provider with ETag optimistic concurrency and continuation-token paging.
/// Used for fast, deterministic automated tests without requiring a running Cosmos DB Emulator.
/// </summary>
public sealed class InMemoryStoreState
{
    public object Gate { get; } = new();
    public Dictionary<string, Product> Products { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, Cart> Carts { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, List<Order>> OrdersByUser { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, List<AuditLogEntry>> AuditByEntity { get; } = new(StringComparer.Ordinal);
    public ConcurrentDictionary<string, IdempotencyRecord> Idempotency { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, AppUser> Users { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, Franchise> Franchises { get; } = new(StringComparer.OrdinalIgnoreCase);
    public ConcurrentDictionary<string, CheckoutSaga> Sagas { get; } = new(StringComparer.Ordinal);

    public InMemoryStoreState(IPasswordHasher hasher)
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var f in SeedCatalogue.GetDefaultFranchises(now))
        {
            Franchises[f.Id] = f;
        }
        foreach (var u in SeedCatalogue.GetDefaultUsers(now, hasher))
        {
            Users[u.Id] = u;
        }
        foreach (var p in SeedCatalogue.GetDefaultProducts(now))
        {
            p.ETag = Guid.NewGuid().ToString("N");
            Products[p.Id] = CloneProduct(p);
        }
    }

    internal static Product CloneProduct(Product p) => new()
    {
        Id = p.Id,
        TenantId = p.TenantId,
        Name = p.Name,
        NameLower = p.Name.ToLowerInvariant(),
        Type = p.Type,
        Franchise = p.Franchise,
        Description = p.Description,
        PriceInr = p.PriceInr,
        StockQuantity = p.StockQuantity,
        IsLimitedEdition = p.IsLimitedEdition,
        EditionSize = p.EditionSize,
        IsDeleted = p.IsDeleted,
        CreatedBy = p.CreatedBy,
        UpdatedAtUtc = p.UpdatedAtUtc,
        ETag = p.ETag
    };

    internal static Cart CloneCart(Cart c) => new()
    {
        Id = c.Id,
        UserId = c.UserId,
        UpdatedAtUtc = c.UpdatedAtUtc,
        ETag = c.ETag,
        Items = c.Items.Select(i => new CartItem
        {
            ProductId = i.ProductId,
            ProductName = i.ProductName,
            UnitPriceAtAdd = i.UnitPriceAtAdd,
            Quantity = i.Quantity,
            PriceAccepted = i.PriceAccepted
        }).ToList()
    };
}

public sealed class InMemoryProductRepository : IProductRepository
{
    private readonly InMemoryStoreState _state;

    public InMemoryProductRepository(InMemoryStoreState state) => _state = state;

    public Task<PagedResult<Product>> SearchAsync(ProductSearchQuery query, CancellationToken ct)
    {
        List<Product> filtered;
        lock (_state.Gate)
        {
            IEnumerable<Product> q = _state.Products.Values;
            if (!string.IsNullOrWhiteSpace(query.Q))
            {
                q = q.Where(p => p.Name.Contains(query.Q, StringComparison.OrdinalIgnoreCase));
            }
            if (query.Type.HasValue)
            {
                q = q.Where(p => p.Type == query.Type.Value);
            }
            if (!string.IsNullOrWhiteSpace(query.Franchise))
            {
                q = q.Where(p => string.Equals(p.Franchise, query.Franchise, StringComparison.OrdinalIgnoreCase));
            }

            filtered = q.OrderBy(p => p.Id, StringComparer.Ordinal).Select(InMemoryStoreState.CloneProduct).ToList();
        }

        var totalCount = filtered.Count;
        IEnumerable<Product> afterCursor = filtered;
        if (!string.IsNullOrWhiteSpace(query.ContinuationToken))
        {
            var lastId = Encoding.UTF8.GetString(Convert.FromBase64String(query.ContinuationToken));
            afterCursor = afterCursor.Where(p => string.Compare(p.Id, lastId, StringComparison.Ordinal) > 0);
        }

        var page = afterCursor.Take(query.PageSize + 1).ToList();
        string? nextToken = null;
        if (page.Count > query.PageSize)
        {
            page.RemoveAt(page.Count - 1);
            nextToken = Convert.ToBase64String(Encoding.UTF8.GetBytes(page[^1].Id));
        }

        return Task.FromResult(new PagedResult<Product>(page, nextToken, totalCount, query.PageSize));
    }

    public Task<PagedResult<Product>> SearchPriceAscAsync(V2ProductSearchQuery query, CancellationToken ct)
    {
        List<Product> filtered;
        lock (_state.Gate)
        {
            IEnumerable<Product> q = _state.Products.Values.Where(p => !p.IsDeleted);
            if (!string.IsNullOrWhiteSpace(query.Q))
                q = q.Where(p => p.Name.Contains(query.Q, StringComparison.OrdinalIgnoreCase));
            if (query.Type.HasValue)
                q = q.Where(p => p.Type == query.Type.Value);
            if (!string.IsNullOrWhiteSpace(query.Franchise))
                q = q.Where(p => string.Equals(p.Franchise, query.Franchise, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(query.TenantId))
                q = q.Where(p => string.Equals(p.TenantId, query.TenantId, StringComparison.OrdinalIgnoreCase));

            filtered = q.OrderBy(p => p.PriceInr).ThenBy(p => p.Id, StringComparer.Ordinal).Select(InMemoryStoreState.CloneProduct).ToList();
        }

        var totalCount = filtered.Count;
        var skip = 0;
        if (!string.IsNullOrWhiteSpace(query.ContinuationToken))
        {
            skip = int.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(query.ContinuationToken)));
        }

        var page = filtered.Skip(skip).Take(query.PageSize + 1).ToList();
        string? nextToken = null;
        if (page.Count > query.PageSize)
        {
            page.RemoveAt(page.Count - 1);
            nextToken = Convert.ToBase64String(Encoding.UTF8.GetBytes((skip + query.PageSize).ToString()));
        }

        return Task.FromResult(new PagedResult<Product>(page, nextToken, totalCount, query.PageSize));
    }

    public Task<IReadOnlyList<Product>> ListByTenantAsync(string tenantId, bool includeDeleted, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            var items = _state.Products.Values
                .Where(p => string.Equals(p.TenantId, tenantId, StringComparison.OrdinalIgnoreCase) && (includeDeleted || !p.IsDeleted))
                .OrderBy(p => p.PriceInr)
                .ThenBy(p => p.Id, StringComparer.Ordinal)
                .Select(InMemoryStoreState.CloneProduct)
                .ToList();
            return Task.FromResult<IReadOnlyList<Product>>(items);
        }
    }

    public Task<Product?> GetByIdAsync(string id, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            return Task.FromResult(_state.Products.TryGetValue(id, out var p) ? InMemoryStoreState.CloneProduct(p) : null);
        }
    }

    public Task<IReadOnlyDictionary<string, Product>> GetByIdsAsync(IEnumerable<string> ids, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            var dict = new Dictionary<string, Product>(StringComparer.Ordinal);
            foreach (var id in ids.Distinct())
            {
                if (_state.Products.TryGetValue(id, out var p))
                {
                    dict[id] = InMemoryStoreState.CloneProduct(p);
                }
            }
            return Task.FromResult<IReadOnlyDictionary<string, Product>>(dict);
        }
    }

    public Task<Product> UpsertAsync(Product product, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            var copy = InMemoryStoreState.CloneProduct(product);
            copy.ETag = Guid.NewGuid().ToString("N");
            _state.Products[copy.Id] = copy;
            return Task.FromResult(InMemoryStoreState.CloneProduct(copy));
        }
    }

    public Task<Product> ReplaceWithETagAsync(Product product, string etag, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            if (!_state.Products.TryGetValue(product.Id, out var existing))
            {
                throw new ResourceNotFoundException("Product", product.Id);
            }

            if (!string.Equals(existing.ETag, etag, StringComparison.Ordinal))
            {
                throw new ConcurrencyConflictException($"Optimistic concurrency conflict updating product '{product.Id}'.");
            }

            var updated = InMemoryStoreState.CloneProduct(product);
            updated.ETag = Guid.NewGuid().ToString("N");
            _state.Products[updated.Id] = updated;
            return Task.FromResult(InMemoryStoreState.CloneProduct(updated));
        }
    }
}

public sealed class InMemoryCartRepository : ICartRepository
{
    private readonly InMemoryStoreState _state;

    public InMemoryCartRepository(InMemoryStoreState state) => _state = state;

    public Task<Cart?> GetAsync(string userId, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            return Task.FromResult(_state.Carts.TryGetValue(userId, out var c) ? InMemoryStoreState.CloneCart(c) : null);
        }
    }

    public Task<Cart> SaveAsync(Cart cart, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            var copy = InMemoryStoreState.CloneCart(cart);
            copy.ETag = Guid.NewGuid().ToString("N");
            _state.Carts[copy.UserId] = copy;
            return Task.FromResult(InMemoryStoreState.CloneCart(copy));
        }
    }
}

public sealed class InMemoryOrderRepository : IOrderRepository
{
    private readonly InMemoryStoreState _state;

    public InMemoryOrderRepository(InMemoryStoreState state) => _state = state;

    public Task<Order> CreateAsync(Order order, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            if (!_state.OrdersByUser.TryGetValue(order.UserId, out var list))
            {
                list = [];
                _state.OrdersByUser[order.UserId] = list;
            }
            list.Add(order);
            return Task.FromResult(order);
        }
    }

    public Task<Order> UpdateAsync(Order order, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            if (_state.OrdersByUser.TryGetValue(order.UserId, out var list))
            {
                var idx = list.FindIndex(o => o.OrderId == order.OrderId);
                if (idx >= 0) list[idx] = order;
            }
            return Task.FromResult(order);
        }
    }

    public Task<Order?> GetByOrderIdAsync(string userId, string orderId, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            if (!_state.OrdersByUser.TryGetValue(userId, out var list))
            {
                return Task.FromResult<Order?>(null);
            }
            return Task.FromResult(list.FirstOrDefault(o => o.OrderId == orderId));
        }
    }

    public Task<Order?> GetByIdGlobalAsync(string orderId, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            return Task.FromResult(_state.OrdersByUser.Values.SelectMany(l => l).FirstOrDefault(o => o.OrderId == orderId));
        }
    }

    public Task<PagedResult<Order>> ListByUserAsync(string userId, OrderHistoryQuery query, CancellationToken ct)
    {
        List<Order> filtered;
        lock (_state.Gate)
        {
            if (!_state.OrdersByUser.TryGetValue(userId, out var list))
            {
                return Task.FromResult(new PagedResult<Order>([], null, 0, query.PageSize));
            }

            IEnumerable<Order> q = list;
            if (query.FromUtc.HasValue) q = q.Where(o => o.CreatedAtUtc >= query.FromUtc.Value);
            if (query.ToUtc.HasValue) q = q.Where(o => o.CreatedAtUtc <= query.ToUtc.Value);

            filtered = q.OrderByDescending(o => o.CreatedAtUtc).ThenByDescending(o => o.OrderId, StringComparer.Ordinal).ToList();
        }

        var skip = 0;
        if (!string.IsNullOrWhiteSpace(query.ContinuationToken))
        {
            skip = int.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(query.ContinuationToken)));
        }

        var page = filtered.Skip(skip).Take(query.PageSize + 1).ToList();
        string? nextToken = null;
        if (page.Count > query.PageSize)
        {
            page.RemoveAt(page.Count - 1);
            nextToken = Convert.ToBase64String(Encoding.UTF8.GetBytes((skip + query.PageSize).ToString()));
        }

        return Task.FromResult(new PagedResult<Order>(page, nextToken, filtered.Count, query.PageSize));
    }

    public Task<IReadOnlyList<Order>> ListByTenantAsync(string tenantId, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            var items = _state.OrdersByUser.Values
                .SelectMany(l => l)
                .Where(o => o.TenantIds.Contains(tenantId, StringComparer.OrdinalIgnoreCase))
                .OrderByDescending(o => o.CreatedAtUtc)
                .ToList();
            return Task.FromResult<IReadOnlyList<Order>>(items);
        }
    }

    public Task<IReadOnlyList<Order>> ListAllAsync(CancellationToken ct)
    {
        lock (_state.Gate)
        {
            var items = _state.OrdersByUser.Values
                .SelectMany(l => l)
                .OrderByDescending(o => o.CreatedAtUtc)
                .ToList();
            return Task.FromResult<IReadOnlyList<Order>>(items);
        }
    }
}

public sealed class InMemoryAuditRepository : IAuditRepository
{
    private readonly InMemoryStoreState _state;

    public InMemoryAuditRepository(InMemoryStoreState state) => _state = state;

    public Task AppendAsync(AuditLogEntry entry, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            if (!_state.AuditByEntity.TryGetValue(entry.EntityId, out var list))
            {
                list = [];
                _state.AuditByEntity[entry.EntityId] = list;
            }
            list.Add(entry);
            return Task.CompletedTask;
        }
    }

    public Task<IReadOnlyList<AuditLogEntry>> ListByEntityAsync(string entityId, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            if (!_state.AuditByEntity.TryGetValue(entityId, out var list))
            {
                return Task.FromResult<IReadOnlyList<AuditLogEntry>>([]);
            }
            return Task.FromResult<IReadOnlyList<AuditLogEntry>>(list.ToList());
        }
    }

    public Task<IReadOnlyList<AuditLogEntry>> ListAllAsync(int limit, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            var items = _state.AuditByEntity.Values
                .SelectMany(l => l)
                .OrderByDescending(a => a.TimestampUtc)
                .Take(limit)
                .ToList();
            return Task.FromResult<IReadOnlyList<AuditLogEntry>>(items);
        }
    }
}

public sealed class InMemoryIdempotencyStore : IIdempotencyStore
{
    private readonly InMemoryStoreState _state;

    public InMemoryIdempotencyStore(InMemoryStoreState state) => _state = state;

    public Task<IdempotencyRecord?> GetAsync(string userId, string scope, string key, CancellationToken ct)
    {
        _state.Idempotency.TryGetValue($"{scope}:{userId}:{key}", out var record);
        return Task.FromResult(record);
    }

    public Task SaveAsync(IdempotencyRecord record, CancellationToken ct)
    {
        _state.Idempotency[record.Id] = record;
        return Task.CompletedTask;
    }
}

public sealed class InMemoryUserRepository : IUserRepository
{
    private readonly InMemoryStoreState _state;
    public InMemoryUserRepository(InMemoryStoreState state) => _state = state;

    public Task<AppUser?> GetByIdAsync(string id, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            return Task.FromResult(_state.Users.TryGetValue(id, out var u) ? u : null);
        }
    }

    public Task<AppUser?> GetByEmailAsync(string email, CancellationToken ct)
    {
        var lower = email.Trim().ToLowerInvariant();
        lock (_state.Gate)
        {
            return Task.FromResult(_state.Users.Values.FirstOrDefault(u => u.EmailLower == lower));
        }
    }

    public Task<AppUser> CreateAsync(AppUser user, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            _state.Users[user.Id] = user;
            return Task.FromResult(user);
        }
    }

    public Task<AppUser> UpdateAsync(AppUser user, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            _state.Users[user.Id] = user;
            return Task.FromResult(user);
        }
    }

    public Task<IReadOnlyList<AppUser>> ListAsync(CancellationToken ct)
    {
        lock (_state.Gate)
        {
            return Task.FromResult<IReadOnlyList<AppUser>>(_state.Users.Values.ToList());
        }
    }
}

public sealed class InMemoryFranchiseRepository : IFranchiseRepository
{
    private readonly InMemoryStoreState _state;
    public InMemoryFranchiseRepository(InMemoryStoreState state) => _state = state;

    public Task<Franchise?> GetByIdAsync(string id, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            return Task.FromResult(_state.Franchises.TryGetValue(id, out var f) ? f : null);
        }
    }

    public Task<IReadOnlyList<Franchise>> ListAsync(CancellationToken ct)
    {
        lock (_state.Gate)
        {
            return Task.FromResult<IReadOnlyList<Franchise>>(_state.Franchises.Values.OrderBy(f => f.Name).ToList());
        }
    }

    public Task<Franchise> CreateAsync(Franchise franchise, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            _state.Franchises[franchise.Id] = franchise;
            return Task.FromResult(franchise);
        }
    }

    public Task<Franchise> UpdateAsync(Franchise franchise, CancellationToken ct)
    {
        lock (_state.Gate)
        {
            _state.Franchises[franchise.Id] = franchise;
            return Task.FromResult(franchise);
        }
    }
}

public sealed class InMemoryCheckoutSagaRepository : ICheckoutSagaRepository
{
    private readonly InMemoryStoreState _state;
    public InMemoryCheckoutSagaRepository(InMemoryStoreState state) => _state = state;

    public Task<CheckoutSaga?> GetAsync(string userId, string orderId, CancellationToken ct)
    {
        _state.Sagas.TryGetValue($"{userId}:{orderId}", out var saga);
        return Task.FromResult(saga);
    }

    public Task SaveAsync(CheckoutSaga saga, CancellationToken ct)
    {
        _state.Sagas[saga.Id] = saga;
        return Task.CompletedTask;
    }
}
