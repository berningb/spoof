using System.Globalization;
using HardwareIdentityLab;

namespace HardwareIdentityLab.TestClientApp;

public static class ClientMarker
{
    public static readonly string Location = typeof(ClientMarker).Assembly.Location;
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

                    var pass = Matches(expected, response);
                    Console.WriteLine($"{(pass ? "PASS" : "FAIL")} {field} request {round}");
                    if (!pass) failed = true;
                }
            }

            Console.WriteLine(failed ? "OVERALL FAIL" : "OVERALL PASS");
            return failed ? 1 : 0;
        }
    }

    private static bool Matches(Identity expected, SyntheticResponse response) => response.Field switch
    {
        SyntheticFields.DeviceId => response.Value == expected.DeviceId && response.Profile is null,
        SyntheticFields.BoardId => response.Value == expected.BoardId && response.Profile is null,
        SyntheticFields.DiskId => response.Value == expected.DiskId && response.Profile is null,
        SyntheticFields.Profile => response.Profile == expected && response.Value is null,
        _ => false
    };

    private static void Usage() =>
        Console.WriteLine("ERROR Use: HardwareIdentityLab.TestClient verify --expected <profile.json> [--repeat <count>] [--pipe <name>]");
}
