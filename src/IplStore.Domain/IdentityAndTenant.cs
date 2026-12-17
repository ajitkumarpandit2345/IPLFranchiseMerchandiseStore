namespace IplStore.Domain;

public enum UserRole
{
    Shopper,
    FranchiseAdmin,
    SuperAdmin
}

public sealed class DeliveryAddress
{
    public string Id { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string RecipientName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Line1 { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
    public string Country { get; set; } = "India";
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public bool IsLiveLocation { get; set; }
    public bool IsDefault { get; set; }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(RecipientName))
            throw new DomainValidationException(nameof(RecipientName), "Recipient name is required.");
        if (string.IsNullOrWhiteSpace(Line1))
            throw new DomainValidationException(nameof(Line1), "Address line 1 is required.");
        if (string.IsNullOrWhiteSpace(City))
            throw new DomainValidationException(nameof(City), "City is required.");
        if (string.IsNullOrWhiteSpace(State))
            throw new DomainValidationException(nameof(State), "State is required.");
        if (string.IsNullOrWhiteSpace(PostalCode) || PostalCode.Trim().Length != 6 || !PostalCode.Trim().All(char.IsDigit))
            throw new DomainValidationException(nameof(PostalCode), "PostalCode must be a valid 6-digit Indian PIN code.");
    }
}

public sealed class Franchise
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class AppUser
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string EmailLower { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Shopper;
    public string? TenantId { get; set; }
    public bool IsActive { get; set; } = true;
    public List<DeliveryAddress> Addresses { get; set; } = [];
    public DateTimeOffset CreatedAtUtc { get; set; }
}
