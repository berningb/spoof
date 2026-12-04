using System.Management;
using HardwareIdentityLab;
using Xunit;

public class InventoryTests
{
    [Fact]
    public void ReturnsFirstUsableMachineValueAndKeepsEachDisk()
    {
        var result = InventoryFor(
            (query, field) => field switch
            {
                "UUID" => new string?[] { "  ", "fixture-uuid" },
                "SerialNumber" when query.Contains("BaseBoard", StringComparison.Ordinal) => new string?[] { "fixture-board" },
                _ => throw new InvalidOperationException("disk properties were read separately")
            },
            (_, _) => new IReadOnlyDictionary<string, string?>[]
            {
                Disk("  ", "model-a", "1024", "SCSI"),
                Disk("fixture-serial-b", "model-b", "2048", "USB")
            }).Read();

        Assert.Equal("Local inventory", result.Label);
        Assert.Equal("fixture-uuid", result.DeviceId);
        Assert.Equal("fixture-board", result.BoardId);
        Assert.Equal(2, result.Disks.Count);
        Assert.Equal("Unavailable", result.Disks[0].Serial);
        Assert.Equal("model-a", result.Disks[0].Model);
        Assert.Equal("fixture-serial-b", result.Disks[1].Serial);
        Assert.Equal("model-b", result.Disks[1].Model);
    }

    [Fact]
    public void ZeroDisksStayEmptyWhileMachineFieldsRemain()
    {
        var result = InventoryFor((_, _) => new string?[] { "fixture-uuid" }, (_, _) => []).Read();

        Assert.Equal("fixture-uuid", result.DeviceId);
        Assert.Equal("fixture-uuid", result.BoardId);
        Assert.Equal(DiskEnumerationResult.Succeeded, result.DiskEnumeration);
        Assert.Empty(result.Disks);
    }

    [Fact]
    public void EmptyMachineResultsAreUnavailable()
    {
        var result = InventoryFor((_, _) => Array.Empty<string?>(), (_, _) => []).Read();

        Assert.Equal("Unavailable", result.DeviceId);
        Assert.Equal("Unavailable", result.BoardId);
        Assert.Equal(DiskEnumerationResult.Succeeded, result.DiskEnumeration);
        Assert.Empty(result.Disks);
    }

