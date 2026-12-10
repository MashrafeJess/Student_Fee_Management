using System.Text.Json;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Business.Caching;

public sealed class RedisCacheStore : ICacheStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisCacheStore> _logger;

    public RedisCacheStore(IConnectionMultiplexer redis, ILogger<RedisCacheStore> logger)
    {
        _redis = redis;
        _logger = logger;
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default) where T : class
    {
        try
        {
            return Deserialize<T>(await _redis.GetDatabase().StringGetAsync(key));
        }
        catch (Exception ex) when (IsCacheFailure(ex))
        {
            Degrade(ex, key);
            return null;
        }
    }

    public async Task SetAsync<T>(
        string key,
        T value,
        TimeSpan timeToLive,
        CancellationToken cancellationToken = default) where T : class
    {
        try
        {
            await _redis.GetDatabase().StringSetAsync(key, Serialize(value), timeToLive);
        }
        catch (Exception ex) when (IsCacheFailure(ex))
        {
            Degrade(ex, key);
        }
    }

    public async Task<T?> GetFromGroupAsync<T>(
        string group,
        string field,
        CancellationToken cancellationToken = default) where T : class
    {
        try
        {
            return Deserialize<T>(await _redis.GetDatabase().HashGetAsync(group, field));
        }
        catch (Exception ex) when (IsCacheFailure(ex))
        {
            Degrade(ex, $"{group}[{field}]");
            return null;
        }
    }

    public async Task SetInGroupAsync<T>(
        string group,
        string field,
        T value,
        TimeSpan timeToLive,
        CancellationToken cancellationToken = default) where T : class
    {
        try
        {
            var db = _redis.GetDatabase();

            var write = db.HashSetAsync(group, field, Serialize(value));
            var expire = db.KeyExpireAsync(group, timeToLive);

            await Task.WhenAll(write, expire);
        }
        catch (Exception ex) when (IsCacheFailure(ex))
        {
            Degrade(ex, $"{group}[{field}]");
        }
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default) =>
        await RemoveAsync([key], cancellationToken);

    public async Task RemoveAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken = default)
    {
        if (keys.Count == 0)
        {
            return;
        }

        try
        {
            var redisKeys = new RedisKey[keys.Count];

            for (var i = 0; i < keys.Count; i++)
            {
                redisKeys[i] = keys[i];
            }

            await _redis.GetDatabase().KeyDeleteAsync(redisKeys);
        }
        catch (Exception ex) when (IsCacheFailure(ex))
        {
            Degrade(ex, string.Join(", ", keys));
        }
    }

    private static string Serialize<T>(T value) => JsonSerializer.Serialize(value, SerializerOptions);

    private static T? Deserialize<T>(RedisValue value) where T : class
    {
        if (value.IsNullOrEmpty)
        {
            return null;
        }

        string json = value!;

        return JsonSerializer.Deserialize<T>(json, SerializerOptions);
    }

    // A cache is an optimisation, never a source of truth: if Redis is unreachable the request
    // still has to succeed against PostgreSQL.
    private static bool IsCacheFailure(Exception ex) =>
        ex is RedisException or JsonException or TimeoutException or ObjectDisposedException;

    private void Degrade(Exception ex, string key) =>
        _logger.LogWarning(ex, "Redis unavailable for key {CacheKey}; serving from the database.", key);
}
