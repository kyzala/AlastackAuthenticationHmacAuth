using Alastack.HmacAuth.AspNetCore;
using Alastack.HmacAuth.EFCore;
using Microsoft.EntityFrameworkCore;

namespace Alastack.HmacAuth.Tests;

public class EFCoreCredentialProviderTests
{
    private const string TableName = "Credentials";
    private const string KeyName = nameof(HmacCredential.AppId);

    [Fact]
    public async Task GetCredentialAsync_ReturnsSeededCredential()
    {
        var options = CreateOptions();
        await SeedAsync(options, new HmacCredential { AppId = "id1", AppSecret = "secret1" });
        var provider = new EFCoreCredentialProvider<HmacCredential>(options, TableName, KeyName);

        var credential = await provider.GetCredentialAsync("id1");

        Assert.NotNull(credential);
        Assert.Equal("id1", credential!.AppId);
        Assert.Equal("secret1", credential.AppSecret);
    }

    [Fact]
    public async Task GetCredentialAsync_UnknownId_ReturnsNull()
    {
        var options = CreateOptions();
        await SeedAsync(options, new HmacCredential { AppId = "id1", AppSecret = "secret1" });
        var provider = new EFCoreCredentialProvider<HmacCredential>(options, TableName, KeyName);

        Assert.Null(await provider.GetCredentialAsync("unknown"));
    }

    private static DbContextOptions<CredentialContext<HmacCredential>> CreateOptions()
        => new DbContextOptionsBuilder<CredentialContext<HmacCredential>>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

    private static async Task SeedAsync(
        DbContextOptions<CredentialContext<HmacCredential>> options,
        HmacCredential credential)
    {
        using var context = new CredentialContext<HmacCredential>(options, TableName, KeyName);
        context.Credentials.Add(credential);
        await context.SaveChangesAsync();
    }
}
