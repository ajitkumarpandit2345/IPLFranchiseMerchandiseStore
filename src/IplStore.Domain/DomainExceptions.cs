namespace IplStore.Domain;

public sealed record CheckoutLineFailure(
    string ProductId,
    string ProductName,
    string ReasonCode,
    string Message,
    int RequestedQuantity,
    int AvailableStock);

public sealed class DomainValidationException : Exception
{
    public string Field { get; }

    public DomainValidationException(string field, string message) : base(message)
    {
        Field = field;
    }
}

public sealed class ResourceNotFoundException : Exception
{
    public string ResourceType { get; }
    public string ResourceId { get; }

    public ResourceNotFoundException(string resourceType, string resourceId)
        : base($"{resourceType} '{resourceId}' was not found.")
    {
        ResourceType = resourceType;
        ResourceId = resourceId;
    }
}

public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException(string message) : base(message) { }
}

public sealed class CheckoutConflictException : Exception
{
    public IReadOnlyList<CheckoutLineFailure> FailingLines { get; }

    public CheckoutConflictException(string message, IReadOnlyList<CheckoutLineFailure> failingLines)
        : base(message)
    {
        FailingLines = failingLines;
    }
}

public sealed class ForbiddenAccessException : Exception
{
    public ForbiddenAccessException(string message) : base(message) { }
}

public sealed class UnauthorizedException : Exception
{
    public UnauthorizedException(string message) : base(message) { }
}
