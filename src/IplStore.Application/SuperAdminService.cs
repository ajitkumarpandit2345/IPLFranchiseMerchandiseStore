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

    public async Task<FranchiseDto> CreateFranchiseAsync(
        CreateFranchiseRequest request,
        string actor,
        string correlationId,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Id) || string.IsNullOrWhiteSpace(request.Name))
            throw new DomainValidationException("franchise", "Franchise code and name are required.");

        var id = request.Id.Trim().ToLowerInvariant();
        var name = request.Name.Trim();
        var existing = await _franchises.ListAsync(ct);

        if (existing.Any(f => string.Equals(f.Id, id, StringComparison.OrdinalIgnoreCase)))
            throw new DomainValidationException(nameof(request.Id), $"Franchise code '{id.ToUpperInvariant()}' already exists.");

        if (existing.Any(f => string.Equals(f.Name.Trim(), name, StringComparison.OrdinalIgnoreCase)))
            throw new DomainValidationException(nameof(request.Name), $"Franchise name '{name}' already exists.");

        var now = _clock.UtcNow;
        var franchise = new Franchise
        {
            Id = id,
            Name = name,
            Slug = id,
            IsActive = true,
            CreatedAtUtc = now
        };

        await _franchises.CreateAsync(franchise, ct);
        await _audit.AppendAsync(new AuditLogEntry
        {
            Id = Guid.NewGuid().ToString("N"),
            TenantId = id,
            EntityId = id,
            EntityType = "Franchise",
            Actor = actor,
            TimestampUtc = now,
            Field = "Created",
            OldValue = string.Empty,
            NewValue = $"{name} ({id.ToUpperInvariant()})",
            Reason = "franchise_onboard",
            CorrelationId = correlationId
        }, ct);

        return ToDto(franchise);
    }

    public async Task<FranchiseDto> UpdateFranchiseAsync(
        string id,
        UpdateFranchiseRequest request,
        string actor,
        string correlationId,
        CancellationToken ct)
    {
        var franchise = await _franchises.GetByIdAsync(id.Trim().ToLowerInvariant(), ct)
            ?? throw new ResourceNotFoundException("Franchise", id);

        var now = _clock.UtcNow;
        if (!string.IsNullOrWhiteSpace(request.Name) && request.Name.Trim() != franchise.Name)
        {
            var oldName = franchise.Name;
            franchise.Name = request.Name.Trim();
            await _audit.AppendAsync(new AuditLogEntry
            {
                Id = Guid.NewGuid().ToString("N"),
                TenantId = franchise.Id,
                EntityId = franchise.Id,
                EntityType = "Franchise",
                Actor = actor,
                TimestampUtc = now,
                Field = nameof(Franchise.Name),
                OldValue = oldName,
                NewValue = franchise.Name,
                Reason = "franchise_update",
                CorrelationId = correlationId
            }, ct);
        }

        if (request.IsActive.HasValue && request.IsActive.Value != franchise.IsActive)
        {
            var oldActive = franchise.IsActive;
            franchise.IsActive = request.IsActive.Value;
            await _audit.AppendAsync(new AuditLogEntry
            {
                Id = Guid.NewGuid().ToString("N"),
                TenantId = franchise.Id,
                EntityId = franchise.Id,
                EntityType = "Franchise",
                Actor = actor,
                TimestampUtc = now,
                Field = nameof(Franchise.IsActive),
                OldValue = oldActive.ToString(),
                NewValue = franchise.IsActive.ToString(),
                Reason = franchise.IsActive ? "franchise_activated" : "franchise_suspended",
                CorrelationId = correlationId
            }, ct);
        }

        await _franchises.UpdateAsync(franchise, ct);
        return ToDto(franchise);
    }

    public async Task<IReadOnlyList<UserDto>> ListUsersAsync(CancellationToken ct)
    {
        var users = await _users.ListAsync(ct);
        return users.Select(AuthService.ToUserDto).ToList();
    }

    public async Task<UserDto> CreateFranchiseAdminAsync(
        CreateFranchiseAdminRequest request,
        string actor,
        string correlationId,
        CancellationToken ct)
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

        var now = _clock.UtcNow;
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
            CreatedAtUtc = now
        };

        await _users.CreateAsync(user, ct);
        await _audit.AppendAsync(new AuditLogEntry
        {
            Id = Guid.NewGuid().ToString("N"),
            TenantId = tenantId,
            EntityId = user.Id,
            EntityType = "User",
            Actor = actor,
            TimestampUtc = now,
            Field = "CreatedFranchiseAdmin",
            OldValue = string.Empty,
            NewValue = $"{user.Email} ({tenantId})",
            Reason = "admin_create_user",
            CorrelationId = correlationId
        }, ct);

        return AuthService.ToUserDto(user);
    }

    public async Task<UserDto> UpdateUserStatusAsync(
        string userId,
        UpdateUserStatusRequest request,
        string actor,
        string correlationId,
        CancellationToken ct)
    {
        var user = await _users.GetByIdAsync(userId, ct)
            ?? throw new ResourceNotFoundException("User", userId);

        if (user.Role == UserRole.SuperAdmin)
            throw new DomainValidationException("userId", "SuperAdmin status cannot be modified here.");

        var oldStatus = user.IsActive;
        user.IsActive = request.IsActive;
        await _users.UpdateAsync(user, ct);

        if (oldStatus != request.IsActive)
        {
            await _audit.AppendAsync(new AuditLogEntry
            {
                Id = Guid.NewGuid().ToString("N"),
                TenantId = user.TenantId ?? "platform",
                EntityId = user.Id,
                EntityType = "User",
                Actor = actor,
                TimestampUtc = _clock.UtcNow,
                Field = nameof(AppUser.IsActive),
                OldValue = oldStatus.ToString(),
                NewValue = request.IsActive.ToString(),
                Reason = request.IsActive ? "user_activated" : "user_deactivated",
                CorrelationId = correlationId
            }, ct);
        }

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
