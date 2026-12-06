using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace IplStore.Infrastructure;

public sealed class CosmosHealthCheck : IHealthCheck
{
    private readonly CosmosClient _client;
    private readonly CosmosOptions _options;

    public CosmosHealthCheck(CosmosClient client, IOptions<CosmosOptions> options)
    {
        _client = client;
        _options = options.Value;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(3));
            await _client.GetDatabase(_options.DatabaseName).ReadAsync(cancellationToken: cts.Token);
            return HealthCheckResult.Healthy("Cosmos DB is reachable.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Cosmos DB health check failed.", ex);
        }
    }
}
