using System.IO.Pipes;

namespace HardwareIdentityLab;

public sealed class SyntheticProfileEndpoint : IDisposable
{
    public const string PipeName = "HardwareIdentityLab.Synthetic";
    private const int MaxInstances = 8;

    private readonly ISyntheticProfileSource source;
    private readonly Action<SyntheticRequestRecord> onRequest;
    private readonly string pipeName;
    private readonly CancellationTokenSource lifetime = new();
    private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<NamedPipeServerStream> active = [];
    private readonly List<Task> serves = [];
    private readonly Task loop;
    private readonly object gate = new();
    private int disposed;

    private SyntheticProfileEndpoint(ISyntheticProfileSource source, Action<SyntheticRequestRecord> onRequest, string pipeName)
    {
        this.source = source ?? throw new ArgumentNullException(nameof(source));
        this.onRequest = onRequest ?? throw new ArgumentNullException(nameof(onRequest));
        this.pipeName = pipeName;
        loop = Task.Run(AcceptLoop);
    }

    public static SyntheticProfileEndpoint Start(ISyntheticProfileSource source, Action<SyntheticRequestRecord> onRequest, string? pipeName = null)
    {
        var name = pipeName ?? PipeName;
        if (!SyntheticPipeClient.IsSafePipeName(name))
            throw new InvalidOperationException("Test client endpoint could not be started.");

        var endpoint = new SyntheticProfileEndpoint(source, onRequest, name);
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
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        try
        {
            lifetime.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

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

        try
        {
            loop.Wait(TimeSpan.FromSeconds(2));
        }
        catch (Exception)
        {
        }

        Task[] pending;
        lock (gate) pending = serves.ToArray();
        try
        {
            Task.WaitAll(pending, TimeSpan.FromSeconds(2));
        }
        catch (Exception)
        {
        }

        lifetime.Dispose();
    }

    private async Task AcceptLoop()
    {
        var first = true;
        while (!lifetime.IsCancellationRequested)
        {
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

            if (lifetime.IsCancellationRequested)
            {
                Untrack(server);
                server.Dispose();
                return;
            }

            var serve = Task.Run(() => Serve(server));
            lock (gate) serves.Add(serve);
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
            catch (IOException) when (first && attempt < 19)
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
            while (!lifetime.IsCancellationRequested && server.IsConnected)
            {
                var started = System.Diagnostics.Stopwatch.GetTimestamp();
                var read = await SyntheticPipeClient.ReadLineAsync(server, lifetime.Token);
                if (read.Closed) return;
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
                var record = SyntheticMessages.Record(response, System.Diagnostics.Stopwatch.GetElapsedTime(started));
                try
                {
                    onRequest(record);
                }
                catch (Exception)
                {
                }

                var payload = System.Text.Encoding.UTF8.GetBytes(SyntheticMessages.Serialize(response) + "\n");
                await server.WriteAsync(payload, lifetime.Token);
                await server.FlushAsync(lifetime.Token);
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
}
