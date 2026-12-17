using IplStore.Domain;

namespace IplStore.Application;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public interface IProductRepository
{
    Task<PagedResult<Product>> SearchAsync(ProductSearchQuery query, CancellationToken ct);
    Task<PagedResult<Product>> SearchPriceAscAsync(V2ProductSearchQuery query, CancellationToken ct);
    Task<IReadOnlyList<Product>> ListByTenantAsync(string tenantId, bool includeDeleted, CancellationToken ct);
    Task<Product?> GetByIdAsync(string id, CancellationToken ct);
    Task<IReadOnlyDictionary<string, Product>> GetByIdsAsync(IEnumerable<string> ids, CancellationToken ct);
    Task<Product> UpsertAsync(Product product, CancellationToken ct);
    Task<Product> ReplaceWithETagAsync(Product product, string etag, CancellationToken ct);
}

public interface ICartRepository
{
    Task<Cart?> GetAsync(string userId, CancellationToken ct);
    Task<Cart> SaveAsync(Cart cart, CancellationToken ct);
}

public interface IOrderRepository
{
    Task<Order> CreateAsync(Order order, CancellationToken ct);
    Task<Order> UpdateAsync(Order order, CancellationToken ct);
    Task<Order?> GetByOrderIdAsync(string userId, string orderId, CancellationToken ct);
    Task<Order?> GetByIdGlobalAsync(string orderId, CancellationToken ct);
    Task<PagedResult<Order>> ListByUserAsync(string userId, OrderHistoryQuery query, CancellationToken ct);
    Task<IReadOnlyList<Order>> ListByTenantAsync(string tenantId, CancellationToken ct);
    Task<IReadOnlyList<Order>> ListAllAsync(CancellationToken ct);
}

public interface IAuditRepository
{
    Task AppendAsync(AuditLogEntry entry, CancellationToken ct);
    Task<IReadOnlyList<AuditLogEntry>> ListByEntityAsync(string entityId, CancellationToken ct);
    Task<IReadOnlyList<AuditLogEntry>> ListAllAsync(int limit, CancellationToken ct);
}

public interface IIdempotencyStore
{
    Task<IdempotencyRecord?> GetAsync(string userId, string scope, string key, CancellationToken ct);
    Task SaveAsync(IdempotencyRecord record, CancellationToken ct);
}
