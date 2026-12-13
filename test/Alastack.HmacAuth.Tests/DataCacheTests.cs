using Alastack.HmacAuth.AspNetCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;

namespace Alastack.HmacAuth.Tests;

public class DataCacheTests
{
    [Fact]
    public void Constructor_WithoutAnyCache_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new DataCache(null, null));
    }

    [Fact]
    public async Task MemoryCache_RoundTripsValues()
    {
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var dataCache = new DataCache(memoryCache);
        var value = new byte[] { 1, 2, 3 };

        await dataCache.SetAsync("key", value, TimeSpan.FromMinutes(1));

        Assert.Equal(value, await dataCache.GetAsync("key"));
        Assert.Null(await dataCache.GetAsync("missing"));
    }

    [Fact]
    public async Task DistributedCache_TakesPrecedenceAndAppliesAbsoluteExpiration()
    {
        var distributedCache = new RecordingDistributedCache();
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var dataCache = new DataCache(memoryCache, distributedCache);
        var value = new byte[] { 4, 5 };
        var expiration = TimeSpan.FromSeconds(42);

        await dataCache.SetAsync("key", value, expiration);

        Assert.Equal(value, await dataCache.GetAsync("key"));
        Assert.Equal(expiration, distributedCache.LastOptions!.AbsoluteExpirationRelativeToNow);
        // The distributed cache wins, so nothing is written to the memory cache.
        Assert.Null(memoryCache.Get<byte[]>("key"));
    }

    private sealed class RecordingDistributedCache : IDistributedCache
    {
        private readonly Dictionary<string, byte[]> _values = new(StringComparer.Ordinal);

        public DistributedCacheEntryOptions? LastOptions { get; private set; }

        public byte[]? Get(string key) => _values.TryGetValue(key, out var value) ? value : null;

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => Task.FromResult(Get(key));

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options)
        {
            _values[key] = value;
            LastOptions = options;
        }

        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
        {
            Set(key, value, options);
            return Task.CompletedTask;
        }

        public void Refresh(string key)
        {
        }

        public Task RefreshAsync(string key, CancellationToken token = default) => Task.CompletedTask;

        public void Remove(string key) => _values.Remove(key);

        public Task RemoveAsync(string key, CancellationToken token = default)
        {
            _values.Remove(key);
            return Task.CompletedTask;
        }
    }
}
