using System.Diagnostics;
using HardwareIdentityLab;
using Xunit;

public class TestClientProcessTests
{
    [Fact]
    public async Task SeparateProcessMatchesAnIndependentlySuppliedProfile()
    {
        var expected = Profiles.Generate("Process");
        var pipe = Pipe();
        var path = TempProfile();
        try
        {
            Profiles.Save(path, expected);
            using var endpoint = SyntheticProfileEndpoint.Start(new FixedSource(expected), _ => { }, pipe);
            var result = await Launch("verify", "--expected", path, "--repeat", "2", "--pipe", pipe);
            Assert.Equal(0, result.Code);
            Assert.Equal(8, result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Count(line => line.StartsWith("PASS ", StringComparison.Ordinal)));
            Assert.Contains("PASS DeviceId request 1", result.Output, StringComparison.Ordinal);
            Assert.Contains("PASS BoardId request 2", result.Output, StringComparison.Ordinal);
            Assert.Contains("PASS DiskId request 2", result.Output, StringComparison.Ordinal);
            Assert.Contains("PASS Profile request 2", result.Output, StringComparison.Ordinal);
            Assert.Contains("OVERALL PASS", result.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("FAIL", result.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("ERROR", result.Output, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task SeparateProcessFailsWhenTheExpectedProfileDiffers()
    {
        var served = Profiles.Generate("Served");
        var expected = Profiles.Generate("Expected");
        var pipe = Pipe();
        var path = TempProfile();
        try
        {
            Profiles.Save(path, expected);
            using var endpoint = SyntheticProfileEndpoint.Start(new FixedSource(served), _ => { }, pipe);
            var result = await Launch("verify", "--expected", path, "--repeat", "1", "--pipe", pipe);
            Assert.Equal(1, result.Code);
            Assert.Contains("FAIL DeviceId request 1", result.Output, StringComparison.Ordinal);
            Assert.Contains("OVERALL FAIL", result.Output, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task SeparateProcessReportsConnectionValidationAndMissingProfileErrors()
    {
        var expected = Profiles.Generate("Expected");
        var path = TempProfile();
        var invalid = TempProfile();
        try
        {
            Profiles.Save(path, expected);
            File.WriteAllText(invalid, "{not json");
            var missingPipe = Pipe();
            var disconnected = await Launch("verify", "--expected", path, "--repeat", "1", "--pipe", missingPipe);
            Assert.Equal(2, disconnected.Code);
            Assert.Contains("ERROR Could not connect to the test client endpoint.", disconnected.Output, StringComparison.Ordinal);

            var usage = await Launch();
            Assert.Equal(2, usage.Code);
            Assert.Contains("ERROR Use: HardwareIdentityLab.TestClient verify --expected <profile.json> [--repeat <count>] [--pipe <name>]", usage.Output, StringComparison.Ordinal);

            var badFile = await Launch("verify", "--expected", invalid, "--pipe", Pipe());
            Assert.Equal(2, badFile.Code);
            Assert.Contains("ERROR Expected profile could not be validated.", badFile.Output, StringComparison.Ordinal);

            var pipe = Pipe();
            using var endpoint = SyntheticProfileEndpoint.Start(new FixedSource(null), _ => { }, pipe);
            var noProfile = await Launch("verify", "--expected", path, "--repeat", "1", "--pipe", pipe);
            Assert.Equal(2, noProfile.Code);
            Assert.Contains("ERROR No synthetic profile is selected.", noProfile.Output, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(path);
            File.Delete(invalid);
        }
    }

    private static async Task<(int Code, string Output)> Launch(params string[] args)
    {
        var exe = Path.Combine(AppContext.BaseDirectory, "HardwareIdentityLab.TestClient.exe");
        Assert.True(File.Exists(exe));
        var start = new ProcessStartInfo(exe)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start);
        Assert.NotNull(process);
        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();
        var wait = process.WaitForExitAsync();
        var finished = await Task.WhenAny(wait, Task.Delay(TimeSpan.FromSeconds(15)));
        Assert.Same(wait, finished);
        await wait;
        return (process.ExitCode, await outputTask + await errorTask);
    }

    private static string Pipe() => "hil" + Guid.NewGuid().ToString("N");

    private static string TempProfile() => Path.Combine(Path.GetTempPath(), "hil-client-" + Guid.NewGuid().ToString("N") + ".json");

    private sealed class FixedSource(Identity? profile) : ISyntheticProfileSource
    {
        public Identity? CurrentProfile => profile;
    }
}
