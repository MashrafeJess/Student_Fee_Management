namespace Business.Caching;

public sealed class NoCacheStore : ICacheStore
{
    public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default) where T : class =>
        Task.FromResult<T?>(null);

    public Task SetAsync<T>(string key, T value, TimeSpan timeToLive, CancellationToken cancellationToken = default)
        where T : class => Task.CompletedTask;

    public Task<T?> GetFromGroupAsync<T>(string group, string field, CancellationToken cancellationToken = default)
        where T : class => Task.FromResult<T?>(null);

    public Task SetInGroupAsync<T>(
        string group,
        string field,
        T value,
        TimeSpan timeToLive,
        CancellationToken cancellationToken = default) where T : class => Task.CompletedTask;

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task RemoveAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
