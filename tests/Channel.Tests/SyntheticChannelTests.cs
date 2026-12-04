using HardwareIdentityLab;
using Xunit;

public class SyntheticChannelTests
{
    [Fact]
    public void ValidatedProfileReturnsOnlyTheRequestedSyntheticField()
    {
        var profile = Profiles.Generate("Fields");
        foreach (var field in SyntheticFields.All)
        {
            var response = SyntheticMessages.Accept(SyntheticMessages.CreateRequest("field-" + field, field), profile, false);
            var json = SyntheticMessages.Serialize(response);
            Assert.Equal(SyntheticStatus.Success, response.Status);
            Assert.True(SyntheticMessages.AllowsOnlySyntheticProperties(json));
            Assert.DoesNotContain("Serial", json, StringComparison.Ordinal);
            if (field == SyntheticFields.Profile)
            {
                Assert.Equal(profile, response.Profile);
                Assert.Null(response.Value);
            }
            else
            {
                Assert.Null(response.Profile);
                Assert.Equal(FieldValue(profile, field), response.Value);
            }
        }
    }

    [Fact]
    public void RepeatedRequestsStayOnTheSameSyntheticValues()
    {
        var profile = Profiles.Generate("Repeat");
        var first = SyntheticMessages.Accept(SyntheticMessages.CreateRequest("rep-1", SyntheticFields.DiskId), profile, false);
        var second = SyntheticMessages.Accept(SyntheticMessages.CreateRequest("rep-2", SyntheticFields.DiskId), profile, false);
        Assert.Equal(first.Value, second.Value);
        Assert.Equal(profile.DiskId, second.Value);
    }

    [Fact]
    public void MissingOrInvalidProfileDoesNotDiscloseInventory()
    {
        var request = SyntheticMessages.CreateRequest("missing-1", SyntheticFields.DeviceId);
        var missing = SyntheticMessages.Accept(request, null, false);
        Assert.Equal(SyntheticStatus.NoProfile, missing.Status);
        Assert.Equal("No synthetic profile is selected.", missing.Error);
        Assert.Null(missing.Value);
        Assert.Null(missing.Profile);

        var invalid = new Identity("raw", "fixture-hardware-serial", "fixture-board-serial", "fixture-disk-serial", false);
        var rejected = SyntheticMessages.Accept(request, invalid, false);
        var json = SyntheticMessages.Serialize(rejected);
        Assert.Equal(SyntheticStatus.NoProfile, rejected.Status);
        Assert.Null(rejected.Value);
        Assert.Null(rejected.Profile);
        Assert.DoesNotContain("fixture-hardware-serial", json, StringComparison.Ordinal);
        Assert.DoesNotContain("fixture-board-serial", json, StringComparison.Ordinal);
        Assert.DoesNotContain("fixture-disk-serial", json, StringComparison.Ordinal);
    }

