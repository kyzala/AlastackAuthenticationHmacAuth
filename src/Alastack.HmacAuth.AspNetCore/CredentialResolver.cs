using Alastack.HmacAuth.Credentials;
using Microsoft.Extensions.Logging;

namespace Alastack.HmacAuth.AspNetCore;

/// <summary>
/// Shared credential lookup and cache key construction used by the Hmac and Hawk handlers.
/// </summary>
internal static class CredentialResolver
{
    public static string GetCredentialKey(string? cacheKeyPrefix, string id)
        => String.IsNullOrWhiteSpace(cacheKeyPrefix) ? id : $"{cacheKeyPrefix}||{id}";

    public static string GetNonceKey(string? cacheKeyPrefix, string id, string nonce)
        => String.IsNullOrWhiteSpace(cacheKeyPrefix) ? $"{id}||{nonce}" : $"{cacheKeyPrefix}||{id}||{nonce}";

    /// <summary>
    /// Reads the credential from the cache, falls back to the provider, validates it and caches the result.
    /// </summary>
    /// <returns>The credential, or <c>null</c> when it was not found or is incomplete.</returns>
    public static async Task<TCredential?> ResolveAsync<TCredential>(
        ICredentialProvider<TCredential> provider,
        ICredentialCache<TCredential> credentialCache,
        long credentialCacheTime,
        string cacheKey,
        string id,
        Func<TCredential, bool> isComplete,
        ILogger logger,
        string scheme) where TCredential : class
    {
        TCredential? credential = null;
        if (credentialCacheTime > 0)
        {
            credential = await credentialCache.GetCredentialAsync(cacheKey);
        }
        if (credential != null)
        {
            return credential;
        }

        try
        {
            credential = await provider.GetCredentialAsync(id);
        }
        catch (Exception ex)
        {
            ServerLogMessages.CredentialProviderFailed(logger, ex, scheme, id);
            throw;
        }
        if (credential == null || !isComplete(credential))
        {
            ServerLogMessages.CredentialNotFound(logger, scheme, id);
            return default;
        }
        if (credentialCacheTime > 0)
        {
            await credentialCache.SetCredentialAsync(cacheKey, credential, credentialCacheTime);
        }
        return credential;
    }
}
