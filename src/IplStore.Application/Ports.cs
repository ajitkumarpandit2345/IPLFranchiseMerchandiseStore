using IplStore.Domain;

namespace IplStore.Application;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public interface IProductRepository
{
    Task<PagedResult<Product>> SearchAsync(ProductSearchQuery query, CancellationToken ct);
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
    Task<Order?> GetByOrderIdAsync(string userId, string orderId, CancellationToken ct);
    Task<PagedResult<Order>> ListByUserAsync(string userId, OrderHistoryQuery query, CancellationToken ct);
}

public interface IAuditRepository
{
    Task AppendAsync(AuditLogEntry entry, CancellationToken ct);
    Task<IReadOnlyList<AuditLogEntry>> ListByEntityAsync(string entityId, CancellationToken ct);
}

public interface IIdempotencyStore
{
    Task<IdempotencyRecord?> GetAsync(string userId, string scope, string key, CancellationToken ct);
    Task SaveAsync(IdempotencyRecord record, CancellationToken ct);
}
