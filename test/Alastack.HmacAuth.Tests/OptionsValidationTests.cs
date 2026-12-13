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

public class OptionsValidationTests
{
    [Fact]
    public void HmacOptions_Validate_WithCredentialProvider_DoesNotThrow()
    {
        var options = new HmacOptions { CredentialProvider = CreateHmacProvider() };

        options.Validate();
    }

    [Fact]
    public void HmacOptions_Validate_NegativeMaxReplayRequestAge_Throws()
    {
        var options = new HmacOptions { CredentialProvider = CreateHmacProvider(), MaxReplayRequestAge = -1 };

        var exception = Assert.Throws<ArgumentException>(options.Validate);
        Assert.Equal("MaxReplayRequestAge", exception.ParamName);
    }

    [Fact]
    public void HmacOptions_Validate_NegativeCredentialCacheTime_Throws()
    {
        var options = new HmacOptions { CredentialProvider = CreateHmacProvider(), CredentialCacheTime = -1 };

        var exception = Assert.Throws<ArgumentException>(options.Validate);
        Assert.Equal("CredentialCacheTime", exception.ParamName);
    }

    [Fact]
    public void HmacOptions_Validate_NullCredentialProvider_Throws()
    {
        var options = new HmacOptions();

        var exception = Assert.Throws<ArgumentException>(options.Validate);
        Assert.Equal("CredentialProvider", exception.ParamName);
    }

    [Fact]
    public void HawkOptions_Validate_WithCredentialProvider_DoesNotThrow()
    {
        var options = new HawkOptions { CredentialProvider = CreateHawkProvider() };

        options.Validate();
    }

    [Fact]
    public void HawkOptions_Validate_NegativeMaxReplayRequestAge_Throws()
    {
        var options = new HawkOptions { CredentialProvider = CreateHawkProvider(), MaxReplayRequestAge = -1 };

        var exception = Assert.Throws<ArgumentException>(options.Validate);
        Assert.Equal("MaxReplayRequestAge", exception.ParamName);
    }

    [Fact]
    public void HawkOptions_Validate_NegativeCredentialCacheTime_Throws()
    {
        var options = new HawkOptions { CredentialProvider = CreateHawkProvider(), CredentialCacheTime = -1 };

        var exception = Assert.Throws<ArgumentException>(options.Validate);
        Assert.Equal("CredentialCacheTime", exception.ParamName);
    }

    [Fact]
    public void HawkOptions_Validate_NullCredentialProvider_Throws()
    {
        var options = new HawkOptions();

        var exception = Assert.Throws<ArgumentException>(options.Validate);
        Assert.Equal("CredentialProvider", exception.ParamName);
    }

