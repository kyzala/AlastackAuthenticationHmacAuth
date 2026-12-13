using System.Collections.Concurrent;
using System.Net;
using Alastack.HmacAuth.AspNetCore;
using Alastack.HmacAuth.Credentials;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Alastack.HmacAuth.Tests;

public class HmacCredentialCacheTests
{
    private const string AppId = "id123";
    private const string AppSecret = "3@uo45er?";

    [Theory]
    [InlineData(0, false)]
    [InlineData(60, true)]
    public async Task Authenticate_WritesCredentialCacheOnlyWhenEnabled(long cacheTime, bool expectedWrite)
    {
        var dataCache = new RecordingDataCache();
        using var host = await BuildHostAsync(dataCache, cacheTime);

        var server = host.GetTestServer();
        server.BaseAddress = new Uri("http://example.com");
        using var client = server.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/TodoItems/1");
        request.Headers.TryAddWithoutValidation("Authorization", CreateAuthorization(Guid.NewGuid().ToString("N")));

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(expectedWrite, dataCache.Keys.Contains($"hmac||{AppId}"));
    }

    [Fact]
    public async Task Authenticate_CacheHit_DoesNotCallCredentialProviderAgain()
    {
        var provider = new CountingCredentialProvider(new HmacCredential { AppId = AppId, AppSecret = AppSecret });
        using var host = await BuildHostAsync(new RecordingDataCache(), cacheTime: 60, provider: provider);

        var server = host.GetTestServer();
        server.BaseAddress = new Uri("http://example.com");
        using var client = server.CreateClient();

        var first = await SendAsync(client, CreateAuthorization(Guid.NewGuid().ToString("N")));
        var second = await SendAsync(client, CreateAuthorization(Guid.NewGuid().ToString("N")));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(1, provider.Calls);
    }

    [Fact]
    public async Task Authenticate_EmptyCacheKeyPrefix_UsesNonceInReplayKey()
    {
        using var host = await BuildHostAsync(
            new RecordingDataCache(),
            cacheTime: 0,
            cacheKeyPrefix: "",
            maxReplayRequestAge: 300);

        var server = host.GetTestServer();
        server.BaseAddress = new Uri("http://example.com");
        using var client = server.CreateClient();

        var nonce = Guid.NewGuid().ToString("N");
        var first = await SendAsync(client, CreateAuthorization(nonce));
        // A different nonce must not collide with the previous one when the prefix is empty.
        var second = await SendAsync(client, CreateAuthorization(Guid.NewGuid().ToString("N")));
        // Reusing the first nonce is still detected as a replay.
        var replay = await SendAsync(client, CreateAuthorization(nonce));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Contains("Replay request.", replay.Headers.WwwAuthenticate.ToString());
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string authorization)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/TodoItems/1");
        request.Headers.TryAddWithoutValidation("Authorization", authorization);
        return await client.SendAsync(request);
    }

    private static async Task<IHost> BuildHostAsync(
        IDataCache dataCache,
        long cacheTime,
        ICredentialProvider<HmacCredential>? provider = null,
        string? cacheKeyPrefix = "hmac",
        long maxReplayRequestAge = 0)
    {
        return await new HostBuilder().ConfigureWebHost(builder => builder
            .UseTestServer()
            .ConfigureServices(services =>
            {
                services.AddMemoryCache();
                services.AddRouting();
                services.AddAuthorization();
                services.AddAuthentication(options => options.DefaultScheme = HmacDefaults.AuthenticationScheme)
                    .AddHmac(options =>
                    {
                        options.EnableChallenge = true;
                        options.CredentialCacheTime = cacheTime;
                        options.CacheKeyPrefix = cacheKeyPrefix;
                        // Isolate the credential cache writes from nonce writes unless replay detection is under test.
                        options.MaxReplayRequestAge = maxReplayRequestAge;
                        options.CredentialProvider = provider ?? new MemoryCredentialProvider<HmacCredential>(
                            new Dictionary<string, HmacCredential>
                            {
                                [AppId] = new HmacCredential { AppId = AppId, AppSecret = AppSecret }
                            });
                    });
                services.AddSingleton(dataCache);
            })
            .Configure(app =>
            {
                app.UseRouting();
                app.UseAuthentication();
                app.UseAuthorization();
                app.UseEndpoints(endpoints => endpoints.MapGet("/api/TodoItems/{id}", () => "Ok").RequireAuthorization());
            }))
            .StartAsync();
    }

    private static string CreateAuthorization(string nonce)
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var crypto = new DefaultCryptoFactory().Create("HMACSHA256", "SHA256", AppSecret);
        var macNormalize = $"{AppId}\n{timestamp}\n{nonce}\nGET\n/api/TodoItems/1\nexample.com\n80\n";
        var signature = crypto.CalculateMac(macNormalize);
        return $"Hmac {AppId}:{timestamp}:{nonce}:{signature}:";
    }

    private sealed class RecordingDataCache : IDataCache
    {
        private readonly ConcurrentDictionary<string, byte[]> _data = new(StringComparer.Ordinal);

        public IEnumerable<string> Keys => _data.Keys;

        public Task<byte[]?> GetAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult(_data.TryGetValue(key, out var value) ? value : null);

        public Task SetAsync(string key, byte[] value, TimeSpan absoluteExpirationRelativeToNow, CancellationToken cancellationToken = default)
        {
            _data[key] = value;
            return Task.CompletedTask;
        }
    }

    private sealed class CountingCredentialProvider : ICredentialProvider<HmacCredential>
    {
        private readonly HmacCredential _credential;
        private int _calls;

        public CountingCredentialProvider(HmacCredential credential) => _credential = credential;

        public int Calls => Volatile.Read(ref _calls);

        public Task<HmacCredential?> GetCredentialAsync(string id, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _calls);
            var credential = String.Equals(id, _credential.AppId, StringComparison.Ordinal) ? _credential : null;
            return Task.FromResult(credential);
        }
    }
}
