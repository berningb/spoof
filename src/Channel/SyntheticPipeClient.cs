using System.IO.Pipes;
using System.Text;

namespace HardwareIdentityLab;

public enum SyntheticPipeFailure
{
    Connect,
    Closed,
    Protocol
}

public sealed class SyntheticPipeException : Exception
{
    public SyntheticPipeException(SyntheticPipeFailure failure)
        : base(failure switch
        {
            SyntheticPipeFailure.Connect => "Could not connect to the test client endpoint.",
            SyntheticPipeFailure.Protocol => "The response was inconsistent.",
            _ => "The test client endpoint closed."
        })
    {
        Failure = failure;
    }

    public SyntheticPipeFailure Failure { get; }
}

public static class SyntheticPipeClient
{
    public const string LocalServerName = ".";

    public static bool IsSafePipeName(string? pipeName)
    {
        if (string.IsNullOrWhiteSpace(pipeName) || pipeName.Length > 128) return false;
        foreach (var character in pipeName)
        {
            if (character is not ((>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_' or '.'))
                return false;
        }

        return true;
    }

    public static async Task<Stream> ConnectAsync(string pipeName, TimeSpan timeout, CancellationToken cancellationToken)
    {
        if (!IsSafePipeName(pipeName)) throw new SyntheticPipeException(SyntheticPipeFailure.Connect);
        var pipe = new NamedPipeClientStream(LocalServerName, pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        try
        {
            await pipe.ConnectAsync(timeoutSource.Token);
            return pipe;
        }
        catch (Exception)
        {
            await pipe.DisposeAsync();
            throw new SyntheticPipeException(SyntheticPipeFailure.Connect);
        }
    }

    public static async Task<SyntheticResponse> ExchangeAsync(Stream stream, string requestId, string field, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        try
        {
            var line = await ExchangeRawAsync(stream, SyntheticMessages.CreateRequest(requestId, field), timeoutSource.Token);
            return SyntheticMessages.Deserialize(line);
        }
        catch (SyntheticPipeException)
        {
            throw;
        }
        catch (Exception)
        {
            throw new SyntheticPipeException(SyntheticPipeFailure.Closed);
        }
    }

    public static async Task<string> ExchangeRawAsync(Stream stream, string line, CancellationToken cancellationToken)
    {
        var payload = Encoding.UTF8.GetBytes(line + "\n");
        await stream.WriteAsync(payload, cancellationToken);
        await stream.FlushAsync(cancellationToken);
        var response = await ReadLineAsync(stream, cancellationToken);
        if (response.Closed || response.Overflow || response.Abandoned || response.InvalidEncoding)
            throw new SyntheticPipeException(response.InvalidEncoding ? SyntheticPipeFailure.Protocol : SyntheticPipeFailure.Closed);
        return response.Text;
    }

    public static async Task<SyntheticResponse> RequestAsync(string pipeName, string requestId, string field, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        await using var stream = await ConnectAsync(pipeName, timeout, cancellationToken);
        return await ExchangeAsync(stream, requestId, field, timeout, cancellationToken);
    }

    internal readonly record struct PipeRead(string Text, bool Overflow, bool Closed, bool InvalidEncoding, bool Abandoned);

    internal static async Task<PipeRead> ReadLineAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var one = new byte[1];
        var overflow = false;
        var discarded = 0;
        while (true)
        {
            var read = await stream.ReadAsync(one.AsMemory(0, 1), cancellationToken);
            if (read == 0)
                return new PipeRead("", overflow, true, false, false);
            if (one[0] == (byte)'\n')
            {
                if (overflow) return new PipeRead("", true, false, false, false);
                if (!TryDecode(buffer.ToArray(), out var text))
                    return new PipeRead("", false, false, true, false);
                return new PipeRead(text, false, false, false, false);
            }

            if (overflow)
            {
                discarded++;
                if (discarded > SyntheticMessages.MaxDiscardBytes)
                    return new PipeRead("", true, false, false, true);
                continue;
            }

            if (buffer.Length >= SyntheticMessages.MaxMessageBytes)
            {
                overflow = true;
                buffer.SetLength(0);
                discarded = 1;
                if (discarded > SyntheticMessages.MaxDiscardBytes)
                    return new PipeRead("", true, false, false, true);
                continue;
            }

            buffer.WriteByte(one[0]);
        }
    }

    private static bool TryDecode(byte[] bytes, out string text)
    {
        text = "";
        try
        {
            text = Encoding.GetEncoding("utf-8", EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback).GetString(bytes);
            if (text.EndsWith('\r')) text = text[..^1];
            return true;
        }
        catch (DecoderFallbackException)
        {
            text = "";
            return false;
        }
    }
}
