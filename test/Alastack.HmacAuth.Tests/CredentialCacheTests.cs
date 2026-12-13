using System.Text.Json.Serialization;
using Alastack.HmacAuth.AspNetCore;

namespace Alastack.HmacAuth.Tests;

public class CredentialCacheTests
{
    [Fact]
    public async Task SetAndGet_WithSourceGeneratedTypeInfo_RoundTrips()
    {
        var dataCache = new DictionaryDataCache();
        var credentialCache = new CredentialCache<HmacCredential>(dataCache, TestCredentialJsonContext.Default.HmacCredential);
        var credential = new HmacCredential
        {
            AppId = "app-1",
            AppSecret = "secret-1",
            HmacAlgorithm = "HMACSHA512",
            HashAlgorithm = "SHA512"
        };

        await credentialCache.SetCredentialAsync("hmac||app-1", credential, 60);
        var result = await credentialCache.GetCredentialAsync("hmac||app-1");

        Assert.NotNull(result);
        Assert.Equal(credential.AppId, result!.AppId);
        Assert.Equal(credential.AppSecret, result.AppSecret);
        Assert.Equal(credential.HmacAlgorithm, result.HmacAlgorithm);
        Assert.Equal(credential.HashAlgorithm, result.HashAlgorithm);
    }

    [Fact]
    public async Task Get_MissingKey_ReturnsNull()
    {
        var credentialCache = new CredentialCache<HmacCredential>(new DictionaryDataCache(), TestCredentialJsonContext.Default.HmacCredential);

        var result = await credentialCache.GetCredentialAsync("hmac||missing");

        Assert.Null(result);
    }

    private sealed class DictionaryDataCache : IDataCache
    {
        private readonly Dictionary<string, byte[]> _data = new();

        public Task<byte[]?> GetAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult(_data.TryGetValue(key, out var value) ? value : null);

        public Task SetAsync(string key, byte[] value, TimeSpan absoluteExpirationRelativeToNow, CancellationToken cancellationToken = default)
        {
            _data[key] = value;
            return Task.CompletedTask;
        }
    }
}

[JsonSerializable(typeof(HmacCredential))]
internal sealed partial class TestCredentialJsonContext : JsonSerializerContext
{
}
