using System.Globalization;
using System.Text.Json;

namespace HardwareIdentityLab;

public sealed record PresentedDisk(string PositionLabel, string Model, string Capacity, string Interface, string Serial);

public sealed record PresentedInventory(
    string DeviceId,
    string BoardId,
    DiskEnumerationResult DiskEnumeration,
    string DiskStatus,
    IReadOnlyList<PresentedDisk> Disks);

public static class InventoryPresentation
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static PresentedInventory Present(HardwareSnapshot snapshot)
    {
        if (snapshot is null) throw new ArgumentNullException(nameof(snapshot));
        if (snapshot.Disks is null) throw new ArgumentNullException(nameof(snapshot));
        var source = snapshot.DiskEnumeration == DiskEnumerationResult.Succeeded
            ? snapshot.Disks
            : Array.Empty<PhysicalDisk>();
        var disks = new PresentedDisk[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            var disk = source[index];
            disks[index] = new PresentedDisk(
                "Physical disk " + (index + 1),
                disk.Model,
                FormatCapacity(disk.Size),
                disk.InterfaceType,
                IdentityPresentation.Mask(disk.Serial));
        }

        return new PresentedInventory(
            IdentityPresentation.Mask(snapshot.DeviceId),
            IdentityPresentation.Mask(snapshot.BoardId),
            snapshot.DiskEnumeration,
            DiskStatusText(snapshot.DiskEnumeration, disks.Length),
            disks);
    }

    public static string Format(HardwareSnapshot snapshot)
    {
        var presented = Present(snapshot);
        var display = new SnapshotDisplay(
            "Local inventory",
            presented.DeviceId,
            presented.BoardId,
            false,
            presented.DiskStatus,
            presented.Disks.Select(disk => new DiskDisplay(disk.Model, disk.Capacity, disk.Interface, disk.Serial)).ToArray());
        return JsonSerializer.Serialize(display, Options);
    }

    public static string DiskStatusText(DiskEnumerationResult result, int count) => result switch
    {
        DiskEnumerationResult.Unavailable => "Disk enumeration unavailable.",
        DiskEnumerationResult.Succeeded when count == 0 => "No physical disks were found.",
        DiskEnumerationResult.Succeeded when count == 1 => "1 physical disk enumerated.",
        _ => count + " physical disks enumerated."
    };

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

    private sealed record SnapshotDisplay(
        string Label,
        string DeviceId,
        string BoardId,
        bool Synthetic,
        string DiskStatus,
        IReadOnlyList<DiskDisplay> Disks);
}
