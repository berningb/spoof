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

    public IReadOnlyList<IReadOnlyDictionary<string, string?>> ReadRows(string query, IReadOnlyList<string> fields)
    {
        if (query is null) throw new ArgumentNullException(nameof(query));
        if (fields is null) throw new ArgumentNullException(nameof(fields));
        var rows = new List<IReadOnlyDictionary<string, string?>>();
        using var search = new ManagementObjectSearcher(query);
        using var results = search.Get();
        foreach (ManagementObject item in results)
        {
            using (item)
            {
                var row = new Dictionary<string, string?>(StringComparer.Ordinal);
                foreach (var field in fields)
                {
                    row[field] = ReadProperty(item, field);
                }
                rows.Add(row);
            }
        }
        return rows;
    }

    private static string? ReadProperty(ManagementObject item, string field)
    {
        try
        {
            return item[field]?.ToString();
        }
        catch (ManagementException)
        {
            return null;
        }
    }
}
