using Business.Caching;
using Business.Interfaces;
using Business.Services;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Business;

public static class DependencyInjection
{
    public static IServiceCollection AddBusinessServices(
        this IServiceCollection services,
        string? redisConnectionString = null)
    {
        services.AddScoped<IBranchService, BranchService>();
        services.AddScoped<IProgramService, ProgramService>();
        services.AddScoped<IStudentService, StudentService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<ICollectionService, CollectionService>();
        services.AddScoped<IDueReportService, DueReportService>();

        if (string.IsNullOrWhiteSpace(redisConnectionString))
        {
            services.AddSingleton<ICacheStore, NoCacheStore>();

            return services;
        }

        var options = ConfigurationOptions.Parse(redisConnectionString);

        // The API must start and serve requests whether or not Redis is up, and a cache miss
        // caused by an outage must not hold a request open: fail the command, fall back to SQL.
        options.AbortOnConnectFail = false;
        options.BacklogPolicy = BacklogPolicy.FailFast;
        options.ConnectTimeout = 1000;
        options.SyncTimeout = 1000;

        services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(options));
        services.AddSingleton<ICacheStore, RedisCacheStore>();

        return services;
    }
}
