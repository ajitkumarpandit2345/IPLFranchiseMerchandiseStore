namespace IplStore.Infrastructure;

public sealed class CosmosOptions
{
    public const string SectionName = "Cosmos";

    public string Endpoint { get; set; } = "https://localhost:8081";
    public string Key { get; set; } = string.Empty;
    public string DatabaseName { get; set; } = "IplMerchStore";
    public bool UseEmulatorSslBypass { get; set; }
    public string StorageProvider { get; set; } = "Cosmos"; // "Cosmos" or "InMemory"
}

public static class CosmosContainers
{
    public const string Products = "products";
    public const string AuditLogs = "auditLogs";
    public const string Carts = "carts";
    public const string Idempotency = "idempotency";
    public const string Orders = "orders";
}
