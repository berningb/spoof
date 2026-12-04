namespace HardwareIdentityLab;

public interface IWmiQuery
{
    IReadOnlyList<string?> Read(string query, string field, CancellationToken cancellationToken = default);

    IReadOnlyList<IReadOnlyDictionary<string, string?>> ReadRows(string query, IReadOnlyList<string> fields, CancellationToken cancellationToken = default);
}
