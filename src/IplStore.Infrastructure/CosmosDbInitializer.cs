using System.Net;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IplStore.Infrastructure;

public sealed class CosmosDbInitializer
{
    private readonly CosmosClient _client;
    private readonly CosmosOptions _options;
    private readonly ILogger<CosmosDbInitializer> _logger;

    public CosmosDbInitializer(
        CosmosClient client,
        IOptions<CosmosOptions> options,
        ILogger<CosmosDbInitializer> logger)
    {
        _client = client;
        _options = options.Value;
        _logger = logger;
    }

    public async Task InitializeAndSeedAsync(CancellationToken ct = default)
    {
        var dbResponse = await _client.CreateDatabaseIfNotExistsAsync(_options.DatabaseName, cancellationToken: ct);
        var db = dbResponse.Database;

        await db.CreateContainerIfNotExistsAsync(new ContainerProperties(CosmosContainers.Products, "/id")
        {
            IndexingPolicy =
            {
                Automatic = true,
                IndexingMode = IndexingMode.Consistent
            }
        }, cancellationToken: ct);

        await db.CreateContainerIfNotExistsAsync(new ContainerProperties(CosmosContainers.AuditLogs, "/entityId"), cancellationToken: ct);
        await db.CreateContainerIfNotExistsAsync(new ContainerProperties(CosmosContainers.Carts, "/userId"), cancellationToken: ct);
        await db.CreateContainerIfNotExistsAsync(new ContainerProperties(CosmosContainers.Orders, "/userId"), cancellationToken: ct);

        await db.CreateContainerIfNotExistsAsync(new ContainerProperties(CosmosContainers.Idempotency, "/userId")
        {
            DefaultTimeToLive = -1 // Per-item TTL enabled
        }, cancellationToken: ct);

        var productsContainer = db.GetContainer(CosmosContainers.Products);
        var now = DateTimeOffset.UtcNow;

        foreach (var product in SeedCatalogue.GetDefaultProducts(now))
        {
            var doc = ProductDocument.FromDomain(product);
            try
            {
                await productsContainer.CreateItemAsync(doc, new PartitionKey(doc.Id), cancellationToken: ct);
                _logger.LogInformation("Seeded product {ProductId} ({ProductName})", doc.Id, doc.Name);
            }
            catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
            {
                // Already seeded; preserve existing stock/price mutations.
            }
        }
    }
}
