namespace IplStore.Domain;

public static class PricingRules
{
    public const decimal FreeShippingThresholdInr = 999.00m;
    public const decimal StandardShippingFeeInr = 99.00m;

    /// <summary>
    /// Validates that an INR amount is positive (or zero when allowed) and has at most two decimal places.
    /// </summary>
    public static decimal ValidateInr(decimal amount, string fieldName, bool allowZero = false)
    {
        if (allowZero ? amount < 0m : amount <= 0m)
        {
            throw new DomainValidationException(
                fieldName,
                allowZero ? $"{fieldName} cannot be negative." : $"{fieldName} must be greater than zero.");
        }

        if (decimal.Round(amount, 2) != amount)
        {
            throw new DomainValidationException(
                fieldName,
                $"{fieldName} must have at most two decimal places.");
        }

        return amount;
    }

    public static decimal CalculateShipping(decimal subtotalInr)
    {
        if (subtotalInr <= 0m) return 0m;
        return subtotalInr >= FreeShippingThresholdInr ? 0m : StandardShippingFeeInr;
    }
}
