using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Alastack.HmacAuth.AspNetCore;

/// <summary>
/// The common implementation of <see cref="ICredentialCache{TCredential}"/>.
/// </summary>
/// <typeparam name="TCredential">A credential type.</typeparam>
public class CredentialCache<TCredential> : ICredentialCache<TCredential>
{
    private readonly IDataCache _dataCache;

    private readonly ILogger _logger;

    private readonly JsonTypeInfo<TCredential> _jsonTypeInfo;

    /// <summary>
    /// Initializes a new instance of <see cref="CredentialCache{TCredential}"/>.
    /// </summary>
    /// <param name="dataCache"><see cref="IDataCache"/></param>
    /// <param name="jsonTypeInfo">
    /// The JSON contract for <typeparamref name="TCredential"/>, usually produced by a source-generated
    /// <see cref="System.Text.Json.Serialization.JsonSerializerContext"/>. Using it keeps the cache compatible with
    /// Native AOT and applications that disable reflection-based serialization.
    /// </param>
    /// <param name="logger">The optional logger.</param>
    public CredentialCache(IDataCache dataCache, JsonTypeInfo<TCredential> jsonTypeInfo, ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        _dataCache = dataCache;
        _jsonTypeInfo = jsonTypeInfo;
        _logger = logger ?? NullLogger.Instance;
    }

    /// <inheritdoc />
    public async Task<TCredential?> GetCredentialAsync(string key, CancellationToken cancellationToken = default)
    {
        var data = await _dataCache.GetStringAsync(key, cancellationToken);
        if (data != null)
        {
            ServerLogMessages.CredentialCacheHit(_logger, key);
            return JsonSerializer.Deserialize(data, _jsonTypeInfo);
        }
        ServerLogMessages.CredentialCacheMiss(_logger, key);
        return default;
    }

    /// <inheritdoc />
    public async Task SetCredentialAsync(string key, TCredential credential, long cacheTime, CancellationToken cancellationToken = default)
    {
        var data = JsonSerializer.Serialize(credential, _jsonTypeInfo);
        await _dataCache.SetStringAsync(key, data, TimeSpan.FromSeconds(cacheTime), cancellationToken);
        ServerLogMessages.CredentialCached(_logger, key, cacheTime);
    }
}
