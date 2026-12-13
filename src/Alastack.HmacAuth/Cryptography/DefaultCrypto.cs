using System.Security.Cryptography;
using System.Text;

namespace Alastack.HmacAuth;

/// <summary>
/// The default implementation of <see cref="ICrypto"/>.
/// </summary>
public class DefaultCrypto : ICrypto
{
    private readonly string _hmacAlgorithmName;
    private readonly string _hashAlgorithmName;
    private readonly byte[] _key;

    /// <summary>
    /// Initializes a new instance of <see cref="DefaultCrypto"/>.
    /// </summary>
    /// <param name="hmacAlgorithmName">The HMAC(Hash-based Message Authentication Code) algorithm name.</param>
    /// <param name="hashAlgorithmName">The hash algorithm name.</param>
    /// <param name="key">The key to use in the HMAC calculation.</param>
    public DefaultCrypto(string hmacAlgorithmName, string hashAlgorithmName, byte[] key)
    {
        _hmacAlgorithmName = hmacAlgorithmName.ToUpperInvariant();
        _hashAlgorithmName = hashAlgorithmName.ToUpperInvariant();
        _key = key;
    }

    /// <inheritdoc />
    public byte[] CalculateHash(byte[] buffer)
    {
        return _hashAlgorithmName switch
        {
            "MD5" => MD5.HashData(buffer),
            "SHA1" => SHA1.HashData(buffer),
            "SHA256" => SHA256.HashData(buffer),
            "SHA384" => SHA384.HashData(buffer),
            "SHA512" => SHA512.HashData(buffer),
            _ => throw new ArgumentException($"Unsupported algorithm: {_hashAlgorithmName}")
        };
    }

    /// <inheritdoc />
    public string CalculateHash(string input)
    {
        var buffer = Encoding.UTF8.GetBytes(input);
        return Convert.ToBase64String(CalculateHash(buffer));
    }

    /// <inheritdoc />
    public string CalculateMac(string input)
    {
        var buffer = Encoding.UTF8.GetBytes(input);
        return Convert.ToBase64String(CalculateMac(buffer));
    }

    /// <inheritdoc />
    public byte[] CalculateMac(byte[] buffer)
    {
        return _hmacAlgorithmName switch
        {
            "HMACMD5" => HMACMD5.HashData(_key, buffer),
            "HMACSHA1" => HMACSHA1.HashData(_key, buffer),
            "HMACSHA256" => HMACSHA256.HashData(_key, buffer),
            "HMACSHA384" => HMACSHA384.HashData(_key, buffer),
            "HMACSHA512" => HMACSHA512.HashData(_key, buffer),
            _ => throw new ArgumentException($"Unsupported HMAC algorithm: {_hmacAlgorithmName}")
        };
    }
}