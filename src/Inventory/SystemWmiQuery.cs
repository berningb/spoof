using System.Management;

namespace HardwareIdentityLab;

public sealed class SystemWmiQuery : IWmiQuery
{
    public IReadOnlyList<string?> Read(string query, string field)
    {
        var values = new List<string?>();
        using var search = new ManagementObjectSearcher(query);
        using var results = search.Get();
        foreach (ManagementObject item in results)
        {
            using (item)
            {
                values.Add(item[field]?.ToString());
            }
        }
        return values;
    }
}
