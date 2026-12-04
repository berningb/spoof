namespace HardwareIdentityLab;

public sealed record PhysicalDisk(string Model, string Size, string InterfaceType, string Serial);

public sealed record HardwareSnapshot(string Label, string DeviceId, string BoardId, IReadOnlyList<PhysicalDisk> Disks);

public interface IHardwareInventory
{
    HardwareSnapshot Read();
}
