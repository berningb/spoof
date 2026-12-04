using System.IO.Pipes;
using System.Text;
using HardwareIdentityLab;
using Xunit;

public class EndpointReliabilityTests
{
    [Fact]
    public async Task RepeatedConnectionsReleaseTheirServeTasks()
    {
        var profile = Profiles.Generate("Connections");
        var pipe = Pipe();
        using var endpoint = SyntheticProfileEndpoint.Start(new FixedSource(profile), _ => { }, pipe, null, TimeSpan.FromSeconds(2));
        for (var round = 0; round < 4; round++)
        {
            var response = await SyntheticPipeClient.RequestAsync(pipe, "conn-" + round, SyntheticFields.DeviceId, TimeSpan.FromSeconds(3));
            Assert.Equal(profile.DeviceId, response.Value);
            await WaitUntil(() => endpoint.ActiveServeCount == 0);
        }

        Assert.Equal(0, endpoint.ActiveServeCount);
    }

    [Fact]
    public async Task AnIdleClientReleasesItsPipe()
    {
        var profile = Profiles.Generate("Idle");
        var pipe = Pipe();
        var callbacks = 0;
        using var endpoint = SyntheticProfileEndpoint.Start(new FixedSource(profile), _ => Interlocked.Increment(ref callbacks), pipe, null, TimeSpan.FromMilliseconds(200));
        await using var idle = await SyntheticPipeClient.ConnectAsync(pipe, TimeSpan.FromSeconds(3), CancellationToken.None);
        await WaitUntil(() => endpoint.ActiveServeCount == 0);
        Assert.Equal(0, callbacks);
        var response = await SyntheticPipeClient.RequestAsync(pipe, "idle-2", SyntheticFields.BoardId, TimeSpan.FromSeconds(3));
        Assert.Equal(profile.BoardId, response.Value);
    }

    [Fact]
    public async Task AnIncompleteFrameClosesWithoutAResponse()
    {
        var profile = Profiles.Generate("Partial");
        var pipe = Pipe();
        var callbacks = 0;
        using var endpoint = SyntheticProfileEndpoint.Start(new FixedSource(profile), _ => Interlocked.Increment(ref callbacks), pipe, null, TimeSpan.FromSeconds(2));
        await using var stream = await SyntheticPipeClient.ConnectAsync(pipe, TimeSpan.FromSeconds(3), CancellationToken.None);
        await stream.WriteAsync(Encoding.UTF8.GetBytes("{\"Version\":1"));
        await stream.FlushAsync();
        await stream.DisposeAsync();
        await WaitUntil(() => endpoint.ActiveServeCount == 0);
        Assert.Equal(0, callbacks);
        var response = await SyntheticPipeClient.RequestAsync(pipe, "partial-2", SyntheticFields.DiskId, TimeSpan.FromSeconds(3));
        Assert.Equal(profile.DiskId, response.Value);
    }

    [Fact]
    public async Task AnOversizedFrameStopsBeingRead()
    {
        var profile = Profiles.Generate("Large");
        var pipe = Pipe();
        var callbacks = 0;
        using var endpoint = SyntheticProfileEndpoint.Start(new FixedSource(profile), _ => Interlocked.Increment(ref callbacks), pipe, null, TimeSpan.FromSeconds(15));
        await using var stream = await SyntheticPipeClient.ConnectAsync(pipe, TimeSpan.FromSeconds(3), CancellationToken.None);
        var payload = new byte[SyntheticMessages.MaxMessageBytes + SyntheticMessages.MaxDiscardBytes + (64 * 1024)];
        Array.Fill(payload, (byte)'A');
        using var writeTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var started = System.Diagnostics.Stopwatch.StartNew();
        await Assert.ThrowsAnyAsync<Exception>(() => stream.WriteAsync(payload, writeTimeout.Token).AsTask());
        Assert.True(started.Elapsed < TimeSpan.FromSeconds(5));
        await WaitUntil(() => endpoint.ActiveServeCount == 0);
        Assert.Equal(0, callbacks);
        var response = await SyntheticPipeClient.RequestAsync(pipe, "large-2", SyntheticFields.DeviceId, TimeSpan.FromSeconds(3));
        Assert.Equal(profile.DeviceId, response.Value);
    }

    [Fact]
    public async Task InvalidUtf8ClosesWithoutEcho()
    {
        var profile = Profiles.Generate("Utf8");
        var pipe = Pipe();
        var callbacks = 0;
        using var endpoint = SyntheticProfileEndpoint.Start(new FixedSource(profile), _ => Interlocked.Increment(ref callbacks), pipe, null, TimeSpan.FromSeconds(2));
        await using var stream = await SyntheticPipeClient.ConnectAsync(pipe, TimeSpan.FromSeconds(3), CancellationToken.None);
        await stream.WriteAsync(new byte[] { 0xFF, 0xFE, (byte)'\n' });
        await stream.FlushAsync();
        using var readTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        var read = await SyntheticPipeClient.ReadLineAsync(stream, readTimeout.Token);
        Assert.True(read.Closed);
        Assert.Equal("", read.Text);
        await WaitUntil(() => endpoint.ActiveServeCount == 0);
        Assert.Equal(0, callbacks);
    }

