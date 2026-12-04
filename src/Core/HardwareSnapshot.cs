namespace HardwareIdentityLab;

public enum DiskEnumerationResult
{
    Succeeded,
    Unavailable
}

public sealed record PhysicalDisk(string Model, string Size, string InterfaceType, string Serial);

public sealed record HardwareSnapshot(
    string Label,
    string DeviceId,
    string BoardId,
    IReadOnlyList<PhysicalDisk> Disks,
    DiskEnumerationResult DiskEnumeration);

public interface IHardwareInventory
{
    HardwareSnapshot Read(CancellationToken cancellationToken = default);
}
