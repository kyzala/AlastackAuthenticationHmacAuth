namespace Alastack.HmacAuth;

/// <summary>
/// Provides a constant-time string equality operation to mitigate timing attacks when comparing signatures or MACs.
/// </summary>
public static class FixedTimeComparer
{
    /// <summary>
    /// Determines whether two strings are equal without leaking timing information about the content.
    /// </summary>
    /// <param name="left">The first string to compare.</param>
    /// <param name="right">The second string to compare.</param>
    /// <returns><c>true</c> if both strings are equal; otherwise, <c>false</c>.</returns>
    public static bool Equals(string? left, string? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }
        if (left is null || right is null || left.Length != right.Length)
        {
            return false;
        }
        // Length is public information; the content is compared in constant time without allocating buffers.
        var difference = 0;
        for (var i = 0; i < left.Length; i++)
        {
            difference |= left[i] ^ right[i];
        }
        return difference == 0;
    }
}