    [Fact]
    public void MalformedUnknownAndSmuggledFieldsAreRejectedWithoutEcho()
    {
        var profile = Profiles.Generate("Reject");
        var malformed = SyntheticMessages.Accept("not-json", profile, false);
        Assert.Equal("(invalid)", malformed.RequestId);
        Assert.Equal("Request is malformed.", malformed.Error);

        var unknown = SyntheticMessages.Accept("{\"Version\":1,\"RequestId\":\"known-1\",\"Field\":\"Serial\"}", profile, false);
        Assert.Equal("known-1", unknown.RequestId);
        Assert.Equal(SyntheticFields.Unknown, unknown.Field);
        Assert.Equal("Unknown request field.", unknown.Error);

        var evilId = new string('Z', 80);
        var badId = SyntheticMessages.Accept($"{{\"Version\":1,\"RequestId\":\"{evilId}\",\"Field\":\"DeviceId\"}}", profile, false);
        Assert.Equal("(rejected)", badId.RequestId);
        Assert.DoesNotContain(evilId, SyntheticMessages.Serialize(badId), StringComparison.Ordinal);

        var smuggled = SyntheticMessages.Accept("{\"Version\":1,\"RequestId\":\"known-2\",\"Field\":\"DeviceId\",\"Serial\":\"fixture-should-not-echo\"}", profile, false);
        var json = SyntheticMessages.Serialize(smuggled);
        Assert.Equal(SyntheticStatus.Rejected, smuggled.Status);
        Assert.Null(smuggled.Value);
        Assert.DoesNotContain("fixture-should-not-echo", json, StringComparison.Ordinal);
        Assert.True(SyntheticMessages.AllowsOnlySyntheticProperties(json));

        var failedRead = SyntheticMessages.Accept(SyntheticMessages.CreateRequest("known-3", SyntheticFields.Profile), profile, true);
        Assert.Equal(SyntheticStatus.Rejected, failedRead.Status);
        Assert.Equal("Request was rejected.", failedRead.Error);
        Assert.Null(failedRead.Profile);
        Assert.DoesNotContain(profile.DeviceId, SyntheticMessages.Serialize(failedRead), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PipeRoundTripRejectsAnOversizedPayloadAndKeepsTheProfile()
    {
        var profile = Profiles.Generate("Pipe");
        var pipe = Pipe();
        using var endpoint = SyntheticProfileEndpoint.Start(new FixedSource(profile), _ => { }, pipe);
        await using var stream = await SyntheticPipeClient.ConnectAsync(pipe, TimeSpan.FromSeconds(3), CancellationToken.None);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var oversized = await SyntheticPipeClient.ExchangeRawAsync(stream, new string('A', SyntheticMessages.MaxMessageBytes + 32), timeout.Token);
        var rejected = SyntheticMessages.Deserialize(oversized);
        Assert.Equal(SyntheticStatus.Rejected, rejected.Status);
        Assert.Equal("Request is malformed.", rejected.Error);
        Assert.DoesNotContain("AAA", oversized, StringComparison.Ordinal);

        var second = await SyntheticPipeClient.ExchangeAsync(stream, "pipe-2", SyntheticFields.BoardId, TimeSpan.FromSeconds(5), CancellationToken.None);
        Assert.Equal(profile.BoardId, second.Value);
    }

    [Fact]
    public async Task ConcurrentRequestsReturnTheSameSyntheticProfile()
    {
        var profile = Profiles.Generate("Concurrent");
        var source = new DelayingSource(profile);
        var pipe = Pipe();
        using var endpoint = SyntheticProfileEndpoint.Start(source, _ => { }, pipe);
        var firstTask = SyntheticPipeClient.RequestAsync(pipe, "con-1", SyntheticFields.DeviceId, TimeSpan.FromSeconds(5));
        var secondTask = SyntheticPipeClient.RequestAsync(pipe, "con-2", SyntheticFields.BoardId, TimeSpan.FromSeconds(5));
        var first = await firstTask;
        var second = await secondTask;
        Assert.True(source.Peak >= 2);
        Assert.Equal(profile.DeviceId, first.Value);
        Assert.Equal(profile.BoardId, second.Value);
    }

    [Fact]
    public async Task ProfileSwapChangesTheNextResponseAndShutdownClosesThePipe()
    {
        var first = Profiles.Generate("One");
        var second = Profiles.Generate("Two");
        var source = new MutableSource { CurrentProfile = first };
        var pipe = Pipe();
        var endpoint = SyntheticProfileEndpoint.Start(source, _ => { }, pipe);
        var before = await SyntheticPipeClient.RequestAsync(pipe, "swap-1", SyntheticFields.DeviceId, TimeSpan.FromSeconds(5));
        source.CurrentProfile = second;
        var after = await SyntheticPipeClient.RequestAsync(pipe, "swap-2", SyntheticFields.DeviceId, TimeSpan.FromSeconds(5));
        Assert.Equal(first.DeviceId, before.Value);
        Assert.Equal(second.DeviceId, after.Value);

        endpoint.Dispose();
        var closed = await Assert.ThrowsAsync<SyntheticPipeException>(() =>
            SyntheticPipeClient.RequestAsync(pipe, "swap-3", SyntheticFields.DeviceId, TimeSpan.FromSeconds(3)));
        Assert.True(closed.Failure is SyntheticPipeFailure.Connect or SyntheticPipeFailure.Closed);
    }

    [Fact]
    public void ASecondEndpointCannotTakeTheSamePipe()
    {
        var pipe = Pipe();
        using var first = SyntheticProfileEndpoint.Start(new FixedSource(null), _ => { }, pipe);
        var error = Assert.Throws<InvalidOperationException>(() => SyntheticProfileEndpoint.Start(new FixedSource(null), _ => { }, pipe));
        Assert.Equal("Test client endpoint could not be started.", error.Message);
    }

    [Fact]
    public void ChannelDoesNotReferenceInventoryOrASocketListener()
    {
        var root = RepositoryRoot();
        var project = File.ReadAllText(Path.Combine(root, "src", "Channel", "Channel.csproj"));
        Assert.DoesNotContain("Inventory.csproj", project, StringComparison.OrdinalIgnoreCase);
        foreach (var directory in new[] { Path.Combine(root, "src", "Channel"), Path.Combine(root, "src", "TestClient") })
        {
            foreach (var file in Directory.EnumerateFiles(directory, "*.cs"))
            {
                var source = File.ReadAllText(file);
                Assert.DoesNotContain("TcpListener", source, StringComparison.Ordinal);
                Assert.DoesNotContain("HttpListener", source, StringComparison.Ordinal);
            }
        }

        Assert.Equal(".", SyntheticPipeClient.LocalServerName);
    }

    private static string FieldValue(Identity profile, string field) => field switch
    {
        SyntheticFields.DeviceId => profile.DeviceId,
        SyntheticFields.BoardId => profile.BoardId,
        SyntheticFields.DiskId => profile.DiskId,
        _ => ""
    };

    private static string Pipe() => "hil" + Guid.NewGuid().ToString("N");

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "HardwareIdentityLab.sln"))) return directory.FullName;
            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("HardwareIdentityLab.sln");
    }

    private sealed class FixedSource(Identity? profile) : ISyntheticProfileSource
    {
        public Identity? CurrentProfile => profile;
    }

    private sealed class MutableSource : ISyntheticProfileSource
    {
        public Identity? CurrentProfile { get; set; }
    }

    private sealed class DelayingSource(Identity profile) : ISyntheticProfileSource
    {
        private int inside;
        private int peak;

        public int Peak => Volatile.Read(ref peak);

        public Identity? CurrentProfile
        {
            get
            {
                var now = Interlocked.Increment(ref inside);
                int seen;
                do
                {
                    seen = Volatile.Read(ref peak);
                }
                while (now > seen && Interlocked.CompareExchange(ref peak, now, seen) != seen);

                Thread.Sleep(200);
                Interlocked.Decrement(ref inside);
                return profile;
            }
        }
    }
}
