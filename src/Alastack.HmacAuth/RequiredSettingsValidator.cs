namespace Alastack.HmacAuth;

/// <summary>
/// Validates that required settings are not null or whitespace and joins all failures into a single message.
/// </summary>
internal static class RequiredSettingsValidator
{
    public static ConfigValidationResult Validate(params (string Name, string? Value)[] settings)
    {
        var failures = new List<string>();
        foreach (var (name, value) in settings)
        {
            if (String.IsNullOrWhiteSpace(value))
            {
                failures.Add($"{name} must not be null or whitespace.");
            }
        }
        return failures.Count == 0
            ? ConfigValidationResult.Success
            : ConfigValidationResult.Fail(String.Join(Environment.NewLine, failures));
    }
}
