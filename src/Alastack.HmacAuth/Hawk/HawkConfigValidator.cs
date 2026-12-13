namespace Alastack.HmacAuth;

/// <summary>
/// Class used to validate <see cref="HawkSettings" /> instance.
/// </summary>
public class HawkConfigValidator : IConfigValidator<HawkSettings>
{
    /// <inheritdoc />
    public ConfigValidationResult Validate(HawkSettings options)
    {
        return RequiredSettingsValidator.Validate(
            (nameof(options.AuthId), options.AuthId),
            (nameof(options.AuthKey), options.AuthKey),
            (nameof(options.MacAlgorithm), options.MacAlgorithm),
            (nameof(options.HashAlgorithm), options.HashAlgorithm));
    }
}
