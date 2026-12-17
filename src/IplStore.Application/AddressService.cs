using IplStore.Domain;

namespace IplStore.Application;

public sealed class AddressService
{
    private readonly IUserRepository _users;
    private readonly IAuditRepository _audit;
    private readonly IClock _clock;

    public AddressService(IUserRepository users, IAuditRepository audit, IClock clock)
    {
        _users = users;
        _audit = audit;
        _clock = clock;
    }

    public async Task<IReadOnlyList<DeliveryAddressDto>> ListAsync(string userId, CancellationToken ct)
    {
        var user = await _users.GetByIdAsync(userId, ct)
            ?? throw new ResourceNotFoundException("User", userId);
        return user.Addresses.Select(ToDto).ToList();
    }

    public async Task<DeliveryAddressDto> AddAsync(string userId, AddAddressRequest request, CancellationToken ct)
    {
        var user = await _users.GetByIdAsync(userId, ct)
            ?? throw new ResourceNotFoundException("User", userId);

        var address = new DeliveryAddress
        {
            Id = $"addr-{Guid.NewGuid():N}"[..16],
            Label = string.IsNullOrWhiteSpace(request.Label) ? (request.IsLiveLocation ? "Live Location" : "Home") : request.Label.Trim(),
            RecipientName = request.RecipientName.Trim(),
            Phone = request.Phone.Trim(),
            Line1 = request.Line1.Trim(),
            City = request.City.Trim(),
            State = request.State.Trim(),
            PostalCode = request.PostalCode.Trim(),
            Country = string.IsNullOrWhiteSpace(request.Country) ? "India" : request.Country.Trim(),
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            IsLiveLocation = request.IsLiveLocation,
            IsDefault = request.IsDefault || user.Addresses.Count == 0
        };

        address.Validate();

        if (address.IsDefault)
        {
            foreach (var existing in user.Addresses) existing.IsDefault = false;
        }

        user.Addresses.Add(address);
        await _users.UpdateAsync(user, ct);
        await _audit.AppendAsync(new AuditLogEntry
        {
            Id = Guid.NewGuid().ToString("N"),
            TenantId = "platform",
            EntityId = address.Id,
            EntityType = "DeliveryAddress",
            Actor = userId,
            TimestampUtc = _clock.UtcNow,
            Field = "Added",
            OldValue = string.Empty,
            NewValue = $"{address.City} - {address.PostalCode}",
            Reason = "address_add",
            CorrelationId = userId
        }, ct);
        return ToDto(address);
    }

    public async Task<DeliveryAddressDto> UpdateAsync(string userId, string addressId, AddAddressRequest request, CancellationToken ct)
    {
        var user = await _users.GetByIdAsync(userId, ct)
            ?? throw new ResourceNotFoundException("User", userId);

        var existing = user.Addresses.FirstOrDefault(a => a.Id == addressId)
            ?? throw new ResourceNotFoundException("DeliveryAddress", addressId);

        var oldSummary = $"{existing.Line1}, {existing.City} - {existing.PostalCode}";
        existing.Label = string.IsNullOrWhiteSpace(request.Label) ? (request.IsLiveLocation ? "Live Location" : "Home") : request.Label.Trim();
        existing.RecipientName = request.RecipientName.Trim();
        existing.Phone = request.Phone.Trim();
        existing.Line1 = request.Line1.Trim();
        existing.City = request.City.Trim();
        existing.State = request.State.Trim();
        existing.PostalCode = request.PostalCode.Trim();
        existing.Country = string.IsNullOrWhiteSpace(request.Country) ? "India" : request.Country.Trim();
        existing.Latitude = request.Latitude;
        existing.Longitude = request.Longitude;
        existing.IsLiveLocation = request.IsLiveLocation;

        existing.Validate();

        if (request.IsDefault)
        {
            foreach (var addr in user.Addresses) addr.IsDefault = false;
            existing.IsDefault = true;
        }

        await _users.UpdateAsync(user, ct);
        await _audit.AppendAsync(new AuditLogEntry
        {
            Id = Guid.NewGuid().ToString("N"),
            TenantId = "platform",
            EntityId = existing.Id,
            EntityType = "DeliveryAddress",
            Actor = userId,
            TimestampUtc = _clock.UtcNow,
            Field = "Updated",
            OldValue = oldSummary,
            NewValue = $"{existing.Line1}, {existing.City} - {existing.PostalCode}",
            Reason = "address_update",
            CorrelationId = userId
        }, ct);
        return ToDto(existing);
    }

    public async Task DeleteAsync(string userId, string addressId, CancellationToken ct)
    {
        var user = await _users.GetByIdAsync(userId, ct)
            ?? throw new ResourceNotFoundException("User", userId);

        var removed = user.Addresses.RemoveAll(a => a.Id == addressId);
        if (removed == 0)
            throw new ResourceNotFoundException("DeliveryAddress", addressId);

        if (user.Addresses.Count > 0 && !user.Addresses.Any(a => a.IsDefault))
            user.Addresses[0].IsDefault = true;

        await _users.UpdateAsync(user, ct);
        await _audit.AppendAsync(new AuditLogEntry
        {
            Id = Guid.NewGuid().ToString("N"),
            TenantId = "platform",
            EntityId = addressId,
            EntityType = "DeliveryAddress",
            Actor = userId,
            TimestampUtc = _clock.UtcNow,
            Field = "Deleted",
            OldValue = addressId,
            NewValue = string.Empty,
            Reason = "address_delete",
            CorrelationId = userId
        }, ct);
    }

    public static DeliveryAddressDto ToDto(DeliveryAddress a) => new(
        a.Id, a.Label, a.RecipientName, a.Phone, a.Line1, a.City, a.State, a.PostalCode, a.Country,
        a.Latitude, a.Longitude, a.IsLiveLocation, a.IsDefault);
}
