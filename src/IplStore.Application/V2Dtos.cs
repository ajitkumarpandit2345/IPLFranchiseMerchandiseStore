using IplStore.Domain;

namespace IplStore.Application;

public sealed record UserDto(
    string Id,
    string Email,
    string FullName,
    UserRole Role,
    string? TenantId,
    bool IsActive);

public sealed record SignUpRequest(
    string Email,
    string FullName,
    string Password,
    string? GuestId = null);

public sealed record LoginRequest(
    string Email,
    string Password,
    string? GuestId = null);

public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset ExpiresAtUtc,
    UserDto User);

public sealed record DeliveryAddressDto(
    string Id,
    string Label,
    string RecipientName,
    string Phone,
    string Line1,
    string City,
    string State,
    string PostalCode,
    string Country,
    double? Latitude,
    double? Longitude,
    bool IsLiveLocation,
    bool IsDefault);

public sealed record AddAddressRequest(
    string Label,
    string RecipientName,
    string Phone,
    string Line1,
    string City,
    string State,
    string PostalCode,
    string Country = "India",
    double? Latitude = null,
    double? Longitude = null,
    bool IsLiveLocation = false,
    bool IsDefault = false);

public sealed record FranchiseDto(
    string Id,
    string Name,
    string Slug,
    bool IsActive,
    DateTimeOffset CreatedAtUtc);

public sealed record CreateFranchiseRequest(
    string Id,
    string Name);

public sealed record UpdateFranchiseRequest(
    string? Name,
    bool? IsActive);

public sealed record CreateFranchiseAdminRequest(
    string Email,
    string FullName,
    string Password,
    string TenantId);

public sealed record V2ProductSearchQuery(
    string? Q,
    ProductType? Type,
    string? Franchise,
    string? TenantId,
    int PageSize = 10,
    string? ContinuationToken = null);

public sealed record CreateProductRequest(
    string Name,
    ProductType Type,
    string Description,
    decimal PriceInr,
    int StockQuantity,
    bool IsLimitedEdition = false,
    int? EditionSize = null,
    string? TenantId = null);

public sealed record UpdateFranchiseProductRequest(
    string? Name,
    ProductType? Type,
    string? Description,
    decimal? PriceInr,
    int? StockQuantity,
    string? Reason = null);

public sealed record V2ProductDto(
    string Id,
    string TenantId,
    string Name,
    ProductType Type,
    string Franchise,
    string Description,
    decimal PriceInr,
    int StockQuantity,
    StockStatus StockStatus,
    bool IsLimitedEdition,
    int? EditionSize,
    bool IsDeleted,
    DateTimeOffset UpdatedAtUtc,
    string ETag,
    decimal ShippingEstimateInr);

public sealed record PaymentIntentDto(
    string PaymentIntentId,
    string OrderId,
    decimal AmountInr,
    string Signature,
    DateTimeOffset ExpiresAtUtc);

public sealed record V2CheckoutRequest(
    string OrderId,
    string? AddressId = null,
    AddAddressRequest? CustomAddress = null,
    string? PaymentIntentId = null,
    string? PaymentSignature = null);

public sealed record UpdateUserStatusRequest(
    bool IsActive);

public sealed record UpdateShippingStatusRequest(
    ShippingStatus Status,
    string? Note = null);

public sealed record ShippingTrackingEntryDto(
    ShippingStatus Status,
    string UpdatedBy,
    string Note,
    DateTimeOffset TimestampUtc);

public sealed record V2OrderDto(
    string OrderId,
    string UserId,
    IReadOnlyList<string> TenantIds,
    IReadOnlyList<OrderLineDto> Lines,
    DeliveryAddressDto? ShippingAddress,
    PaymentSummary? Payment,
    decimal SubtotalInr,
    decimal ShippingInr,
    decimal TotalInr,
    DateTimeOffset CreatedAtUtc,
    OrderStatus Status,
    ShippingStatus ShippingStatus = ShippingStatus.OrderPlaced,
    DateTimeOffset? ShippingUpdatedAtUtc = null,
    IReadOnlyList<ShippingTrackingEntryDto>? TrackingHistory = null);
