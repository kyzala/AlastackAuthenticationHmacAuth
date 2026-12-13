using Alastack.HmacAuth.AspNetCore;
using Alastack.HmacAuth.LiteDB;

namespace Alastack.HmacAuth.Tests;

public class LiteDBCredentialProviderTests
{
    [Fact]
    public async Task GetCredentialAsync_ReturnsStoredCredential()
    {
        var provider = CreateProvider();
        provider.AddCredential(new HmacCredential { AppId = "id1", AppSecret = "secret1" });

        var credential = await provider.GetCredentialAsync("id1");

        Assert.NotNull(credential);
        Assert.Equal("id1", credential!.AppId);
        Assert.Equal("secret1", credential.AppSecret);
    }

    [Fact]
    public async Task GetCredentialAsync_UnknownId_ReturnsNull()
    {
        var provider = CreateProvider();
        provider.AddCredential(new HmacCredential { AppId = "id1", AppSecret = "secret1" });

        Assert.Null(await provider.GetCredentialAsync("unknown"));
    }

    private static LiteDBCredentialProvider<HmacCredential> CreateProvider()
        => new(new LiteDBCredentialProviderSettings
        {
            ConnectionString = "Filename=:memory:",
            CollectionName = "credentials",
            KeyName = nameof(HmacCredential.AppId)
        });
}
