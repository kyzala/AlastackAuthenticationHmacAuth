using Alastack.HmacAuth;
using Alastack.HmacAuth.AspNetCore;
using Alastack.HmacAuth.Credentials;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

const string hmacAppId = "aot-app";
const string hmacSecret = "aot-secret";
const string hawkAuthId = "aot-hawk";
const string hawkKey = "aot-hawk-secret";

var builder = WebApplication.CreateSlimBuilder(args);
builder.Logging.ClearProviders();
builder.WebHost.UseUrls("http://127.0.0.1:0");
builder.Services.AddMemoryCache();
builder.Services.AddAuthorization();
builder.Services.AddAuthentication()
    .AddHmac(options => options.CredentialProvider = new MemoryCredentialProvider<HmacCredential>(
        new Dictionary<string, HmacCredential>
        {
            [hmacAppId] = new HmacCredential { AppId = hmacAppId, AppSecret = hmacSecret }
        }))
    .AddHawk(options =>
    {
        options.EnableServerAuthorization = true;
        options.CredentialProvider = new MemoryCredentialProvider<HawkCredential>(
            new Dictionary<string, HawkCredential>
            {
                [hawkAuthId] = new HawkCredential { AuthId = hawkAuthId, AuthKey = hawkKey, EnableServerAuthorization = true }
            });
    });

var app = builder.Build();
app.UseAuthentication();
app.UseHawkServerAuthorization();
app.UseAuthorization();
app.MapGet("/hmac", (HttpContext context) => context.User.Identity?.Name)
    .RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = HmacDefaults.AuthenticationScheme });
app.MapGet("/hawk", (HttpContext context) => context.User.Identity?.Name)
    .RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = HawkDefaults.AuthenticationScheme });

await app.StartAsync();

var address = app.Services.GetRequiredService<IServer>()
    .Features.Get<IServerAddressesFeature>()!.Addresses.First();

using var hmacClient = new HttpClient(new HmacDelegatingHandler(hmacAppId, hmacSecret) { InnerHandler = new HttpClientHandler() }) { BaseAddress = new Uri(address) };
using var hawkClient = new HttpClient(new HawkDelegatingHandler(hawkAuthId, hawkKey) { InnerHandler = new HttpClientHandler() }) { BaseAddress = new Uri(address) };

var failures = new List<string>();
Console.WriteLine($"Reflection-based JSON serialization enabled: {System.Text.Json.JsonSerializer.IsReflectionEnabledByDefault}");
await VerifyAsync("Hmac, credential provider", hmacClient, "/hmac", hmacAppId, failures);
await VerifyAsync("Hmac, credential cache", hmacClient, "/hmac", hmacAppId, failures);
await VerifyAsync("Hawk, credential provider", hawkClient, "/hawk", hawkAuthId, failures);
await VerifyAsync("Hawk, credential cache", hawkClient, "/hawk", hawkAuthId, failures);

await app.StopAsync();

foreach (var failure in failures)
{
    Console.WriteLine($"FAIL: {failure}");
}

Console.WriteLine(failures.Count == 0
    ? "AOT smoke test passed."
    : $"AOT smoke test failed: {failures.Count} check(s).");
return failures.Count == 0 ? 0 : 1;

static async Task VerifyAsync(string name, HttpClient client, string path, string expected, List<string> failures)
{
    try
    {
        using var response = await client.GetAsync(path);
        var body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode || body != expected)
        {
            failures.Add($"{name}: {(int)response.StatusCode} '{body}'");
        }
    }
    catch (Exception ex)
    {
        failures.Add($"{name}: {ex.Message}");
    }
}
