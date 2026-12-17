using IplStore.Domain;

namespace IplStore.Application;

public interface IUserRepository
{
    Task<AppUser?> GetByIdAsync(string id, CancellationToken ct);
    Task<AppUser?> GetByEmailAsync(string email, CancellationToken ct);
    Task<AppUser> CreateAsync(AppUser user, CancellationToken ct);
    Task<AppUser> UpdateAsync(AppUser user, CancellationToken ct);
    Task<IReadOnlyList<AppUser>> ListAsync(CancellationToken ct);
}

public interface IFranchiseRepository
{
    Task<Franchise?> GetByIdAsync(string id, CancellationToken ct);
    Task<IReadOnlyList<Franchise>> ListAsync(CancellationToken ct);
    Task<Franchise> CreateAsync(Franchise franchise, CancellationToken ct);
    Task<Franchise> UpdateAsync(Franchise franchise, CancellationToken ct);
}

public interface ICheckoutSagaRepository
{
    Task<CheckoutSaga?> GetAsync(string userId, string orderId, CancellationToken ct);
    Task SaveAsync(CheckoutSaga saga, CancellationToken ct);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}

public interface ITokenService
{
    (string Token, DateTimeOffset ExpiresAtUtc) CreateAccessToken(AppUser user);
    PaymentIntentDto CreatePaymentIntent(string userId, string orderId, decimal amountInr);
    bool VerifyPaymentSignature(string userId, string orderId, decimal amountInr, string paymentIntentId, string signature);
}
