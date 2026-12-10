namespace Business.Caching;

public interface ICacheStore
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default) where T : class;

    Task SetAsync<T>(
        string key,
        T value,
        TimeSpan timeToLive,
        CancellationToken cancellationToken = default) where T : class;

    Task<T?> GetFromGroupAsync<T>(
        string group,
        string field,
        CancellationToken cancellationToken = default) where T : class;

    Task SetInGroupAsync<T>(
        string group,
        string field,
        T value,
        TimeSpan timeToLive,
        CancellationToken cancellationToken = default) where T : class;

    Task RemoveAsync(string key, CancellationToken cancellationToken = default);

    Task RemoveAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken = default);
}
