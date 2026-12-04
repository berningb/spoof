using System.Management;

namespace HardwareIdentityLab;

public sealed class WindowsInventory : IIdentityProvider
{
    private readonly IWmiQuery queries;

    public WindowsInventory() : this(new SystemWmiQuery()) { }

    public WindowsInventory(IWmiQuery queries) => this.queries = queries ?? throw new ArgumentNullException(nameof(queries));

    public Identity Read() => new(
        "Local inventory",
        ReadField("SELECT UUID FROM Win32_ComputerSystemProduct", "UUID"),
        ReadField("SELECT SerialNumber FROM Win32_BaseBoard", "SerialNumber"),
        ReadField("SELECT SerialNumber FROM Win32_DiskDrive", "SerialNumber"),
        false);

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
}
