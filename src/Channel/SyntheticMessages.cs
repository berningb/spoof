using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HardwareIdentityLab;

public interface ISyntheticProfileSource
{
    Identity? CurrentProfile { get; }
}

public static class SyntheticFields
{
    public const string DeviceId = "DeviceId";
    public const string BoardId = "BoardId";
    public const string DiskId = "DiskId";
    public const string Profile = "Profile";
    public const string Unknown = "Unknown";

    public static readonly string[] All = [DeviceId, BoardId, DiskId, Profile];
}

public static class SyntheticStatus
{
    public const string Success = "Success";
    public const string Rejected = "Rejected";
    public const string NoProfile = "NoProfile";
    public const string Transport = "Transport";
}

public sealed record SyntheticResponse(
    string RequestId,
    string Field,
    string Status,
    string? Value,
    Identity? Profile,
    string? Error,
    int Version = SyntheticMessages.ProtocolVersion);

public sealed record SyntheticRequestRecord(
    string Timestamp,
    string RequestId,
    string Field,
    string Response,
    string Status,
    string Duration);

public static class SyntheticMessages
{
    public const int ProtocolVersion = 1;
    public const int MaxMessageBytes = 8192;
    public const int MaxDiscardBytes = 8192;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly string[] RequestNames = ["Version", "RequestId", "Field"];
    private static readonly string[] ResponseNames = ["Version", "RequestId", "Field", "Status", "Value", "Profile", "Error"];
    private static readonly string[] ProfileNames = ["Label", "DeviceId", "BoardId", "DiskId", "Synthetic"];

    public static string CreateRequest(string requestId, string field) =>
        JsonSerializer.Serialize(new WireRequest { Version = ProtocolVersion, RequestId = requestId, Field = field }, Options);

    public static string Serialize(SyntheticResponse response) => JsonSerializer.Serialize(response, Options);

    public static SyntheticResponse Deserialize(string line)
    {
        if (!TryParseResponse(line, out var response))
            throw new SyntheticPipeException(SyntheticPipeFailure.Protocol);
        return response;
    }

    public static bool AllowsOnlySyntheticProperties(string json) => TryParseResponse(json, out _);

    public static SyntheticResponse Accept(string? line, Identity? profile, bool profileReadFailed)
    {
        if (!TryRead(line, out var requestId, out var field, out var error))
            return new SyntheticResponse(requestId, field, SyntheticStatus.Rejected, null, null, error);

        if (profileReadFailed)
            return new SyntheticResponse(requestId, field, SyntheticStatus.Rejected, null, null, "Request was rejected.");

        if (!Profiles.Valid(profile))
            return new SyntheticResponse(requestId, field, SyntheticStatus.NoProfile, null, null, "No synthetic profile is selected.");

        return field switch
        {
            SyntheticFields.DeviceId => new SyntheticResponse(requestId, field, SyntheticStatus.Success, profile!.DeviceId, null, null),
            SyntheticFields.BoardId => new SyntheticResponse(requestId, field, SyntheticStatus.Success, profile!.BoardId, null, null),
            SyntheticFields.DiskId => new SyntheticResponse(requestId, field, SyntheticStatus.Success, profile!.DiskId, null, null),
            _ => new SyntheticResponse(requestId, field, SyntheticStatus.Success, null, profile, null)
        };
    }

    public static SyntheticRequestRecord Record(SyntheticResponse response, TimeSpan elapsed) =>
        CreateRecord(response.RequestId, response.Field, ResponseText(response), response.Status, elapsed);

    public static SyntheticRequestRecord TransportRecord(SyntheticResponse response, TimeSpan elapsed) =>
        CreateRecord(response.RequestId, response.Field, "The response could not be written.", SyntheticStatus.Transport, elapsed);

    private static string ResponseText(SyntheticResponse response) =>
        response.Status == SyntheticStatus.Success
            ? response.Field == SyntheticFields.Profile ? Describe(response.Profile) : response.Value ?? ""
            : response.Error ?? "Request was rejected.";

