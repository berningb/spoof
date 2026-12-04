using System.Management;

namespace HardwareIdentityLab;

public sealed class WindowsInventory : IHardwareInventory
{
    private static readonly string[] DiskFields = ["Model", "Size", "InterfaceType", "SerialNumber"];

    private readonly IWmiQuery queries;

    public WindowsInventory() : this(new SystemWmiQuery()) { }

    public WindowsInventory(IWmiQuery queries) => this.queries = queries ?? throw new ArgumentNullException(nameof(queries));

    public HardwareSnapshot Read() => new(
        "Local inventory",
        ReadField("SELECT UUID FROM Win32_ComputerSystemProduct", "UUID"),
        ReadField("SELECT SerialNumber FROM Win32_BaseBoard", "SerialNumber"),
        ReadDisks());

    private string ReadField(string query, string field)
    {
        try
        {
            foreach (var value in queries.Read(query, field))
            {
                var trimmed = value?.Trim();
                if (!string.IsNullOrWhiteSpace(trimmed)) return trimmed;
            }
            return "Unavailable";
        }
        catch (ManagementException)
        {
            return "Unavailable";
        }
        catch (UnauthorizedAccessException)
        {
            return "Unavailable";
        }
    }

    private IReadOnlyList<PhysicalDisk> ReadDisks()
    {
        try
        {
            var rows = queries.ReadRows("SELECT Model, Size, InterfaceType, SerialNumber FROM Win32_DiskDrive", DiskFields);
            var disks = new PhysicalDisk[rows.Count];
            for (var index = 0; index < rows.Count; index++)
            {
                var row = rows[index];
                disks[index] = new PhysicalDisk(
                    Normalize(Value(row, "Model")),
                    Normalize(Value(row, "Size")),
                    Normalize(Value(row, "InterfaceType")),
                    Normalize(Value(row, "SerialNumber")));
            }
            return disks;
        }
        catch (ManagementException)
        {
            return [UnavailableDisk()];
        }
        catch (UnauthorizedAccessException)
        {
            return [UnavailableDisk()];
        }
    }

    private static string? Value(IReadOnlyDictionary<string, string?> row, string field) =>
        row.TryGetValue(field, out var value) ? value : null;

    private static string Normalize(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? "Unavailable" : trimmed;
    }

    private static PhysicalDisk UnavailableDisk() => new("Unavailable", "Unavailable", "Unavailable", "Unavailable");
}
