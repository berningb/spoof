using HardwareIdentityLab;
using Xunit;

public class InventoryPresentationTests
{
    [Fact]
    public void MasksEveryDiskWithoutChangingTheSnapshot()
    {
        var snapshot = new HardwareSnapshot("Local inventory", "fixture-device", "fixture-board",
        [
            new PhysicalDisk("Model A", "1073741824", "SCSI", "fixture-serial-a"),
            new PhysicalDisk("Model B", "2147483648", "USB", "fixture-serial-b"),
            new PhysicalDisk("Model C", "1610612736", "IDE", "LAB-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")
        ], DiskEnumerationResult.Succeeded);

        var text = InventoryPresentation.Format(snapshot);

        Assert.Equal("fixture-serial-a", snapshot.Disks[0].Serial);
        Assert.Equal("LAB-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", snapshot.Disks[2].Serial);
        Assert.Contains("Model A", text);
        Assert.Contains("Model B", text);
        Assert.Contains("Model C", text);
        Assert.Contains("SCSI", text);
        Assert.Contains("USB", text);
        Assert.Contains("IDE", text);
        Assert.Contains("1.00 GiB", text);
        Assert.Contains("2.00 GiB", text);
        Assert.Contains("1.50 GiB", text);
        Assert.DoesNotContain("fixture-serial-a", text);
        Assert.DoesNotContain("fixture-serial-b", text);
        Assert.DoesNotContain("LAB-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", text);
        Assert.DoesNotContain("fixture-device", text);
        Assert.DoesNotContain("fixture-board", text);
        Assert.Contains("\"Serial\": \"Hidden\"", text);
        Assert.Contains("\"Synthetic\": false", text);
        Assert.True(text.IndexOf("Model A", StringComparison.Ordinal) < text.IndexOf("Model B", StringComparison.Ordinal));
        Assert.True(text.IndexOf("Model B", StringComparison.Ordinal) < text.IndexOf("Model C", StringComparison.Ordinal));
    }

    [Fact]
    public void KeepsUnavailableDistinctFromHidden()
    {
        var text = InventoryPresentation.Format(new HardwareSnapshot("Local inventory", "Unavailable", "fixture-board",
        [
            new PhysicalDisk("Unavailable", "Unavailable", "SATA", "Unavailable")
        ], DiskEnumerationResult.Succeeded));

        Assert.Contains("\"DeviceId\": \"Unavailable\"", text);
        Assert.Contains("\"BoardId\": \"Hidden\"", text);
        Assert.Contains("\"Model\": \"Unavailable\"", text);
        Assert.Contains("\"Capacity\": \"Unavailable\"", text);
        Assert.Contains("\"Interface\": \"SATA\"", text);
        Assert.Contains("\"Serial\": \"Unavailable\"", text);
        Assert.DoesNotContain("fixture-board", text);
    }

    [Fact]
    public void FormatsBlankSerialsAsUnavailableAndLeavesNonNumericSizesVisible()
    {
        var text = InventoryPresentation.Format(new HardwareSnapshot("Local inventory", "Unavailable", "Unavailable",
        [
            new PhysicalDisk("Model A", "fixture-size", "USB", "   ")
        ], DiskEnumerationResult.Succeeded));

        Assert.Contains("\"Capacity\": \"fixture-size\"", text);
        Assert.Contains("\"Serial\": \"Unavailable\"", text);
        Assert.DoesNotContain("Hidden", text);
    }

    [Fact]
    public void PresentsAnEmptyDiskListAndRepeatsTheSameText()
    {
        var snapshot = new HardwareSnapshot("Local inventory", "Unavailable", "Unavailable", [], DiskEnumerationResult.Succeeded);
        var first = InventoryPresentation.Format(snapshot);
        var second = InventoryPresentation.Format(snapshot);

        Assert.Equal(first, second);
        Assert.Contains("\"Disks\": []", first);
        Assert.Contains("\"Synthetic\": false", first);
        Assert.Contains("No physical disks were found.", first);
    }

    [Fact]
    public void StaysReadableForManyDisks()
    {
        var disks = Enumerable.Range(0, 8)
            .Select(index => new PhysicalDisk("Model " + index, "1073741824", "SCSI", "fixture-serial-" + index))
            .ToArray();
        var text = InventoryPresentation.Format(new HardwareSnapshot("Local inventory", "fixture-device", "fixture-board", disks, DiskEnumerationResult.Succeeded));

        Assert.True(text.Split('\n').Length > disks.Length);
        for (var index = 0; index < disks.Length; index++)
        {
            Assert.Contains("Model " + index, text);
            Assert.DoesNotContain("fixture-serial-" + index, text);
            if (index > 0)
            {
                Assert.True(text.IndexOf("Model " + (index - 1), StringComparison.Ordinal) < text.IndexOf("Model " + index, StringComparison.Ordinal));
            }
        }
    }

    [Fact]
    public void FailedEnumerationShowsNoDisks()
    {
        var presented = InventoryPresentation.Present(new HardwareSnapshot("Local inventory", "fixture-device", "fixture-board",
        [
            new PhysicalDisk("Model A", "1024", "SCSI", "fixture-serial")
        ], DiskEnumerationResult.Unavailable));

        Assert.Empty(presented.Disks);
        Assert.Equal("Disk enumeration unavailable.", presented.DiskStatus);
        Assert.Equal(IdentityPresentation.HiddenValue, presented.DeviceId);
        Assert.Equal(IdentityPresentation.HiddenValue, presented.BoardId);
    }

    [Fact]
    public void PositionLabelsFollowTheCurrentResultOnly()
    {
        var presented = InventoryPresentation.Present(new HardwareSnapshot("Local inventory", "Unavailable", "Unavailable",
        [
            new PhysicalDisk("Model C", "1024", "IDE", "Unavailable"),
            new PhysicalDisk("Model A", "2048", "USB", "fixture-serial")
        ], DiskEnumerationResult.Succeeded));

        Assert.Equal("2 physical disks enumerated.", presented.DiskStatus);
        Assert.Equal("Physical disk 1", presented.Disks[0].PositionLabel);
        Assert.Equal("Physical disk 2", presented.Disks[1].PositionLabel);
        Assert.Equal("Model C", presented.Disks[0].Model);
        Assert.Equal("Unavailable", presented.Disks[0].Serial);
        Assert.Equal(IdentityPresentation.HiddenValue, presented.Disks[1].Serial);
    }
}
