using IplStore.Application;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace IplStore.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddIplStoreInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<CosmosOptions>(configuration.GetSection(CosmosOptions.SectionName));
        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.SectionName));
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<ITokenService, JwtAndPaymentTokenService>();

        var cosmosOpts = configuration.GetSection(CosmosOptions.SectionName).Get<CosmosOptions>() ?? new CosmosOptions();

        if (string.Equals(cosmosOpts.StorageProvider, "InMemory", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<InMemoryStoreState>();
            services.AddSingleton<IProductRepository, InMemoryProductRepository>();
            services.AddSingleton<ICartRepository, InMemoryCartRepository>();
            services.AddSingleton<IOrderRepository, InMemoryOrderRepository>();
            services.AddSingleton<IAuditRepository, InMemoryAuditRepository>();
            services.AddSingleton<IIdempotencyStore, InMemoryIdempotencyStore>();
            services.AddSingleton<IUserRepository, InMemoryUserRepository>();
            services.AddSingleton<IFranchiseRepository, InMemoryFranchiseRepository>();
            services.AddSingleton<ICheckoutSagaRepository, InMemoryCheckoutSagaRepository>();
        }
        else
        {
            services.AddSingleton(sp =>
            {
                var opts = sp.GetRequiredService<IOptions<CosmosOptions>>().Value;
                var clientOptions = new CosmosClientOptions
                {
                    ConsistencyLevel = ConsistencyLevel.Session,
                    RequestTimeout = TimeSpan.FromSeconds(10),
                    MaxRetryAttemptsOnRateLimitedRequests = 5,
                    MaxRetryWaitTimeOnRateLimitedRequests = TimeSpan.FromSeconds(10)
                };

                if (opts.UseEmulatorSslBypass)
                {
                    clientOptions.HttpClientFactory = () => new HttpClient(new HttpClientHandler
                    {
                        ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
                    });
                    clientOptions.ConnectionMode = ConnectionMode.Gateway;
                }

                return new CosmosClient(opts.Endpoint, opts.Key, clientOptions);
            });

            services.AddSingleton<CosmosDbInitializer>();
            services.AddScoped<IProductRepository, CosmosProductRepository>();
            services.AddScoped<ICartRepository, CosmosCartRepository>();
            services.AddScoped<IOrderRepository, CosmosOrderRepository>();
            services.AddScoped<IAuditRepository, CosmosAuditRepository>();
            services.AddScoped<IIdempotencyStore, CosmosIdempotencyStore>();
            services.AddScoped<IUserRepository, CosmosUserRepository>();
            services.AddScoped<IFranchiseRepository, CosmosFranchiseRepository>();
            services.AddScoped<ICheckoutSagaRepository, CosmosCheckoutSagaRepository>();
            services.AddHealthChecks().AddCheck<CosmosHealthCheck>("cosmosdb");
        }

        services.AddScoped<CatalogueService>();
        services.AddScoped<CartService>();
        services.AddScoped<CheckoutService>();
        services.AddScoped<OrderService>();
        services.AddScoped<AuthService>();
        services.AddScoped<AddressService>();
        services.AddScoped<FranchiseService>();
        services.AddScoped<SuperAdminService>();
        services.AddScoped<V2CheckoutService>();

        return services;
    }
}
