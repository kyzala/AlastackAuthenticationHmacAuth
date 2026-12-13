namespace Alastack.HmacAuth;

/*
 * Hmac {appId}:{timestamp}:{nonce}:{signature}:{payloadHash}
 */

/// <summary>
/// The Hmac implementation of <see cref="IAuthorizationParameterExtractor"/>.
/// </summary>
public class HmacParameterExtractor : IAuthorizationParameterExtractor
{
    private const string Separators = ": ";

    /// <inheritdoc />
    public IDictionary<string, string> Extract(string authorization)
    {
        var authVal = new Dictionary<string, string>(6, StringComparer.Ordinal);
        var authSpan = authorization.AsSpan();
        Span<Range> ranges = stackalloc Range[8];
        if (authSpan.SplitAny(ranges, Separators.AsSpan(), StringSplitOptions.None) != 6)
        {
            return authVal;
        }
        authVal["scheme"] = authSpan[ranges[0]].ToString();
        authVal["appId"] = authSpan[ranges[1]].ToString();
        authVal["timestamp"] = authSpan[ranges[2]].ToString();
        authVal["nonce"] = authSpan[ranges[3]].ToString();
        authVal["signature"] = authSpan[ranges[4]].ToString();
        authVal["payloadHash"] = authSpan[ranges[5]].ToString();
        return authVal;
    }
}
