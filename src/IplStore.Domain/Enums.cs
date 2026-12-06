namespace IplStore.Domain;

public enum ProductType
{
    Jersey,
    Cap,
    Flag,
    SignedPhotograph,
    Other
}

public enum StockStatus
{
    InStock,
    LowStock,
    OutOfStock
}

public enum OrderStatus
{
    Confirmed
}

public static class AuditReasons
{
    public const string Seed = "seed";
    public const string Order = "order";
    public const string OrderCompensation = "order_compensation";
    public const string ManualAdjustment = "manual_adjustment";
    public const string Restock = "restock";
}