    [Fact]
    public void HmacOptionsValidator_ValidSettings_Succeeds()
    {
        var result = new HmacOptionsValidator().Validate(null, new HmacSettings { AppId = "id", AppSecret = "secret" });

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void HmacOptionsValidator_WhitespaceAppSecret_Fails()
    {
        var result = new HmacOptionsValidator().Validate(null, new HmacSettings { AppId = "id", AppSecret = " " });

        Assert.True(result.Failed);
        Assert.Contains("AppSecret must not be null or whitespace.", result.FailureMessage);
    }

    [Fact]
    public void HawkOptionsValidator_ValidSettings_Succeeds()
    {
        var result = new HawkOptionsValidator().Validate(null, new HawkSettings { AuthId = "id", AuthKey = "key" });

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void HawkOptionsValidator_MissingAuthKey_Fails()
    {
        var result = new HawkOptionsValidator().Validate(null, new HawkSettings { AuthId = "id", AuthKey = null! });

        Assert.True(result.Failed);
        Assert.Contains("AuthKey must not be null or whitespace.", result.FailureMessage);
    }

    [Fact]
    public void HmacConfigValidator_EmptySettings_ListsEveryMissingFieldOnItsOwnLine()
    {
        var result = new HmacConfigValidator().Validate(new HmacSettings
        {
            AppId = null!,
            AppSecret = null!,
            HmacAlgorithm = null!,
            HashAlgorithm = null!
        });

        Assert.False(result.Succeeded);
        foreach (var name in new[] { "AppId", "AppSecret", "HmacAlgorithm", "HashAlgorithm" })
        {
            Assert.Contains($"{name} must not be null or whitespace.", result.FailureMessage);
        }
        Assert.Contains(Environment.NewLine, result.FailureMessage);
    }

    [Fact]
    public void HawkConfigValidator_EmptySettings_ListsEveryMissingFieldOnItsOwnLine()
    {
        var result = new HawkConfigValidator().Validate(new HawkSettings
        {
            AuthId = null!,
            AuthKey = null!,
            MacAlgorithm = null!,
            HashAlgorithm = null!
        });

        Assert.False(result.Succeeded);
        foreach (var name in new[] { "AuthId", "AuthKey", "MacAlgorithm", "HashAlgorithm" })
        {
            Assert.Contains($"{name} must not be null or whitespace.", result.FailureMessage);
        }
        Assert.Contains(Environment.NewLine, result.FailureMessage);
    }

    [Fact]
    public async Task HmacRequest_WithCredentialMissingSecret_Returns401()
    {
        using var host = await new HostBuilder()
            .ConfigureWebHost(builder => builder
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
                            options.CredentialProvider = new MemoryCredentialProvider<HmacCredential>(
                                new Dictionary<string, HmacCredential>
                                {
                                    ["id123"] = new HmacCredential { AppId = "id123" } // AppSecret intentionally missing
                                });
                        });
                })
                .Configure(app =>
                {
                    app.UseRouting();
                    app.UseAuthentication();
                    app.UseAuthorization();
                    app.UseEndpoints(endpoints => endpoints.MapGet("/api/TodoItems/{id}", () => "Ok").RequireAuthorization());
                }))
            .StartAsync();

        var server = host.GetTestServer();
        server.BaseAddress = new Uri("http://example.com");
        using var client = server.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/TodoItems/1");
        request.Headers.TryAddWithoutValidation("Authorization", CreateHmacAuthorization());

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("Invalid credential.", response.Headers.WwwAuthenticate.ToString());
    }

    [Fact]
    public async Task HawkRequest_WithCredentialMissingAuthKey_Returns401()
    {
        using var host = await new HostBuilder()
            .ConfigureWebHost(builder => builder
                .UseTestServer()
                .ConfigureServices(services =>
                {
                    services.AddMemoryCache();
                    services.AddRouting();
                    services.AddAuthorization();
                    services.AddAuthentication(options => options.DefaultScheme = HawkDefaults.AuthenticationScheme)
                        .AddHawk(options =>
                        {
                            options.EnableChallenge = true;
                            options.CredentialProvider = new MemoryCredentialProvider<HawkCredential>(
                                new Dictionary<string, HawkCredential>
                                {
                                    ["id123"] = new HawkCredential { AuthId = "id123" } // AuthKey intentionally missing
                                });
                        });
                })
                .Configure(app =>
                {
                    app.UseRouting();
                    app.UseAuthentication();
                    app.UseAuthorization();
                    app.UseEndpoints(endpoints => endpoints.MapGet("/api/TodoItems/{id}", () => "Ok").RequireAuthorization());
                }))
            .StartAsync();

        var server = host.GetTestServer();
        server.BaseAddress = new Uri("http://example.com");
        using var client = server.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/TodoItems/1");
        request.Headers.TryAddWithoutValidation("Authorization",
            $"Hawk id=\"id123\", ts=\"{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}\", nonce=\"{Guid.NewGuid():N}\", mac=\"AAAA\"");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("Invalid credential.", response.Headers.WwwAuthenticate.ToString());
    }

    private static MemoryCredentialProvider<HmacCredential> CreateHmacProvider()
        => new(new Dictionary<string, HmacCredential>
        {
            ["id"] = new HmacCredential { AppId = "id", AppSecret = "secret" }
        });

    private static MemoryCredentialProvider<HawkCredential> CreateHawkProvider()
        => new(new Dictionary<string, HawkCredential>
        {
            ["id"] = new HawkCredential { AuthId = "id", AuthKey = "key" }
        });

    private static string CreateHmacAuthorization()
    {
        const string appId = "id123";
        const string appSecret = "3@uo45er?";
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var nonce = Guid.NewGuid().ToString("N");
        var crypto = new DefaultCryptoFactory().Create("HMACSHA256", "SHA256", appSecret);
        var macNormalize = $"{appId}\n{timestamp}\n{nonce}\nGET\n/api/TodoItems/1\nexample.com\n80\n";
        return $"Hmac {appId}:{timestamp}:{nonce}:{crypto.CalculateMac(macNormalize)}:";
    }
}
