using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;

namespace Alastack.HmacAuth.AspNetCore;

/// <summary>
/// Builds the failure result and the matching WWW-Authenticate challenge value.
/// </summary>
internal static class AuthenticationFailureResult
{
    /// <summary>
    /// The <see cref="HttpContext.Items"/> key that carries the challenge value to <c>HandleChallengeAsync</c>.
    /// </summary>
    public const string WwwAuthenticateItemKey = "hawk:www-authenticate";

    public static AuthenticateResult Create(HttpContext context, bool enableChallenge, string scheme, string failureMessage, long? ts = null, string? tsm = null)
    {
        if (enableChallenge)
        {
            context.Items[WwwAuthenticateItemKey] = ts.HasValue
                ? $"{scheme} ts=\"{ts.Value}\", tsm=\"{tsm}\", error=\"{failureMessage}\""
                : $"{scheme} error=\"{failureMessage}\"";
        }
        return AuthenticateResult.Fail(failureMessage);
    }
}
