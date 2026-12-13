namespace Alastack.HmacAuth.AspNetCore;

/// <summary>
/// Validates the client timestamp of an authenticated request without overflowing on hostile input.
/// </summary>
internal static class RequestTimestampValidator
{
    // 9999-12-31T23:59:59Z; keeps timestampSeconds * 1000 within the Int64 range.
    private const long MaxTimestampSeconds = 253402300799;

    /// <summary>
    /// Determines whether the client timestamp is a sane Unix seconds value within the allowed clock skew.
    /// </summary>
    public static bool IsWithinSkew(long timestampSeconds, long serverTimestampMilliseconds, long skewSeconds)
    {
        return timestampSeconds is >= 0 and <= MaxTimestampSeconds
            && Math.Abs(serverTimestampMilliseconds - timestampSeconds * 1000) <= skewSeconds * 1000;
    }
}
