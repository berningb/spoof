using System.Globalization;
using System.Text.Json;

namespace HardwareIdentityLab;

public static class InventoryPresentation
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static string Format(HardwareSnapshot snapshot)
    {
        if (snapshot is null) throw new ArgumentNullException(nameof(snapshot));
        if (snapshot.Disks is null) throw new ArgumentNullException(nameof(snapshot));
        var display = new SnapshotDisplay(
            snapshot.Label,
            IdentityPresentation.Mask(snapshot.DeviceId),
            IdentityPresentation.Mask(snapshot.BoardId),
            false,
            snapshot.Disks.Select(disk => new DiskDisplay(
                disk.Model,
                FormatCapacity(disk.Size),
                disk.InterfaceType,
                IdentityPresentation.Mask(disk.Serial))).ToArray());
        return JsonSerializer.Serialize(display, Options);
    }

    public static string FormatCapacity(string value)
    {
        if (value == "Unavailable") return value;
        if (ulong.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var bytes))
        {
            var gibibytes = bytes / 1073741824d;
            return gibibytes.ToString("0.00", CultureInfo.InvariantCulture) + " GiB";
        }
        return value;
    }

    private sealed record DiskDisplay(string Model, string Capacity, string Interface, string Serial);

    private sealed record SnapshotDisplay(string Label, string DeviceId, string BoardId, bool Synthetic, IReadOnlyList<DiskDisplay> Disks);
}
