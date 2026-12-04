using System.IO.Pipes;

namespace HardwareIdentityLab;

public sealed class SyntheticProfileEndpoint : IDisposable
{
    public const string PipeName = "HardwareIdentityLab.Synthetic";
    public static readonly TimeSpan DefaultIoTimeout = TimeSpan.FromSeconds(5);
    private const int MaxInstances = 8;
    private const int MaxActiveServes = 7;

    private readonly ISyntheticProfileSource source;
    private readonly Action<SyntheticRequestRecord> onRequest;
    private readonly Action? onStopped;
    private readonly string pipeName;
    private readonly TimeSpan ioTimeout;
    private readonly CancellationTokenSource lifetime = new();
    private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<NamedPipeServerStream> active = [];
    private readonly List<Task> activeServes = [];
    private readonly Task loop;
    private readonly object gate = new();
    private int stopRequested;
    private int lifetimeReleased;

    private SyntheticProfileEndpoint(ISyntheticProfileSource source, Action<SyntheticRequestRecord> onRequest, Action? onStopped, string pipeName, TimeSpan ioTimeout)
    {
        this.source = source ?? throw new ArgumentNullException(nameof(source));
        this.onRequest = onRequest ?? throw new ArgumentNullException(nameof(onRequest));
        this.onStopped = onStopped;
        this.pipeName = pipeName;
        this.ioTimeout = ioTimeout;
        loop = Task.Run(AcceptLoop);
    }

    public static SyntheticProfileEndpoint Start(ISyntheticProfileSource source, Action<SyntheticRequestRecord> onRequest, string? pipeName = null, Action? onStopped = null, TimeSpan? ioTimeout = null)
    {
        var name = pipeName ?? PipeName;
        if (!SyntheticPipeClient.IsSafePipeName(name))
            throw new InvalidOperationException("Test client endpoint could not be started.");

        var endpoint = new SyntheticProfileEndpoint(source, onRequest, onStopped, name, ioTimeout ?? DefaultIoTimeout);
        try
        {
            if (!endpoint.ready.Task.Wait(TimeSpan.FromSeconds(3)))
                throw new InvalidOperationException("Test client endpoint could not be started.");
            return endpoint;
        }
        catch
        {
            endpoint.Dispose();
            throw new InvalidOperationException("Test client endpoint could not be started.");
        }
    }

    public void Dispose()
    {
        SignalStop();
        try
        {
            loop.Wait(TimeSpan.FromSeconds(2));
        }
        catch (Exception)
        {
        }

        WaitForServes();
        ReleaseLifetime();
    }

    public bool IsListening => Volatile.Read(ref stopRequested) == 0;

    internal int ActiveServeCount
    {
        get
        {
            lock (gate)
            {
                activeServes.RemoveAll(task => task.IsCompleted);
                return activeServes.Count;
            }
        }
    }

    public void InterruptListenerForTests()
    {
        if (Volatile.Read(ref stopRequested) != 0) return;
        DropPipes();
    }

