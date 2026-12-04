namespace HardwareIdentityLab;

public interface IWmiQuery
{
    IReadOnlyList<string?> Read(string query, string field);

    IReadOnlyList<IReadOnlyDictionary<string, string?>> ReadRows(string query, IReadOnlyList<string> fields);
}
