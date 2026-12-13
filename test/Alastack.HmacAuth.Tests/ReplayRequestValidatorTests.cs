using System.Collections.Concurrent;
using Alastack.HmacAuth.AspNetCore;

namespace Alastack.HmacAuth.Tests;

public class ReplayRequestValidatorTests
{
    [Fact]
    public async Task ValidateAsync_Disabled_ReturnsFalse()
    {
        var validator = new ReplayRequestValidator(new MemoryDataCache());

        Assert.False(await validator.ValidateAsync("key", "nonce", 1, 0));
        Assert.False(await validator.ValidateAsync("key", "nonce", 1, 0));
    }

    [Fact]
    public async Task ValidateAsync_SequentialSameNonce_SecondCallIsReplay()
    {
        var validator = new ReplayRequestValidator(new MemoryDataCache());

        Assert.False(await validator.ValidateAsync("key", "nonce", 1, 60));
        Assert.True(await validator.ValidateAsync("key", "nonce", 1, 60));
    }

    [Fact]
    public async Task ValidateAsync_ConcurrentSameNonce_AllowsOnlyOneRequest()
    {
        var validator = new ReplayRequestValidator(new MemoryDataCache());

        var results = await Task.WhenAll(Enumerable.Range(0, 32)
            .Select(_ => validator.ValidateAsync("key", "nonce", 1, 60)));

        Assert.Equal(1, results.Count(replay => !replay));
    }

    private sealed class MemoryDataCache : IDataCache
    {
        private readonly ConcurrentDictionary<string, byte[]> _data = new(StringComparer.Ordinal);

        public Task<byte[]?> GetAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult(_data.TryGetValue(key, out var value) ? value : null);

        public Task SetAsync(string key, byte[] value, TimeSpan absoluteExpirationRelativeToNow, CancellationToken cancellationToken = default)
        {
            _data[key] = value;
            return Task.CompletedTask;
        }
    }
}
