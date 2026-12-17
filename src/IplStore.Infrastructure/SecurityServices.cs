using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using IplStore.Application;
using IplStore.Domain;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace IplStore.Infrastructure;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public string Issuer { get; set; } = "IplStore.Api";
    public string Audience { get; set; } = "IplStore.Clients";
    public string SigningKey { get; set; } = "dev-only-ipl-store-signing-key-must-be-at-least-32-chars!";
    public string PaymentHmacSecret { get; set; } = "dev-only-ipl-store-payment-hmac-secret-32-chars!";
    public int TokenExpiryMinutes { get; set; } = 120;
}

public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const int SaltSize = 16;
    private const int KeySize = 32;
    private const int Iterations = 100_000;

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(key)}";
    }

    public bool Verify(string password, string hash)
    {
        var parts = hash.Split('.');
        if (parts.Length != 3 || !int.TryParse(parts[0], out var iterations))
            return false;

        var salt = Convert.FromBase64String(parts[1]);
        var expected = Convert.FromBase64String(parts[2]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}

public sealed class JwtAndPaymentTokenService : ITokenService
{
    private readonly AuthOptions _options;
    private readonly IClock _clock;

    public JwtAndPaymentTokenService(IOptions<AuthOptions> options, IClock clock)
    {
        _options = options.Value;
        _clock = clock;
    }

    public (string Token, DateTimeOffset ExpiresAtUtc) CreateAccessToken(AppUser user)
    {
        var now = _clock.UtcNow;
        var expires = now.AddMinutes(_options.TokenExpiryMinutes);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(ClaimTypes.NameIdentifier, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, user.Role.ToString())
        };

        if (!string.IsNullOrWhiteSpace(user.TenantId))
        {
            claims.Add(new Claim("tenant_id", user.TenantId));
        }

        var jwt = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expires.UtcDateTime,
            signingCredentials: creds);

        return (new JwtSecurityTokenHandler().WriteToken(jwt), expires);
    }

    public PaymentIntentDto CreatePaymentIntent(string userId, string orderId, decimal amountInr)
    {
        var paymentIntentId = $"pi_{Guid.NewGuid():N}"[..24];
        var sig = ComputePaymentHmac(userId, orderId, amountInr, paymentIntentId);
        return new PaymentIntentDto(paymentIntentId, orderId, amountInr, sig, _clock.UtcNow.AddMinutes(15));
    }

    public bool VerifyPaymentSignature(string userId, string orderId, decimal amountInr, string paymentIntentId, string signature)
    {
        var expected = ComputePaymentHmac(userId, orderId, amountInr, paymentIntentId);
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var actualBytes = Encoding.UTF8.GetBytes(signature.Trim());
        return expectedBytes.Length == actualBytes.Length &&
               CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes);
    }

    private string ComputePaymentHmac(string userId, string orderId, decimal amountInr, string paymentIntentId)
    {
        var payload = $"{userId}|{orderId}|{amountInr:F2}|{paymentIntentId}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_options.PaymentHmacSecret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
