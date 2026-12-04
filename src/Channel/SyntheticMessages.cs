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
}

public sealed record SyntheticResponse(
    string RequestId,
    string Field,
    string Status,
    string? Value,
    Identity? Profile,
    string? Error);

public sealed record SyntheticRequestRecord(
    string Timestamp,
    string RequestId,
    string Field,
    string Response,
    string Status,
    string Duration);

public static class SyntheticMessages
{
    public const int MaxMessageBytes = 8192;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly HashSet<string> ResponseNames = new(StringComparer.Ordinal)
    {
        "RequestId", "Field", "Status", "Value", "Profile", "Error"
    };

    private static readonly HashSet<string> ProfileNames = new(StringComparer.Ordinal)
    {
        "Label", "DeviceId", "BoardId", "DiskId", "Synthetic"
    };

    public static string CreateRequest(string requestId, string field) =>
        JsonSerializer.Serialize(new WireRequest { RequestId = requestId, Field = field }, Options);

    public static string Serialize(SyntheticResponse response) => JsonSerializer.Serialize(response, Options);

    public static SyntheticResponse Deserialize(string line)
    {
        var response = JsonSerializer.Deserialize<SyntheticResponse>(line, Options);
        if (response is null || string.IsNullOrWhiteSpace(response.RequestId) || string.IsNullOrWhiteSpace(response.Status))
            throw new SyntheticPipeException(SyntheticPipeFailure.Closed);
        return response;
    }

    public static bool AllowsOnlySyntheticProperties(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return false;
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (!ResponseNames.Contains(property.Name)) return false;
                if (property.NameEquals("Profile") && property.Value.ValueKind == JsonValueKind.Object)
                {
                    foreach (var child in property.Value.EnumerateObject())
                    {
                        if (!ProfileNames.Contains(child.Name)) return false;
                    }
                }
            }

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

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

    public static SyntheticRequestRecord Record(SyntheticResponse response, TimeSpan elapsed)
    {
        var text = response.Status == SyntheticStatus.Success
            ? response.Field == SyntheticFields.Profile ? Describe(response.Profile) : response.Value ?? ""
            : response.Error ?? "Request was rejected.";
        var milliseconds = elapsed.TotalMilliseconds;
        if (milliseconds < 0) milliseconds = 0;
        return new SyntheticRequestRecord(
            DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture),
            response.RequestId,
            response.Field,
            text,
            response.Status,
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

        WireRequest? wire;
        try
        {
            wire = JsonSerializer.Deserialize<WireRequest>(line, Options);
        }
        catch (JsonException)
        {
            return false;
        }

        if (wire is null) return false;
        var id = wire.RequestId ?? "";
        var requested = wire.Field ?? "";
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

    private static bool IsRequestId(string value)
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
        public string? RequestId { get; set; }
        public string? Field { get; set; }
    }
}
