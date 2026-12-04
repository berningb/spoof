using System.Globalization;
using HardwareIdentityLab;

namespace HardwareIdentityLab.TestClientApp;

public static class ClientMarker
{
    public static readonly string Location = typeof(ClientMarker).Assembly.Location;
}

public static class SyntheticVerification
{
    public static bool Matches(Identity expected, string requestId, string requestedField, SyntheticResponse response)
    {
        if (response.Version != SyntheticMessages.ProtocolVersion) return false;
        if (!string.Equals(response.RequestId, requestId, StringComparison.Ordinal)) return false;
        if (!string.Equals(response.Field, requestedField, StringComparison.Ordinal)) return false;
        if (response.Status != SyntheticStatus.Success || response.Error is not null) return false;
        return requestedField switch
        {
            SyntheticFields.DeviceId => response.Profile is null && response.Value == expected.DeviceId,
            SyntheticFields.BoardId => response.Profile is null && response.Value == expected.BoardId,
            SyntheticFields.DiskId => response.Profile is null && response.Value == expected.DiskId,
            SyntheticFields.Profile => response.Value is null && response.Profile == expected,
            _ => false
        };
    }
}

public static class Program
{
    public static int Main(string[] args) => RunAsync(args).GetAwaiter().GetResult();

    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length == 0 || !string.Equals(args[0], "verify", StringComparison.OrdinalIgnoreCase))
        {
            Usage();
            return 2;
        }

        string? expectedPath = null;
        var repeat = 2;
        var pipeName = SyntheticProfileEndpoint.PipeName;
        for (var index = 1; index < args.Length; index++)
        {
            if (index + 1 >= args.Length)
            {
                Usage();
                return 2;
            }

            var name = args[index];
            var value = args[++index];
            if (name == "--expected")
            {
                expectedPath = value;
            }
            else if (name == "--repeat")
            {
                if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out repeat) || repeat is < 1 or > 10)
                {
                    Usage();
                    return 2;
                }
            }
            else if (name == "--pipe")
            {
                if (!SyntheticPipeClient.IsSafePipeName(value))
                {
                    Usage();
                    return 2;
                }

                pipeName = value;
            }
            else
            {
                Usage();
                return 2;
            }
        }

        if (string.IsNullOrWhiteSpace(expectedPath))
        {
            Usage();
            return 2;
        }

        Identity expected;
        try
        {
            expected = Profiles.Load(expectedPath);
        }
        catch (Exception)
        {
            Console.WriteLine("ERROR Expected profile could not be validated.");
            return 2;
        }

        Stream stream;
        try
        {
            stream = await SyntheticPipeClient.ConnectAsync(pipeName, TimeSpan.FromSeconds(3), CancellationToken.None);
        }
        catch (SyntheticPipeException)
        {
            Console.WriteLine("ERROR Could not connect to the test client endpoint.");
            return 2;
        }

        using (stream)
        {
            var failed = false;
            for (var round = 1; round <= repeat; round++)
            {
                foreach (var field in SyntheticFields.All)
                {
                    SyntheticResponse response;
                    try
                    {
                        response = await SyntheticPipeClient.ExchangeAsync(stream, $"verify-{round}-{field}", field, TimeSpan.FromSeconds(5), CancellationToken.None);
                    }
                    catch (SyntheticPipeException ex) when (ex.Failure == SyntheticPipeFailure.Protocol)
                    {
                        Console.WriteLine("ERROR The response was inconsistent.");
                        return 2;
                    }
                    catch (SyntheticPipeException)
                    {
                        Console.WriteLine("ERROR The test client endpoint closed.");
                        return 2;
                    }

                    if (response.Status == SyntheticStatus.NoProfile)
                    {
                        Console.WriteLine("ERROR No synthetic profile is selected.");
                        return 2;
                    }

                    if (response.Status != SyntheticStatus.Success)
                    {
                        Console.WriteLine("ERROR Request was rejected.");
                        return 2;
                    }

                    var requestId = $"verify-{round}-{field}";
                    var pass = SyntheticVerification.Matches(expected, requestId, field, response);
                    Console.WriteLine($"{(pass ? "PASS" : "FAIL")} {field} request {round}");
                    if (!pass) failed = true;
                }
            }

            Console.WriteLine(failed ? "OVERALL FAIL" : "OVERALL PASS");
            return failed ? 1 : 0;
        }
    }

    private static void Usage() =>
        Console.WriteLine("ERROR Use: HardwareIdentityLab.TestClient verify --expected <profile.json> [--repeat <count>] [--pipe <name>]");
}
