using System.Net;
using IplStore.Application;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IplStore.Infrastructure;

public sealed class CosmosDbInitializer
{
    private readonly CosmosClient _client;
    private readonly CosmosOptions _options;
    private readonly IPasswordHasher _hasher;
    private readonly ILogger<CosmosDbInitializer> _logger;

    public CosmosDbInitializer(
        CosmosClient client,
        IOptions<CosmosOptions> options,
        IPasswordHasher hasher,
        ILogger<CosmosDbInitializer> logger)
    {
        _client = client;
        _options = options.Value;
        _hasher = hasher;
        _logger = logger;
    }

    public async Task InitializeAndSeedAsync(CancellationToken ct = default)
    {
        var dbResponse = await _client.CreateDatabaseIfNotExistsAsync(_options.DatabaseName, cancellationToken: ct);
        var db = dbResponse.Database;

        var productsProps = new ContainerProperties(CosmosContainers.Products, "/id")
        {
            IndexingPolicy =
            {
                Automatic = true,
                IndexingMode = IndexingMode.Consistent
            }
        };
        productsProps.IndexingPolicy.CompositeIndexes.Add(new System.Collections.ObjectModel.Collection<CompositePath>
        {
            new() { Path = "/priceInr", Order = CompositePathSortOrder.Ascending },
            new() { Path = "/id", Order = CompositePathSortOrder.Ascending }
        });
        await db.CreateContainerIfNotExistsAsync(productsProps, cancellationToken: ct);

        await db.CreateContainerIfNotExistsAsync(new ContainerProperties(CosmosContainers.AuditLogs, "/entityId"), cancellationToken: ct);
        await db.CreateContainerIfNotExistsAsync(new ContainerProperties(CosmosContainers.Carts, "/userId"), cancellationToken: ct);
        await db.CreateContainerIfNotExistsAsync(new ContainerProperties(CosmosContainers.Orders, "/userId"), cancellationToken: ct);
        await db.CreateContainerIfNotExistsAsync(new ContainerProperties(CosmosContainers.Franchises, "/id"), cancellationToken: ct);
        await db.CreateContainerIfNotExistsAsync(new ContainerProperties(CosmosContainers.Users, "/id"), cancellationToken: ct);

        await db.CreateContainerIfNotExistsAsync(new ContainerProperties(CosmosContainers.Idempotency, "/userId")
        {
            DefaultTimeToLive = -1
        }, cancellationToken: ct);

        await db.CreateContainerIfNotExistsAsync(new ContainerProperties(CosmosContainers.CheckoutSagas, "/userId")
        {
            DefaultTimeToLive = -1
        }, cancellationToken: ct);

        var now = DateTimeOffset.UtcNow;

        var franchisesContainer = db.GetContainer(CosmosContainers.Franchises);
        foreach (var f in SeedCatalogue.GetDefaultFranchises(now))
        {
            var doc = FranchiseDocument.FromDomain(f);
            try { await franchisesContainer.CreateItemAsync(doc, new PartitionKey(doc.Id), cancellationToken: ct); }
            catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.Conflict) { }
        }

        var usersContainer = db.GetContainer(CosmosContainers.Users);
        foreach (var u in SeedCatalogue.GetDefaultUsers(now, _hasher))
        {
            var doc = UserDocument.FromDomain(u);
            try { await usersContainer.CreateItemAsync(doc, new PartitionKey(doc.Id), cancellationToken: ct); }
            catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.Conflict) { }
        }

        var productsContainer = db.GetContainer(CosmosContainers.Products);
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