    private static SyntheticRequestRecord CreateRecord(string requestId, string field, string text, string status, TimeSpan elapsed)
    {
        var milliseconds = elapsed.TotalMilliseconds;
        if (milliseconds < 0) milliseconds = 0;
        return new SyntheticRequestRecord(
            DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture),
            requestId,
            field,
            text,
            status,
            milliseconds.ToString("0.0", CultureInfo.InvariantCulture) + " ms");
    }

    private static string Describe(Identity? profile) =>
        profile is null ? "" : $"{profile.Label}: {profile.DeviceId} / {profile.BoardId} / {profile.DiskId}";

    private static bool TryRead(string? line, out string requestId, out string field, out string error)
    {
        requestId = "(invalid)";
        field = SyntheticFields.Unknown;
        error = "Request is malformed.";
        if (string.IsNullOrWhiteSpace(line) || System.Text.Encoding.UTF8.GetByteCount(line) > MaxMessageBytes)
            return false;
        if (!TryObject(line, RequestNames, out var root))
            return false;

        if (!root.TryGetProperty("Version", out var version) || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var versionNumber) || versionNumber != ProtocolVersion)
            return false;

        var id = root.TryGetProperty("RequestId", out var idProperty) && idProperty.ValueKind == JsonValueKind.String ? idProperty.GetString() ?? "" : "";
        var requested = root.TryGetProperty("Field", out var fieldProperty) && fieldProperty.ValueKind == JsonValueKind.String ? fieldProperty.GetString() ?? "" : "";
        if (!IsRequestId(id))
        {
            requestId = "(rejected)";
            field = SyntheticFields.All.Contains(requested, StringComparer.Ordinal) ? requested : SyntheticFields.Unknown;
            error = "Request was rejected.";
            return false;
        }

        if (!SyntheticFields.All.Contains(requested, StringComparer.Ordinal))
        {
            requestId = id;
            error = "Unknown request field.";
            return false;
        }

        requestId = id;
        field = requested;
        error = "";
        return true;
    }

    private static bool TryParseResponse(string line, out SyntheticResponse response)
    {
        response = new SyntheticResponse("(invalid)", SyntheticFields.Unknown, SyntheticStatus.Rejected, null, null, "Request is malformed.");
        if (string.IsNullOrWhiteSpace(line) || !TryObject(line, ResponseNames, out var root))
            return false;
        if (!root.TryGetProperty("Version", out var version) || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var versionNumber) || versionNumber != ProtocolVersion)
            return false;
        if (!root.TryGetProperty("RequestId", out var idProperty) || idProperty.ValueKind != JsonValueKind.String)
            return false;
        if (!root.TryGetProperty("Field", out var fieldProperty) || fieldProperty.ValueKind != JsonValueKind.String)
            return false;
        if (!root.TryGetProperty("Status", out var statusProperty) || statusProperty.ValueKind != JsonValueKind.String)
            return false;

        var requestId = idProperty.GetString() ?? "";
        var field = fieldProperty.GetString() ?? "";
        var status = statusProperty.GetString() ?? "";
        if (!IsResponseId(requestId))
            return false;

        string? value = null;
        if (root.TryGetProperty("Value", out var valueProperty))
        {
            if (valueProperty.ValueKind != JsonValueKind.String) return false;
            value = valueProperty.GetString();
        }

        string? error = null;
        if (root.TryGetProperty("Error", out var errorProperty))
        {
            if (errorProperty.ValueKind != JsonValueKind.String) return false;
            error = errorProperty.GetString();
        }

        Identity? profile = null;
        if (root.TryGetProperty("Profile", out var profileProperty))
        {
            if (profileProperty.ValueKind != JsonValueKind.Object || !TryProfile(profileProperty, out profile))
                return false;
        }

        if (!StatusIsConsistent(status, field, value, profile, error))
            return false;

        response = new SyntheticResponse(requestId, field, status, value, profile, error, ProtocolVersion);
        return true;
    }

    private static bool StatusIsConsistent(string status, string field, string? value, Identity? profile, string? error)
    {
        var knownField = SyntheticFields.All.Contains(field, StringComparer.Ordinal);
        if (status == SyntheticStatus.Success)
        {
            if (!knownField || error is not null) return false;
            if (field == SyntheticFields.Profile)
                return value is null && profile is not null && Profiles.Valid(profile);
            return profile is null && !string.IsNullOrEmpty(value);
        }

        if (value is not null || profile is not null || string.IsNullOrEmpty(error))
            return false;
        if (field != SyntheticFields.Unknown && !knownField)
            return false;
        if (status == SyntheticStatus.NoProfile)
            return error == "No synthetic profile is selected.";
        return status == SyntheticStatus.Rejected;
    }

    private static bool TryProfile(JsonElement profileProperty, out Identity? profile)
    {
        profile = null;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in profileProperty.EnumerateObject())
        {
            if (!seen.Add(property.Name) || !ProfileNames.Contains(property.Name, StringComparer.Ordinal))
                return false;
        }

        if (seen.Count != ProfileNames.Length)
            return false;
        var label = profileProperty.GetProperty("Label");
        var device = profileProperty.GetProperty("DeviceId");
        var board = profileProperty.GetProperty("BoardId");
        var disk = profileProperty.GetProperty("DiskId");
        var synthetic = profileProperty.GetProperty("Synthetic");
        if (label.ValueKind != JsonValueKind.String || device.ValueKind != JsonValueKind.String || board.ValueKind != JsonValueKind.String || disk.ValueKind != JsonValueKind.String || synthetic.ValueKind is not JsonValueKind.True and not JsonValueKind.False)
            return false;
        profile = new Identity(label.GetString() ?? "", device.GetString() ?? "", board.GetString() ?? "", disk.GetString() ?? "", synthetic.GetBoolean());
        return true;
    }

    private static bool TryObject(string line, string[] allowed, out JsonElement root)
    {
        root = default;
        try
        {
            using var document = JsonDocument.Parse(line);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return false;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (!seen.Add(property.Name) || !allowed.Contains(property.Name, StringComparer.Ordinal))
                    return false;
            }

            root = document.RootElement.Clone();
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool IsRequestId(string value) => IsToken(value);

    private static bool IsResponseId(string value) => value is "(invalid)" or "(rejected)" || IsToken(value);

    private static bool IsToken(string value)
    {
        if (value.Length is < 1 or > 64) return false;
        foreach (var character in value)
        {
            if (character is not ((>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-'))
                return false;
        }

        return true;
    }

    private sealed class WireRequest
    {
        public int Version { get; set; }
        public string? RequestId { get; set; }
        public string? Field { get; set; }
    }
}