    [Fact]
    public async Task AFailedWriteIsNotASuccessfulResponse()
    {
        var profile = Profiles.Generate("Transport");
        var pipe = Pipe();
        var records = new List<SyntheticRequestRecord>();
        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var source = new BlockingSource(profile, hold.Task);
        using var endpoint = SyntheticProfileEndpoint.Start(source, record =>
        {
            lock (records) records.Add(record);
        }, pipe, null, TimeSpan.FromSeconds(3));
        await using var stream = await SyntheticPipeClient.ConnectAsync(pipe, TimeSpan.FromSeconds(3), CancellationToken.None);
        var request = Encoding.UTF8.GetBytes(SyntheticMessages.CreateRequest("transport-1", SyntheticFields.DeviceId) + "\n");
        await stream.WriteAsync(request);
        await stream.FlushAsync();
        await WaitUntil(() => source.Arrivals > 0);
        await stream.DisposeAsync();
        hold.TrySetResult();
        await WaitUntil(() =>
        {
            lock (records) return records.Count == 1;
        });
        SyntheticRequestRecord record;
        lock (records) record = records[0];
        Assert.Equal(SyntheticStatus.Transport, record.Status);
        Assert.Equal("The response could not be written.", record.Response);
        Assert.DoesNotContain(profile.DeviceId, record.Response, StringComparison.Ordinal);
        endpoint.Dispose();
    }

    [Fact]
    public void StrictSchemaRejectsAmbiguousRequestsAndResponses()
    {
        var profile = Profiles.Generate("Schema");
        var missingVersion = SyntheticMessages.Accept("{\"RequestId\":\"known-1\",\"Field\":\"DeviceId\"}", profile, false);
        Assert.Equal("(invalid)", missingVersion.RequestId);
        Assert.Equal(SyntheticStatus.Rejected, missingVersion.Status);

        var wrongCase = SyntheticMessages.Accept("{\"version\":1,\"RequestId\":\"known-1\",\"Field\":\"DeviceId\"}", profile, false);
        Assert.Equal("(invalid)", wrongCase.RequestId);

        var duplicate = SyntheticMessages.Accept("{\"Version\":1,\"Version\":1,\"RequestId\":\"known-1\",\"Field\":\"DeviceId\"}", profile, false);
        Assert.Equal(SyntheticStatus.Rejected, duplicate.Status);
        Assert.Null(duplicate.Value);

        var inconsistent = "{\"Version\":1,\"RequestId\":\"known-1\",\"Field\":\"DeviceId\",\"Status\":\"Success\",\"Value\":\"" + profile.DeviceId + "\",\"Error\":\"nope\"}";
        Assert.False(SyntheticMessages.AllowsOnlySyntheticProperties(inconsistent));
        Assert.Throws<SyntheticPipeException>(() => SyntheticMessages.Deserialize(inconsistent));

        var noProfile = SyntheticMessages.Accept(SyntheticMessages.CreateRequest("known-2", SyntheticFields.DeviceId), null, false);
        Assert.True(SyntheticMessages.AllowsOnlySyntheticProperties(SyntheticMessages.Serialize(noProfile)));
    }

    [Fact]
    public void ProfileFilesStayCompatibleWithoutAProtocolVersion()
    {
        var profile = Profiles.Generate("File");
        var path = Path.Combine(Path.GetTempPath(), "hil-profile-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            Profiles.Save(path, profile);
            var json = File.ReadAllText(path);
            Assert.DoesNotContain("Version", json, StringComparison.Ordinal);
            Assert.Equal(profile, Profiles.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task ConcurrentProfileSnapshotsDoNotMixFields()
    {
        var first = Profiles.Generate("Alpha");
        var second = Profiles.Generate("Beta");
        var source = new AlternatingSource(first, second);
        var pipe = Pipe();
        using var endpoint = SyntheticProfileEndpoint.Start(source, _ => { }, pipe);
        var responses = await Task.WhenAll(Enumerable.Range(0, 12).Select(index =>
            SyntheticPipeClient.RequestAsync(pipe, "mix-" + index, SyntheticFields.Profile, TimeSpan.FromSeconds(5))));
        Assert.All(responses, response =>
        {
            Assert.True(response.Profile == first || response.Profile == second);
            Assert.Null(response.Value);
        });
    }

    private static async Task WaitUntil(Func<bool> ready)
    {
        for (var attempt = 0; attempt < 50 && !ready(); attempt++)
            await Task.Delay(20);
        Assert.True(ready());
    }

    private static string Pipe() => "hil" + Guid.NewGuid().ToString("N");

    private sealed class FixedSource(Identity? profile) : ISyntheticProfileSource
    {
        public Identity? CurrentProfile => profile;
    }

    private sealed class BlockingSource(Identity profile, Task gate) : ISyntheticProfileSource
    {
        private int arrivals;

        public int Arrivals => Volatile.Read(ref arrivals);

        public Identity? CurrentProfile
        {
            get
            {
                Interlocked.Increment(ref arrivals);
                gate.GetAwaiter().GetResult();
                return profile;
            }
        }
    }

    private sealed class AlternatingSource(Identity first, Identity second) : ISyntheticProfileSource
    {
        private int index;

        public Identity? CurrentProfile => Interlocked.Increment(ref index) % 2 == 0 ? first : second;
    }
}
