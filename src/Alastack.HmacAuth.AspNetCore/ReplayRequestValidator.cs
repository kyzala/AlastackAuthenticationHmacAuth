using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Alastack.HmacAuth.AspNetCore;

/// <summary>
/// The default implementation of <see cref="IReplayRequestValidator"/>.
/// </summary>
public class ReplayRequestValidator : IReplayRequestValidator
{
    private const int CleanupInterval = 1024;

    private readonly IDataCache _dataCache;

    private readonly ILogger _logger;

    /// <summary>
    /// Process-local nonce registry; an atomic add is required so concurrent requests cannot both pass.
    /// </summary>
    private readonly ConcurrentDictionary<string, long> _recentRequests = new(StringComparer.Ordinal);

    private int _requestCount;

    /// <summary>
    /// Initializes a new instance of <see cref="ReplayRequestValidator"/>.
    /// </summary>
    /// <param name="dataCache"><see cref="IDataCache"/></param>
    /// <param name="logger">The optional logger.</param>
    public ReplayRequestValidator(IDataCache dataCache, ILogger? logger = null)
    {
        _dataCache = dataCache;
        _logger = logger ?? NullLogger.Instance;
    }

    /// <inheritdoc />
    public async Task<bool> ValidateAsync(string id, string nonce, long timestamp, long maxReplayRequestAge, CancellationToken cancellationToken = default)
    {
        if (maxReplayRequestAge <= 0)
        {
            return false;
        }
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (!TryRegister(id, now, maxReplayRequestAge))
        {
            ServerLogMessages.ReplayRequestDetected(_logger, id, nonce, timestamp);
            return true;
        }
        // IDataCache has no atomic add; this lookup keeps rejecting requests seen by other instances.
        var val = await _dataCache.GetAsync(id, cancellationToken);
        if (val != null)
        {
            ServerLogMessages.ReplayRequestDetected(_logger, id, nonce, timestamp);
            return true;
        }
        await _dataCache.SetStringAsync(id, now.ToString(CultureInfo.InvariantCulture), TimeSpan.FromSeconds(maxReplayRequestAge), cancellationToken);
        return false;
    }

    private bool TryRegister(string id, long now, long maxReplayRequestAge)
    {
        while (true)
        {
            if (!_recentRequests.TryGetValue(id, out var seenAt))
            {
                if (_recentRequests.TryAdd(id, now))
                {
                    CleanupIfNeeded(now, maxReplayRequestAge);
                    return true;
                }
                continue;
            }
            if (now - seenAt <= maxReplayRequestAge)
            {
                return false;
            }
            if (_recentRequests.TryUpdate(id, now, seenAt))
            {
                return true;
            }
        }
    }

    private void CleanupIfNeeded(long now, long maxReplayRequestAge)
    {
        if (Interlocked.Increment(ref _requestCount) % CleanupInterval != 0)
        {
            return;
        }
        foreach (var pair in _recentRequests)
        {
            if (now - pair.Value > maxReplayRequestAge)
            {
                _recentRequests.TryRemove(pair);
            }
        }
    }
}
