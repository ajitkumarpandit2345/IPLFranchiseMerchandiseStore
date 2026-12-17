using IplStore.Domain;

namespace IplStore.Application;

public sealed class AuthService
{
    private readonly IUserRepository _users;
    private readonly ICartRepository _carts;
    private readonly IProductRepository _products;
    private readonly IAuditRepository _audit;
    private readonly IPasswordHasher _hasher;
    private readonly ITokenService _tokens;
    private readonly IClock _clock;

    public AuthService(
        IUserRepository users,
        ICartRepository carts,
        IProductRepository products,
        IAuditRepository audit,
        IPasswordHasher hasher,
        ITokenService tokens,
        IClock clock)
    {
        _users = users;
        _carts = carts;
        _products = products;
        _audit = audit;
        _hasher = hasher;
        _tokens = tokens;
        _clock = clock;
    }

    public async Task<AuthResponse> SignUpAsync(SignUpRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || !request.Email.Contains('@'))
            throw new DomainValidationException(nameof(request.Email), "A valid email address is required.");
        if (string.IsNullOrWhiteSpace(request.FullName))
            throw new DomainValidationException(nameof(request.FullName), "Full name is required.");
        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 6)
            throw new DomainValidationException(nameof(request.Password), "Password must be at least 6 characters.");

        var emailLower = request.Email.Trim().ToLowerInvariant();
        var existing = await _users.GetByEmailAsync(emailLower, ct);
        if (existing is not null)
            throw new DomainValidationException(nameof(request.Email), "An account with this email already exists.");

        var now = _clock.UtcNow;
        var user = new AppUser
        {
            Id = $"usr-{Guid.NewGuid():N}",
            Email = request.Email.Trim(),
            EmailLower = emailLower,
            FullName = request.FullName.Trim(),
            PasswordHash = _hasher.Hash(request.Password),
            Role = UserRole.Shopper,
            IsActive = true,
            CreatedAtUtc = now
        };

        await _users.CreateAsync(user, ct);
        await MergeGuestCartAsync(request.GuestId, user.Id, now, ct);

        await _audit.AppendAsync(new AuditLogEntry
        {
            Id = Guid.NewGuid().ToString("N"),
            TenantId = "platform",
            EntityId = user.Id,
            EntityType = "User",
            Actor = user.Email,
            TimestampUtc = now,
            Field = "SignUp",
            OldValue = string.Empty,
            NewValue = user.Role.ToString(),
            Reason = "user_signup",
            CorrelationId = user.Id
        }, ct);

        var (token, exp) = _tokens.CreateAccessToken(user);
        return new AuthResponse(token, exp, ToUserDto(user));
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            throw new DomainValidationException("credentials", "Email and password are required.");

        var emailLower = request.Email.Trim().ToLowerInvariant();
        var user = await _users.GetByEmailAsync(emailLower, ct);
        if (user is null || !_hasher.Verify(request.Password, user.PasswordHash))
            throw new UnauthorizedException("Invalid email or password.");

        if (!user.IsActive)
            throw new ForbiddenAccessException("This account has been suspended.");

        var now = _clock.UtcNow;
        await MergeGuestCartAsync(request.GuestId, user.Id, now, ct);

        await _audit.AppendAsync(new AuditLogEntry
        {
            Id = Guid.NewGuid().ToString("N"),
            TenantId = user.TenantId ?? "platform",
            EntityId = user.Id,
            EntityType = "User",
            Actor = user.Email,
            TimestampUtc = now,
            Field = "Login",
            OldValue = string.Empty,
            NewValue = user.Role.ToString(),
            Reason = "user_login",
            CorrelationId = user.Id
        }, ct);

        var (token, exp) = _tokens.CreateAccessToken(user);
        return new AuthResponse(token, exp, ToUserDto(user));
    }

    public async Task<UserDto> GetMeAsync(string userId, CancellationToken ct)
    {
        var user = await _users.GetByIdAsync(userId, ct)
            ?? throw new ResourceNotFoundException("User", userId);
        return ToUserDto(user);
    }

    private async Task MergeGuestCartAsync(string? guestId, string userId, DateTimeOffset now, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(guestId)) return;

        var guestCartKey = $"guest:{guestId.Trim()}";
        var guestCart = await _carts.GetAsync(guestCartKey, ct);
        if (guestCart is null || guestCart.Items.Count == 0) return;

        var userCart = await _carts.GetAsync(userId, ct) ?? Cart.CreateNew(userId, now);
        var liveProducts = await _products.GetByIdsAsync(guestCart.Items.Select(i => i.ProductId), ct);

        userCart.MergeFrom(guestCart, liveProducts, now);
        await _carts.SaveAsync(userCart, ct);

        guestCart.Clear(now);
        await _carts.SaveAsync(guestCart, ct);
    }

    public static UserDto ToUserDto(AppUser u) =>
        new(u.Id, u.Email, u.FullName, u.Role, u.TenantId, u.IsActive);
}