    private void SignalStop()
    {
        if (Interlocked.Exchange(ref stopRequested, 1) != 0) return;
        try
        {
            lifetime.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        DropPipes();
    }

    private void WaitForServes()
    {
        Task[] pending;
        lock (gate)
        {
            activeServes.RemoveAll(task => task.IsCompleted);
            pending = activeServes.ToArray();
        }

        try
        {
            Task.WaitAll(pending, TimeSpan.FromSeconds(2));
        }
        catch (Exception)
        {
        }
    }

    private void ReleaseLifetime()
    {
        if (Interlocked.Exchange(ref lifetimeReleased, 1) != 0) return;
        try
        {
            lifetime.Dispose();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private async Task AcceptLoop()
    {
        var first = true;
        try
        {
            while (Volatile.Read(ref stopRequested) == 0 && !lifetime.IsCancellationRequested)
            {
                if (ActiveServeCount >= MaxActiveServes)
                {
                    try
                    {
                        await Task.Delay(20, lifetime.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }

                    continue;
                }

                NamedPipeServerStream server;
                try
                {
                    server = await CreateServerAsync(first);
                }
                catch (Exception) when (!first)
                {
                    try
                    {
                        await Task.Delay(50, lifetime.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }

                    continue;
                }
                catch (Exception)
                {
                    ready.TrySetException(new InvalidOperationException("Test client endpoint could not be started."));
                    return;
                }

                first = false;
                Track(server);
                ready.TrySetResult();
                try
                {
                    await server.WaitForConnectionAsync(lifetime.Token);
                }
                catch (Exception)
                {
                    Untrack(server);
                    server.Dispose();
                    return;
                }

                if (Volatile.Read(ref stopRequested) != 0 || lifetime.IsCancellationRequested)
                {
                    Untrack(server);
                    server.Dispose();
                    return;
                }

                var serve = Task.Run(() => Serve(server));
                TrackServe(serve);
            }
        }
        finally
        {
            if (Volatile.Read(ref stopRequested) == 0)
            {
                SignalStop();
                try
                {
                    onStopped?.Invoke();
                }
                catch (Exception)
                {
                }

                WaitForServes();
                ReleaseLifetime();
            }
        }
    }

    private async Task<NamedPipeServerStream> CreateServerAsync(bool first)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            try
            {
                var options = PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly;
                if (first) options |= PipeOptions.FirstPipeInstance;
                return new NamedPipeServerStream(pipeName, PipeDirection.InOut, MaxInstances, PipeTransmissionMode.Byte, options, 4096, 4096);
            }
            catch (IOException) when (first && attempt < 19 && Volatile.Read(ref stopRequested) == 0)
            {
                await Task.Delay(50, lifetime.Token);
            }
        }

        throw new IOException("Test client endpoint could not be started.");
    }

    private async Task Serve(NamedPipeServerStream server)
    {
        try
        {
            while (Volatile.Read(ref stopRequested) == 0 && !lifetime.IsCancellationRequested && server.IsConnected)
            {
                SyntheticPipeClient.PipeRead read;
                try
                {
                    using var readTimeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
                    readTimeout.CancelAfter(ioTimeout);
                    read = await SyntheticPipeClient.ReadLineAsync(server, readTimeout.Token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                if (read.Closed || read.Abandoned || read.InvalidEncoding)
                    return;

                var started = System.Diagnostics.Stopwatch.GetTimestamp();
                var line = read.Overflow ? new string('x', SyntheticMessages.MaxMessageBytes + 1) : read.Text;
                var profileReadFailed = false;
                Identity? profile = null;
                try
                {
                    profile = source.CurrentProfile;
                }
                catch (Exception)
                {
                    profileReadFailed = true;
                }

                var response = SyntheticMessages.Accept(line, profile, profileReadFailed);
                var written = false;
                try
                {
                    using var writeTimeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
                    writeTimeout.CancelAfter(ioTimeout);
                    var payload = System.Text.Encoding.UTF8.GetBytes(SyntheticMessages.Serialize(response) + "\n");
                    await server.WriteAsync(payload, writeTimeout.Token);
                    await server.FlushAsync(writeTimeout.Token);
                    written = true;
                }
                catch (Exception)
                {
                }

                var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(started);

                try
                {
                    onRequest(written ? SyntheticMessages.Record(response, elapsed) : SyntheticMessages.TransportRecord(response, elapsed));
                }
                catch (Exception)
                {
                }

                if (!written) return;
            }
        }
        catch (Exception)
        {
        }
        finally
        {
            Untrack(server);
            server.Dispose();
        }
    }

    private void Track(NamedPipeServerStream server)
    {
        lock (gate) active.Add(server);
    }

    private void Untrack(NamedPipeServerStream server)
    {
        lock (gate) active.Remove(server);
    }

    private void TrackServe(Task serve)
    {
        lock (gate)
        {
            activeServes.RemoveAll(task => task.IsCompleted);
            if (activeServes.Count >= MaxActiveServes)
                activeServes.RemoveAll(task => task.IsCompleted);
            activeServes.Add(serve);
            while (activeServes.Count > MaxActiveServes)
            {
                var completed = activeServes.FindIndex(task => task.IsCompleted);
                if (completed >= 0) activeServes.RemoveAt(completed);
                else break;
            }
        }

        _ = serve.ContinueWith(completed =>
        {
            lock (gate) activeServes.Remove(completed);
        }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
    }

    private void DropPipes()
    {
        NamedPipeServerStream[] pipes;
        lock (gate) pipes = active.ToArray();
        foreach (var pipe in pipes)
        {
            try
            {
                pipe.Dispose();
            }
            catch (Exception)
            {
            }
        }
    }
}
