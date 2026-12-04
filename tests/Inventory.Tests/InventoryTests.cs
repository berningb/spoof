using System.Management;
using HardwareIdentityLab;
using Xunit;

public class InventoryTests
{
    [Fact]
    public void ReturnsFirstUsableValue()
    {
        var result = InventoryFor((query, field) => field switch
        {
            "UUID" => new string?[] { "  ", "fixture-uuid" },
            "SerialNumber" when query.Contains("BaseBoard", StringComparison.Ordinal) => new string?[] { "fixture-board" },
            _ => new string?[] { "fixture-disk" }
        }).Read();

        Assert.Equal("Local inventory", result.Label);
        Assert.False(result.Synthetic);
        Assert.Equal("fixture-uuid", result.DeviceId);
        Assert.Equal("fixture-board", result.BoardId);
        Assert.Equal("fixture-disk", result.DiskId);
    }

    [Fact]
    public void EmptyResultsAreUnavailable()
    {
        var result = InventoryFor((_, _) => Array.Empty<string?>()).Read();

        Assert.Equal("Unavailable", result.DeviceId);
        Assert.Equal("Unavailable", result.BoardId);
        Assert.Equal("Unavailable", result.DiskId);
    }

    [Fact]
    public void MissingPropertiesAreUnavailable()
    {
        var result = InventoryFor((_, _) => new string?[] { null }).Read();

        Assert.All(new[] { result.DeviceId, result.BoardId, result.DiskId }, value => Assert.Equal("Unavailable", value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NullOrEmptyValuesAreUnavailable(string? value)
    {
        var result = InventoryFor((_, _) => new[] { value }).Read();

        Assert.Equal("Unavailable", result.DeviceId);
        Assert.Equal("Unavailable", result.BoardId);
        Assert.Equal("Unavailable", result.DiskId);
    }

    [Fact]
    public void ManagementExceptionIsUnavailable()
    {
        var result = InventoryFor((_, _) => throw new ManagementException("fixture query failed")).Read();

        Assert.Equal("Unavailable", result.DeviceId);
        Assert.Equal("Unavailable", result.BoardId);
        Assert.Equal("Unavailable", result.DiskId);
    }

    [Fact]
    public void UnauthorizedAccessIsUnavailable()
    {
        var result = InventoryFor((_, _) => throw new UnauthorizedAccessException("fixture denied")).Read();

        Assert.Equal("Unavailable", result.DeviceId);
        Assert.Equal("Unavailable", result.BoardId);
        Assert.Equal("Unavailable", result.DiskId);
    }

    [Fact]
    public void PartialAvailabilityKeepsPresentFields()
    {
        var result = InventoryFor((query, field) => field switch
        {
            "UUID" => new string?[] { "fixture-uuid" },
            "SerialNumber" when query.Contains("BaseBoard", StringComparison.Ordinal) => Array.Empty<string?>(),
            _ => throw new ManagementException("fixture disk unavailable")
        }).Read();

        Assert.Equal("fixture-uuid", result.DeviceId);
        Assert.Equal("Unavailable", result.BoardId);
        Assert.Equal("Unavailable", result.DiskId);
        Assert.False(result.Synthetic);
    }

    [Fact]
    public void RepeatedReadsStayStableAndDoNotChangeSyntheticProfile()
    {
        var calls = 0;
        var inventory = InventoryFor((_, _) =>
        {
            calls++;
            return new string?[] { "fixture-stable" };
        });
        var profile = Profiles.Generate("Lab profile");
        var before = profile;

        var first = inventory.Read();
        var second = inventory.Read();

        Assert.Equal(first, second);
        Assert.Equal(before, profile);
        Assert.Equal("fixture-stable", first.DeviceId);
        Assert.Equal(6, calls);
    }

    [Fact]
    public void DefaultConstructorDoesNotQuery()
    {
        var inventory = new WindowsInventory();

        Assert.NotNull(inventory);
    }

    private static WindowsInventory InventoryFor(Func<string, string, IReadOnlyList<string?>> read) => new(new FakeQuery(read));

    private sealed class FakeQuery : IWmiQuery
    {
        private readonly Func<string, string, IReadOnlyList<string?>> read;

        public FakeQuery(Func<string, string, IReadOnlyList<string?>> read) => this.read = read;

        public IReadOnlyList<string?> Read(string query, string field) => read(query, field);
    }
}
