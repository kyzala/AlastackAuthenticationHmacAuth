namespace Alastack.HmacAuth;

/// <summary>
/// Class used to validate <see cref="HmacSettings" /> instance.
/// </summary>
public class HmacConfigValidator : IConfigValidator<HmacSettings>
{
    /// <inheritdoc />
    public ConfigValidationResult Validate(HmacSettings options)
    {
        return RequiredSettingsValidator.Validate(
            (nameof(options.AppId), options.AppId),
            (nameof(options.AppSecret), options.AppSecret),
            (nameof(options.HmacAlgorithm), options.HmacAlgorithm),
            (nameof(options.HashAlgorithm), options.HashAlgorithm));
    }
}