    [Fact]
    public void MissingDiskPropertiesStayOnTheSameDisk()
    {
        var result = InventoryFor(
            (_, _) => new string?[] { "fixture-uuid" },
            (_, fields) =>
            {
                Assert.Equal(new[] { "Model", "Size", "InterfaceType", "SerialNumber" }, fields);
                return new IReadOnlyDictionary<string, string?>[]
                {
                    new Dictionary<string, string?> { ["Model"] = "model-a", ["Size"] = "1024" }
                };
            }).Read();

        var disk = Assert.Single(result.Disks);
        Assert.Equal("model-a", disk.Model);
        Assert.Equal("1024", disk.Size);
        Assert.Equal("Unavailable", disk.InterfaceType);
        Assert.Equal("Unavailable", disk.Serial);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NullOrEmptyValuesAreUnavailable(string? value)
    {
        var result = InventoryFor(
            (_, _) => new[] { value },
            (_, _) => new IReadOnlyDictionary<string, string?>[] { Disk(value, value, value, value) }).Read();

        Assert.Equal("Unavailable", result.DeviceId);
        Assert.Equal("Unavailable", result.BoardId);
        var disk = Assert.Single(result.Disks);
        Assert.Equal("Unavailable", disk.Model);
        Assert.Equal("Unavailable", disk.Size);
        Assert.Equal("Unavailable", disk.InterfaceType);
        Assert.Equal("Unavailable", disk.Serial);
    }

    [Fact]
    public void ManagementExceptionIsUnavailable()
    {
        var result = InventoryFor(
            (_, _) => throw new ManagementException("fixture query failed"),
            (_, _) => throw new ManagementException("fixture disk query failed")).Read();

        Assert.Equal("Unavailable", result.DeviceId);
        Assert.Equal("Unavailable", result.BoardId);
        Assert.Equal(DiskEnumerationResult.Unavailable, result.DiskEnumeration);
        Assert.Empty(result.Disks);
    }

    [Fact]
    public void UnauthorizedAccessIsUnavailable()
    {
        var result = InventoryFor(
            (_, _) => throw new UnauthorizedAccessException("fixture denied"),
            (_, _) => throw new UnauthorizedAccessException("fixture disk denied")).Read();

        Assert.Equal("Unavailable", result.DeviceId);
        Assert.Equal("Unavailable", result.BoardId);
        Assert.Equal(DiskEnumerationResult.Unavailable, result.DiskEnumeration);
        Assert.Empty(result.Disks);
    }

    [Fact]
    public void PartialAvailabilityKeepsPresentFields()
    {
        string? diskQuery = null;
        var result = InventoryFor(
            (query, field) => field switch
            {
                "UUID" => new string?[] { "fixture-uuid" },
                "SerialNumber" when query.Contains("BaseBoard", StringComparison.Ordinal) => Array.Empty<string?>(),
                _ => throw new InvalidOperationException("disk properties were read separately")
            },
            (query, _) =>
            {
                diskQuery = query;
                throw new ManagementException("fixture disk unavailable");
            }).Read();

        Assert.Equal("fixture-uuid", result.DeviceId);
        Assert.Equal("Unavailable", result.BoardId);
        Assert.Equal(DiskEnumerationResult.Unavailable, result.DiskEnumeration);
        Assert.Empty(result.Disks);
        Assert.Contains("Win32_DiskDrive", diskQuery);
        Assert.Contains("Model", diskQuery);
        Assert.Contains("SerialNumber", diskQuery);
    }

    [Fact]
    public void AssociatesPropertiesFromTheSameDiskRow()
    {
        var result = InventoryFor(
            (query, _) => query.Contains("DiskDrive", StringComparison.Ordinal)
                ? throw new InvalidOperationException("disk properties were read separately")
                : new string?[] { "fixture-uuid" },
            (query, fields) =>
            {
                Assert.Contains("Win32_DiskDrive", query);
                Assert.Equal(new[] { "Model", "Size", "InterfaceType", "SerialNumber" }, fields);
                return new IReadOnlyDictionary<string, string?>[]
                {
                    Disk("serial-a", "model-a", "1000", "SCSI"),
                    Disk("serial-b", "model-b", "2000", "USB")
                };
            }).Read();

        Assert.Equal(new[] { "model-a", "model-b" }, result.Disks.Select(disk => disk.Model).ToArray());
        Assert.Equal(new[] { "serial-a", "serial-b" }, result.Disks.Select(disk => disk.Serial).ToArray());
        Assert.Equal(new[] { "1000", "2000" }, result.Disks.Select(disk => disk.Size).ToArray());
        Assert.Equal(new[] { "SCSI", "USB" }, result.Disks.Select(disk => disk.InterfaceType).ToArray());
    }

    [Fact]
    public void KeepsDuplicateSerialsAsSeparateDisksInRowOrder()
    {
        var result = InventoryFor(
            (_, _) => new string?[] { "fixture-uuid" },
            (_, _) => new IReadOnlyDictionary<string, string?>[]
            {
                Disk("fixture-serial", "model-c", "3000", "IDE"),
                Disk("fixture-serial", "model-a", "1000", "SCSI"),
                Disk("other-serial", "model-b", "2000", "USB")
            }).Read();

        Assert.Equal(3, result.Disks.Count);
        Assert.Equal("model-c", result.Disks[0].Model);
        Assert.Equal("fixture-serial", result.Disks[0].Serial);
        Assert.Equal("model-a", result.Disks[1].Model);
        Assert.Equal("fixture-serial", result.Disks[1].Serial);
        Assert.Equal("model-b", result.Disks[2].Model);
        Assert.Equal("other-serial", result.Disks[2].Serial);
    }

    [Fact]
    public void RepeatedReadsStayStable()
    {
        var fieldCalls = 0;
        var rowCalls = 0;
        var inventory = InventoryFor(
            (_, _) =>
            {
                fieldCalls++;
                return new string?[] { "fixture-stable" };
            },
            (_, _) =>
            {
                rowCalls++;
                return new IReadOnlyDictionary<string, string?>[] { Disk("fixture-stable", "model-stable", "1024", "SCSI") };
            });

        var first = inventory.Read();
        var second = inventory.Read();

        Assert.Equal(first.DeviceId, second.DeviceId);
        Assert.Equal(first.BoardId, second.BoardId);
        Assert.Equal(first.Disks, second.Disks);
        Assert.Equal("fixture-stable", first.DeviceId);
        Assert.Equal("fixture-stable", first.Disks[0].Serial);
        Assert.Equal(4, fieldCalls);
        Assert.Equal(2, rowCalls);
    }

    [Fact]
    public void UnexpectedDiskFailurePropagates()
    {
        var error = Assert.Throws<InvalidOperationException>(() => InventoryFor(
            (_, _) => new string?[] { "fixture-uuid" },
            (_, _) => throw new InvalidOperationException("fixture unexpected")).Read());

        Assert.Equal("fixture unexpected", error.Message);
    }

    [Fact]
    public void DefaultConstructorDoesNotQuery()
    {
        var inventory = new WindowsInventory();

        Assert.NotNull(inventory);
    }

    [Fact]
    public void CancellationBeforeAQueryDoesNotCallWmi()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var query = new CountingQuery();

        Assert.Throws<OperationCanceledException>(() => new WindowsInventory(query).Read(source.Token));

        Assert.Equal(0, query.FieldReads);
        Assert.Equal(0, query.RowReads);
    }

    [Fact]
    public void CancellationBetweenQueriesSkipsTheMachineFields()
    {
        using var source = new CancellationTokenSource();
        var seen = 0;
        var query = new CallbackQuery(
            (_, _, _) => throw new InvalidOperationException("machine field was read after cancellation"),
            (_, _, _) =>
            {
                return new RowList(
                [
                    Disk("fixture-serial-a", "model-a", "1024", "SCSI"),
                    Disk("fixture-serial-b", "model-b", "2048", "USB")
                ], index =>
                {
                    seen++;
                    if (index == 1) source.Cancel();
                });
            });

        Assert.Throws<OperationCanceledException>(() => new WindowsInventory(query).Read(source.Token));

        Assert.Equal(2, seen);
    }

