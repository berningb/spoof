using System.Management;

namespace HardwareIdentityLab;

public sealed class SystemWmiQuery : IWmiQuery
{
    public IReadOnlyList<string?> Read(string query, string field, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var values = new List<string?>();
        using var search = new ManagementObjectSearcher(query);
        // ManagementObjectSearcher.Get does not accept a cancellation token. The call runs to completion.
        using var results = search.Get();
        cancellationToken.ThrowIfCancellationRequested();
        foreach (ManagementObject item in results)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using (item)
            {
                values.Add(item[field]?.ToString());
            }
        }
        return values;
    }

    public IReadOnlyList<IReadOnlyDictionary<string, string?>> ReadRows(string query, IReadOnlyList<string> fields, CancellationToken cancellationToken = default)
    {
        if (query is null) throw new ArgumentNullException(nameof(query));
        if (fields is null) throw new ArgumentNullException(nameof(fields));
        cancellationToken.ThrowIfCancellationRequested();
        var rows = new List<IReadOnlyDictionary<string, string?>>();
        using var search = new ManagementObjectSearcher(query);
        // ManagementObjectSearcher.Get does not accept a cancellation token. The call runs to completion.
        using var results = search.Get();
        cancellationToken.ThrowIfCancellationRequested();
        foreach (ManagementObject item in results)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using (item)
            {
                var row = new Dictionary<string, string?>(StringComparer.Ordinal);
                foreach (var field in fields)
                {
                    cancellationToken.ThrowIfCancellationRequested();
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
