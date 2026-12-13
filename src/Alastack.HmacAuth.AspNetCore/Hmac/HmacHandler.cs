using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;

namespace Alastack.HmacAuth.AspNetCore;

/// <summary>
/// Authentication handler for HMAC-based authentication in ASP.NET Core
/// </summary>
public class HmacHandler : AuthenticationHandler<HmacOptions>
{
    /// <summary>
    /// The handler calls methods on the events which give the application control at certain points where processing is occurring. 
    /// If it is not provided a default instance is supplied which does nothing when the methods are called.
    /// </summary>
    protected new HmacEvents Events
    {
        get { return (HmacEvents)base.Events!; }
        set { base.Events = value; }
    }

    /// <summary>
    /// Initializes a new instance of <see cref="HmacHandler"/>
    /// </summary>
    /// <param name="options">The monitor used to track HMAC options changes</param>
    /// <param name="logger">The logger factory used to create loggers</param>
    /// <param name="encoder">The URL encoder used for URL encoding</param>
    public HmacHandler(IOptionsMonitor<HmacOptions> options, ILoggerFactory logger, UrlEncoder encoder) : base(options, logger, encoder)
    {
    }

    /// <inheritdoc />
    /// <summary>
    /// Handles the authentication process for HMAC authentication
    /// </summary>
    /// <returns>
    /// A task that represents the asynchronous authentication operation, containing the
    /// <see cref="AuthenticateResult"/> of the authentication attempt.
    /// </returns>
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("Authorization", out var authorization))
        {
            ServerLogMessages.MissingAuthorizationHeader(Logger, HmacDefaults.AuthenticationScheme, Request.Path);
            return HandleFailureAuthenticateResult("Missing Authorization header.");
        }
        var authorHeaderValue = authorization.First();
        if (authorHeaderValue is null || !authorHeaderValue.StartsWith(HmacDefaults.AuthenticationScheme + " ", StringComparison.Ordinal))
        {
            ServerLogMessages.InvalidAuthorizationScheme(Logger, HmacDefaults.AuthenticationScheme, Request.Path);
            return HandleFailureAuthenticateResult("Invalid authorization scheme.");
        }

        HmacParameters authParams;
        try
        {
            var rawParams = Options.AuthorizationParameterExtractor.Extract(authorHeaderValue);
            if (rawParams.Count != 6)
            {
                ServerLogMessages.UnexpectedParameterCount(Logger, 6, rawParams.Count, HmacDefaults.AuthenticationScheme, Request.Path);
                return HandleFailureAuthenticateResult("Invalid authorization parameters.");
            }
            authParams = HmacParameters.Parse(rawParams);
        }
        catch (Exception ex)
        {
            ServerLogMessages.InvalidAuthorizationParameters(Logger, ex, HmacDefaults.AuthenticationScheme, Request.Path);
            return HandleFailureAuthenticateResult("Invalid authorization parameters.");
        }
        if (Options.MaxReplayRequestAge > 0)
        {
            var nonceKey = CredentialResolver.GetNonceKey(Options.CacheKeyPrefix, authParams.AppId, authParams.Nonce);
            var result = await Options.ReplayRequestValidator.ValidateAsync(nonceKey, authParams.Nonce, authParams.Timestamp, Options.MaxReplayRequestAge);
            if (result)
            {
                ServerLogMessages.ReplayRequestRejected(Logger, HmacDefaults.AuthenticationScheme, authParams.AppId, authParams.Nonce);
                return HandleFailureAuthenticateResult("Replay request.");
            }
        }

        var cacheKey = CredentialResolver.GetCredentialKey(Options.CacheKeyPrefix, authParams.AppId);
        var credential = await CredentialResolver.ResolveAsync(
            Options.CredentialProvider,
            Options.CredentialCache,
            Options.CredentialCacheTime,
            cacheKey,
            authParams.AppId,
            static credential => credential.AppSecret != null,
            Logger,
            HmacDefaults.AuthenticationScheme);
        if (credential == null)
        {
            return HandleFailureAuthenticateResult("Invalid credential.");
        }

        var crypto = Options.CryptoFactory.Create(credential.HmacAlgorithm, credential.HashAlgorithm, credential.AppSecret);

        if (Options.RequireTimeSkewValidation)
        {
            var serverTimestamp = TimeProvider.GetUtcNow().ToUnixTimeMilliseconds() + Options.TimeOffsetMilliseconds;
            if (!RequestTimestampValidator.IsWithinSkew(authParams.Timestamp, serverTimestamp, Options.TimeSkew))
            {
                ServerLogMessages.StaleTimestamp(Logger, HmacDefaults.AuthenticationScheme, authParams.AppId, authParams.Timestamp, serverTimestamp / 1000, Options.TimeSkew);
                return HandleFailureAuthenticateResult("Stale timestamp.");
            }
        }

        // {appId}\n{timestamp}\n{nonce}\n{method}\n{resource}\n{host}\n{port}\n{payloadHash}
        var resource = $"{Request.PathBase.ToUriComponent()}{Request.Path.ToUriComponent()}{Request.QueryString.ToUriComponent()}";

        var host = Options.HostResolver.Resolve(Request);
        var hmacData = $"{authParams.AppId}\n{authParams.Timestamp}\n{authParams.Nonce}\n{Request.Method}\n{resource}\n{host.Host}\n{host.Port!.Value}\n{authParams.PayloadHash}";
        var signature = crypto.CalculateMac(hmacData);
        if (!FixedTimeComparer.Equals(authParams.Signature, signature))
        {
            ServerLogMessages.BadMac(Logger, HmacDefaults.AuthenticationScheme, authParams.AppId, Request.Path);
            return HandleFailureAuthenticateResult("Bad mac.");
        }

        if (!String.IsNullOrWhiteSpace(authParams.PayloadHash))
        {
            Context.Request.EnableBuffering();
            using var reader = new StreamReader(Request.Body, encoding: Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
            var payload = await reader.ReadToEndAsync();
            try
            {
                var payloadHash = crypto.CalculateHash(payload);
                if (!FixedTimeComparer.Equals(authParams.PayloadHash, payloadHash))
                {
                    ServerLogMessages.BadPayloadHash(Logger, HmacDefaults.AuthenticationScheme, authParams.AppId, Request.Path);
                    return HandleFailureAuthenticateResult("Bad payload hash.");
                }
            }
            finally
            {
                Request.Body.Position = 0;
            }
        }

        var identity = new ClaimsIdentity(ClaimsIssuer);
        //var identity = new ClaimsIdentity(ClaimsIssuer, ClaimTypes.Name, ClaimTypes.Role);
        var ticket = await CreateTicketAsync(identity, new AuthenticationProperties(), credential);

        return AuthenticateResult.Success(ticket);
    }

    /// <inheritdoc />
    /// <summary>
    /// Handles the challenge response for unauthorized requests
    /// </summary>
    /// <param name="properties">The authentication properties</param>
    /// <returns>A task that represents the asynchronous challenge operation</returns>
    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        if (Options.EnableChallenge && Context.Items.TryGetValue(AuthenticationFailureResult.WwwAuthenticateItemKey, out var wwwAuthenticate))
        {
            Response.Headers["WWW-Authenticate"] = (string)wwwAuthenticate!;
        }
        await base.HandleChallengeAsync(properties);
    }

    /// <summary>
    /// Creates an <see cref="AuthenticationTicket"/> from the specified <paramref name="credential"/>
    /// </summary>
    /// <param name="identity">The claims identity</param>
    /// <param name="properties">The authentication properties</param>
    /// <param name="credential">The HMAC credential</param>
    /// <returns>The authentication ticket</returns>
    protected virtual async Task<AuthenticationTicket> CreateTicketAsync(ClaimsIdentity identity, AuthenticationProperties properties, HmacCredential credential)
    {
        var claims = new[] { new Claim(ClaimTypes.Name, credential.AppId), new Claim(ClaimTypes.NameIdentifier, credential.AppId) };
        identity.AddClaims(claims);
        var context = new HmacCreatingTicketContext(new ClaimsPrincipal(identity), properties, Context, Scheme, Options);
        await Events.CreatingTicket(context);
        return new AuthenticationTicket(context.Principal!, context.Properties, Scheme.Name);
    }

    /// <summary>
    /// Handles authentication failure by creating an appropriate failure result
    /// </summary>
    /// <param name="failureMessage">The failure message describing the authentication failure</param>
    /// <returns>An authentication failure result</returns>
    protected virtual AuthenticateResult HandleFailureAuthenticateResult(string failureMessage)
    {
        return AuthenticationFailureResult.Create(Context, Options.EnableChallenge, HmacDefaults.AuthenticationScheme, failureMessage);
    }
}