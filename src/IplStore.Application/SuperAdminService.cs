using IplStore.Domain;

namespace IplStore.Application;

public sealed class SuperAdminService
{
    private readonly IFranchiseRepository _franchises;
    private readonly IUserRepository _users;
    private readonly IOrderRepository _orders;
    private readonly IAuditRepository _audit;
    private readonly IPasswordHasher _hasher;
    private readonly IClock _clock;

    public SuperAdminService(
        IFranchiseRepository franchises,
        IUserRepository users,
        IOrderRepository orders,
        IAuditRepository audit,
        IPasswordHasher hasher,
        IClock clock)
    {
        _franchises = franchises;
        _users = users;
        _orders = orders;
        _audit = audit;
        _hasher = hasher;
        _clock = clock;
    }

    public async Task<IReadOnlyList<FranchiseDto>> ListFranchisesAsync(CancellationToken ct)
    {
        var items = await _franchises.ListAsync(ct);
        return items.Select(ToDto).ToList();
    }

    public async Task<FranchiseDto> CreateFranchiseAsync(CreateFranchiseRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Id) || string.IsNullOrWhiteSpace(request.Name))
            throw new DomainValidationException("franchise", "Franchise id and name are required.");

        var id = request.Id.Trim().ToLowerInvariant();
        if (await _franchises.GetByIdAsync(id, ct) is not null)
            throw new DomainValidationException(nameof(request.Id), $"Franchise '{id}' already exists.");

        var franchise = new Franchise
        {
            Id = id,
            Name = request.Name.Trim(),
            Slug = id,
            IsActive = true,
            CreatedAtUtc = _clock.UtcNow
        };

        await _franchises.CreateAsync(franchise, ct);
        return ToDto(franchise);
    }

    public async Task<FranchiseDto> UpdateFranchiseAsync(string id, UpdateFranchiseRequest request, CancellationToken ct)
    {
        var franchise = await _franchises.GetByIdAsync(id.Trim().ToLowerInvariant(), ct)
            ?? throw new ResourceNotFoundException("Franchise", id);

        if (!string.IsNullOrWhiteSpace(request.Name)) franchise.Name = request.Name.Trim();
        if (request.IsActive.HasValue) franchise.IsActive = request.IsActive.Value;

        await _franchises.UpdateAsync(franchise, ct);
        return ToDto(franchise);
    }

    public async Task<IReadOnlyList<UserDto>> ListUsersAsync(CancellationToken ct)
    {
        var users = await _users.ListAsync(ct);
        return users.Select(AuthService.ToUserDto).ToList();
    }

    public async Task<UserDto> CreateFranchiseAdminAsync(CreateFranchiseAdminRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || !request.Email.Contains('@'))
            throw new DomainValidationException(nameof(request.Email), "Valid email is required.");
        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 6)
            throw new DomainValidationException(nameof(request.Password), "Password must be at least 6 characters.");

        var tenantId = request.TenantId.Trim().ToLowerInvariant();
        _ = await _franchises.GetByIdAsync(tenantId, ct)
            ?? throw new ResourceNotFoundException("Franchise", tenantId);

        var emailLower = request.Email.Trim().ToLowerInvariant();
        if (await _users.GetByEmailAsync(emailLower, ct) is not null)
            throw new DomainValidationException(nameof(request.Email), "Email already registered.");

        var user = new AppUser
        {
            Id = $"usr-{Guid.NewGuid():N}",
            Email = request.Email.Trim(),
            EmailLower = emailLower,
            FullName = request.FullName.Trim(),
            PasswordHash = _hasher.Hash(request.Password),
            Role = UserRole.FranchiseAdmin,
            TenantId = tenantId,
            IsActive = true,
            CreatedAtUtc = _clock.UtcNow
        };

        await _users.CreateAsync(user, ct);
        return AuthService.ToUserDto(user);
    }

    public async Task<IReadOnlyList<V2OrderDto>> ListAllOrdersAsync(CancellationToken ct)
    {
        var orders = await _orders.ListAllAsync(ct);
        return orders.OrderByDescending(o => o.CreatedAtUtc).Select(o => V2CheckoutService.ToV2OrderDto(o)).ToList();
    }

    public async Task<IReadOnlyList<AuditLogDto>> ListAuditLogsAsync(int limit, CancellationToken ct)
    {
        var logs = await _audit.ListAllAsync(Math.Clamp(limit <= 0 ? 50 : limit, 1, 200), ct);
        return logs.Select(x => new AuditLogDto(
            x.Id, x.EntityId, x.Actor, x.TimestampUtc, x.Field, x.OldValue, x.NewValue, x.Reason, x.CorrelationId)).ToList();
    }

    private static FranchiseDto ToDto(Franchise f) => new(f.Id, f.Name, f.Slug, f.IsActive, f.CreatedAtUtc);
}
