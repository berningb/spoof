using System.Text.Json;

namespace HardwareIdentityLab;

public static class IdentityPresentation
{
    public const string HiddenValue = "Hidden";
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static string Format(Identity identity)
    {
        var display = identity.Synthetic
            ? identity
            : new Identity(identity.Label, Mask(identity.DeviceId), Mask(identity.BoardId), Mask(identity.DiskId), false);
        return JsonSerializer.Serialize(display, Options);
    }

    public static string Mask(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value == "Unavailable") return "Unavailable";
        if (value.StartsWith("LAB-", StringComparison.Ordinal)) return value;
        return HiddenValue;
    }
}
