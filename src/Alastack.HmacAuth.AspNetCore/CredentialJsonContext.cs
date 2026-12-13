using System.Text.Json.Serialization;

namespace Alastack.HmacAuth.AspNetCore;

/// <summary>
/// The source-generated JSON contracts for the built-in credential types.
/// Keeps the default credential cache usable when the reflection-based serializer is disabled or Native AOT is enabled.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = false,
    IgnoreReadOnlyProperties = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(HmacCredential))]
[JsonSerializable(typeof(HawkCredential))]
internal sealed partial class CredentialJsonContext : JsonSerializerContext
{
}
