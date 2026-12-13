using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;

namespace Alastack.HmacAuth.AspNetCore;

/// <summary>
/// In-memory and distributing implementation of <see cref="IDataCache"/>.
/// If both caches are registered, the distributed cache takes precedence and the memory cache is ignored.
/// All expiration is absolute (relative to now); entries are never prolonged by access.
/// </summary>
public class DataCache : IDataCache
{
    private readonly IMemoryCache? _memoryCache;
    private readonly IDistributedCache? _distributedCache;

    /// <summary>
    /// Initializes a new instance of <see cref="DataCache"/>.
    /// </summary>
    /// <param name="memoryCache">Represents a local in-memory cache.</param>
    public DataCache(IMemoryCache memoryCache) : this(memoryCache, null)
    {
    }

    /// <summary>
    /// Initializes a new instance of <see cref="DataCache"/>.
    /// </summary>
    /// <param name="distributedCache">Represents a distributed cache.</param>
    public DataCache(IDistributedCache distributedCache) : this(null, distributedCache)
    {
    }

    /// <summary>
    /// Initializes a new instance of <see cref="DataCache"/>.
    /// </summary>
    /// <param name="memoryCache">Represents a local in-memory cache.</param>
    /// <param name="distributedCache">Represents a distributed cache.</param>
    /// <exception cref="ArgumentNullException">At least one argument can not be null.</exception>
    public DataCache(IMemoryCache? memoryCache, IDistributedCache? distributedCache)
    {
        if (distributedCache == null && memoryCache == null)
        {
            throw new ArgumentNullException($"{nameof(memoryCache)} and {nameof(distributedCache)}", "At least one argument can not be null.");
        }
        _distributedCache = distributedCache;
        _memoryCache = memoryCache;
    }

    /// <inheritdoc />
    public Task<byte[]?> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        if (_distributedCache != null)
        {
            return _distributedCache.GetAsync(key, cancellationToken);
        }
        return Task.FromResult(_memoryCache!.Get<byte[]?>(key));
    }

    /// <inheritdoc />
    public Task SetAsync(string key, byte[] value, TimeSpan absoluteExpirationRelativeToNow, CancellationToken cancellationToken = default)
    {
        if (_distributedCache != null)
        {
            var options = new DistributedCacheEntryOptions().SetAbsoluteExpiration(absoluteExpirationRelativeToNow);
            return _distributedCache.SetAsync(key, value, options, cancellationToken);
        }
        _memoryCache!.Set(key, value, absoluteExpirationRelativeToNow);
        return Task.CompletedTask;
    }
}