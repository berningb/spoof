using System.Management;

namespace HardwareIdentityLab;

public sealed class WindowsInventory : IHardwareInventory
{
    private static readonly string[] DiskFields = ["Model", "Size", "InterfaceType", "SerialNumber"];

    private readonly IWmiQuery queries;

    public WindowsInventory() : this(new SystemWmiQuery()) { }

    public WindowsInventory(IWmiQuery queries) => this.queries = queries ?? throw new ArgumentNullException(nameof(queries));

    public HardwareSnapshot Read()
    {
        var (disks, enumeration) = ReadDisks();
        return new HardwareSnapshot(
            "Local inventory",
            ReadField("SELECT UUID FROM Win32_ComputerSystemProduct", "UUID"),
            ReadField("SELECT SerialNumber FROM Win32_BaseBoard", "SerialNumber"),
            disks,
            enumeration);
    }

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

    private (IReadOnlyList<PhysicalDisk> Disks, DiskEnumerationResult Enumeration) ReadDisks()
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
            return (disks, DiskEnumerationResult.Succeeded);
        }
        catch (ManagementException)
        {
            return ([], DiskEnumerationResult.Unavailable);
        }
        catch (UnauthorizedAccessException)
        {
            return ([], DiskEnumerationResult.Unavailable);
        }
    }

    private static string? Value(IReadOnlyDictionary<string, string?> row, string field) =>
        row.TryGetValue(field, out var value) ? value : null;

    private static string Normalize(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? "Unavailable" : trimmed;
    }

}