    [Fact]
    public void CancellationDuringRowProcessingStopsBeforeTheNextDisk()
    {
        using var source = new CancellationTokenSource();
        var seen = 0;
        var query = new CallbackQuery(
            (_, _, _) => throw new InvalidOperationException("machine field was read during row cancellation"),
            (_, _, _) => new RowList(
            [
                Disk("fixture-serial-a", "model-a", "1024", "SCSI"),
                Disk("fixture-serial-b", "model-b", "2048", "USB")
            ], _ =>
            {
                seen++;
                source.Cancel();
            }));

        Assert.Throws<OperationCanceledException>(() => new WindowsInventory(query).Read(source.Token));

        Assert.Equal(1, seen);
    }

    [Fact]
    public void CancelledSystemQueryDoesNotStartASearch()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var query = new SystemWmiQuery();

        Assert.Throws<OperationCanceledException>(() => query.Read("SELECT UUID FROM Win32_ComputerSystemProduct", "UUID", source.Token));
        Assert.Throws<OperationCanceledException>(() => query.ReadRows("SELECT Model FROM Win32_DiskDrive", ["Model"], source.Token));
    }

    private static IReadOnlyDictionary<string, string?> Disk(string? serial, string? model, string? size, string? interfaceType) =>
        new Dictionary<string, string?>
        {
            ["Model"] = model,
            ["Size"] = size,
            ["InterfaceType"] = interfaceType,
            ["SerialNumber"] = serial
        };

    private static WindowsInventory InventoryFor(
        Func<string, string, IReadOnlyList<string?>> read,
        Func<string, IReadOnlyList<string>, IReadOnlyList<IReadOnlyDictionary<string, string?>>> rows) =>
        new(new FakeQuery(read, rows));

    private sealed class FakeQuery : IWmiQuery
    {
        private readonly Func<string, string, IReadOnlyList<string?>> read;
        private readonly Func<string, IReadOnlyList<string>, IReadOnlyList<IReadOnlyDictionary<string, string?>>> rows;

        public FakeQuery(
            Func<string, string, IReadOnlyList<string?>> read,
            Func<string, IReadOnlyList<string>, IReadOnlyList<IReadOnlyDictionary<string, string?>>> rows)
        {
            this.read = read;
            this.rows = rows;
        }

        public IReadOnlyList<string?> Read(string query, string field, CancellationToken cancellationToken = default) => read(query, field);

        public IReadOnlyList<IReadOnlyDictionary<string, string?>> ReadRows(string query, IReadOnlyList<string> fields, CancellationToken cancellationToken = default) =>
            rows(query, fields);
    }

    private sealed class CountingQuery : IWmiQuery
    {
        public int FieldReads { get; private set; }
        public int RowReads { get; private set; }

        public IReadOnlyList<string?> Read(string query, string field, CancellationToken cancellationToken = default)
        {
            FieldReads++;
            return [];
        }

        public IReadOnlyList<IReadOnlyDictionary<string, string?>> ReadRows(string query, IReadOnlyList<string> fields, CancellationToken cancellationToken = default)
        {
            RowReads++;
            return [];
        }
    }

    private sealed class CallbackQuery : IWmiQuery
    {
        private readonly Func<string, string, CancellationToken, IReadOnlyList<string?>> read;
        private readonly Func<string, IReadOnlyList<string>, CancellationToken, IReadOnlyList<IReadOnlyDictionary<string, string?>>> rows;

        public CallbackQuery(
            Func<string, string, CancellationToken, IReadOnlyList<string?>> read,
            Func<string, IReadOnlyList<string>, CancellationToken, IReadOnlyList<IReadOnlyDictionary<string, string?>>> rows)
        {
            this.read = read;
            this.rows = rows;
        }

        public IReadOnlyList<string?> Read(string query, string field, CancellationToken cancellationToken = default) =>
            read(query, field, cancellationToken);

        public IReadOnlyList<IReadOnlyDictionary<string, string?>> ReadRows(string query, IReadOnlyList<string> fields, CancellationToken cancellationToken = default) =>
            rows(query, fields, cancellationToken);
    }

    private sealed class RowList : IReadOnlyList<IReadOnlyDictionary<string, string?>>
    {
        private readonly IReadOnlyList<IReadOnlyDictionary<string, string?>> rows;
        private readonly Action<int> onIndex;

        public RowList(IReadOnlyList<IReadOnlyDictionary<string, string?>> rows, Action<int> onIndex)
        {
            this.rows = rows;
            this.onIndex = onIndex;
        }

        public int Count => rows.Count;

        public IReadOnlyDictionary<string, string?> this[int index]
        {
            get
            {
                onIndex(index);
                return rows[index];
            }
        }

        public IEnumerator<IReadOnlyDictionary<string, string?>> GetEnumerator() => rows.GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
