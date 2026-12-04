namespace HardwareIdentityLab;

public interface IWmiQuery
{
    IReadOnlyList<string?> Read(string query, string field);
}
