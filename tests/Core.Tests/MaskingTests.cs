using HardwareIdentityLab;
using Xunit;

public class MaskingTests
{
    [Fact]
    public void MasksRealInventoryValuesWithoutChangingThem()
    {
        var inventory = new Identity("Local inventory", "fixture-device", "fixture-board", "Unavailable", false);

        var text = IdentityPresentation.Format(inventory);

        Assert.Equal("fixture-device", inventory.DeviceId);
        Assert.Equal("fixture-board", inventory.BoardId);
        Assert.DoesNotContain("fixture-device", text);
        Assert.DoesNotContain("fixture-board", text);
        Assert.Contains(IdentityPresentation.HiddenValue, text);
        Assert.Contains("Unavailable", text);
        Assert.Contains("\"Synthetic\": false", text);
    }

    [Fact]
    public void KeepsSyntheticLabIdentifiersVisible()
    {
        var profile = Profiles.Generate("Lab profile");

        var text = IdentityPresentation.Format(profile);

        Assert.Contains(profile.DeviceId, text);
        Assert.Contains(profile.BoardId, text);
        Assert.Contains(profile.DiskId, text);
        Assert.Contains("\"Synthetic\": true", text);
    }

    [Fact]
    public void MasksLabPrefixWhenNotMarkedSynthetic()
    {
        var text = IdentityPresentation.Format(new Identity("Local inventory", "LAB-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "fixture-board", "Unavailable", false));

        Assert.Equal(IdentityPresentation.HiddenValue, IdentityPresentation.Mask("LAB-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"));
        Assert.DoesNotContain("LAB-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", text);
        Assert.DoesNotContain("fixture-board", text);
        Assert.Contains(IdentityPresentation.HiddenValue, text);
        Assert.Contains("Unavailable", text);
        Assert.Contains("\"Synthetic\": false", text);
    }
}
