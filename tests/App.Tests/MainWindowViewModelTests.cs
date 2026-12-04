using System.IO;
using HardwareIdentityLab;
using Xunit;

public class MainWindowViewModelTests
{
    [Fact]
    public void InitialStateIsReadyWithNoProfileAndAvailableCommands()
    {
        var model = Create();

        Assert.Equal("Ready", model.Status);
        Assert.False(model.HasInventory);
        Assert.Empty(model.Disks);
        Assert.Equal("", model.DiskStatus);
        Assert.False(model.HasProfile);
        Assert.False(model.HasTestClientResult);
        Assert.Equal("", model.TestClientResult);
        Assert.Null(model.SelectedProfile);
        Assert.True(model.ReadInventoryCommand.CanExecute(null));
        Assert.True(model.GenerateProfileCommand.CanExecute(null));
        Assert.True(model.SaveProfileCommand.CanExecute(null));
        Assert.True(model.LoadProfileCommand.CanExecute(null));
        Assert.True(model.RunTestClientCommand.CanExecute(null));
        Assert.False(model.CancelOperationCommand.CanExecute(null));
        Assert.False(model.InventoryStale);
        Assert.Equal(0, model.LiveCancellationSources);
    }

    [Fact]
    public async Task InventorySuccessMasksValuesAndKeepsSelectedProfile()
    {
        var inventory = new ScriptedInventory(new HardwareSnapshot("Local inventory", "fixture-device", "fixture-board",
        [
            new PhysicalDisk("Model A", "1073741824", "SCSI", "fixture-serial-a"),
            new PhysicalDisk("Model B", "2147483648", "USB", "fixture-serial-b")
        ], DiskEnumerationResult.Succeeded));
        var model = Create(inventory);
        model.GenerateProfileCommand.Execute(null);
        var selected = model.SelectedProfile;
        Assert.NotNull(selected);

        model.ReadInventoryCommand.Execute(null);
        await Wait(model.Operation);

        Assert.Same(selected, model.SelectedProfile);
        Assert.Equal(selected.DeviceId, model.ProfileDeviceId);
        Assert.Equal(selected.DiskId, model.ProfileDiskId);
        Assert.Equal("Valid synthetic profile", model.ProfileValidation);
        Assert.Equal("Read-only inventory; selected lab profile unchanged.", model.Status);
        Assert.True(model.HasInventory);
        Assert.Equal(IdentityPresentation.HiddenValue, model.InventoryDeviceId);
        Assert.Equal(IdentityPresentation.HiddenValue, model.InventoryBoardId);
        Assert.Equal("2 physical disks enumerated.", model.DiskStatus);
        Assert.Equal(new[] { "Physical disk 1", "Physical disk 2" }, model.Disks.Select(disk => disk.PositionLabel).ToArray());
        Assert.Equal(new[] { "Model A", "Model B" }, model.Disks.Select(disk => disk.Model).ToArray());
        Assert.All(model.Disks, disk => Assert.Equal(IdentityPresentation.HiddenValue, disk.Serial));
        Assert.DoesNotContain("fixture-device", model.InventoryDeviceId);
        Assert.DoesNotContain("fixture-serial-a", model.Disks[0].Serial);
        Assert.DoesNotContain("fixture-serial-b", model.Disks[1].Serial);
        Assert.False(model.HasTestClientResult);
        Assert.False(model.InventoryStale);
        Assert.True(model.ReadInventoryCommand.CanExecute(null));
        Assert.False(model.CancelOperationCommand.CanExecute(null));
        Assert.True(model.Operation.IsCompletedSuccessfully);
        Assert.Equal(0, model.LiveCancellationSources);
    }

    [Fact]
    public async Task InventoryFailureKeepsOutputAndProfileWithoutExceptionText()
    {
        var inventory = new ScriptedInventory(new InvalidOperationException("fixture-wmi-secret"));
        var model = Create(inventory);
        model.GenerateProfileCommand.Execute(null);
        var selected = model.SelectedProfile;
        var profileDevice = model.ProfileDeviceId;

        model.ReadInventoryCommand.Execute(null);
        await Wait(model.Operation);

        Assert.Same(selected, model.SelectedProfile);
        Assert.Equal(profileDevice, model.ProfileDeviceId);
        Assert.False(model.HasInventory);
        Assert.Empty(model.Disks);
        Assert.False(model.InventoryStale);
        Assert.Equal("Inventory read failed.", model.Status);
        Assert.True(model.ReadInventoryCommand.CanExecute(null));
        Assert.False(model.CancelOperationCommand.CanExecute(null));
        Assert.DoesNotContain("fixture-wmi-secret", model.Status);
        Assert.DoesNotContain("fixture-wmi-secret", model.ProfileDeviceId);
        Assert.DoesNotContain("fixture-wmi-secret", model.DiskStatus);
    }

    [Fact]
    public async Task UnavailableInventoryValuesStayVisibleAndLabPrefixIsMasked()
    {
        var inventory = new ScriptedInventory(new HardwareSnapshot("Local inventory", "LAB-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "Unavailable",
        [
            new PhysicalDisk("fixture-model", "Unavailable", "SCSI", "   ")
        ], DiskEnumerationResult.Succeeded));
        var model = Create(inventory);

        model.ReadInventoryCommand.Execute(null);
        await Wait(model.Operation);

        Assert.Null(model.SelectedProfile);
        Assert.False(model.HasProfile);
        Assert.Equal(IdentityPresentation.HiddenValue, model.InventoryDeviceId);
        Assert.Equal("Unavailable", model.InventoryBoardId);
        Assert.Equal("fixture-model", Assert.Single(model.Disks).Model);
        Assert.Equal("Unavailable", model.Disks[0].Serial);
        Assert.Equal("Unavailable", model.Disks[0].Capacity);
        Assert.DoesNotContain("LAB-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", model.InventoryDeviceId);
        Assert.Equal("Read-only inventory; selected lab profile unchanged.", model.Status);
    }

    [Fact]
    public void GenerateSelectsSyntheticProfile()
    {
        var model = Create(profiles: new ProfileGenerator());

        model.GenerateProfileCommand.Execute(null);

        var selected = model.SelectedProfile;
        Assert.NotNull(selected);
        Assert.True(selected.Synthetic);
        Assert.Equal("Synthetic profile selected.", model.Status);
        Assert.True(model.HasProfile);
        Assert.Equal(selected.DeviceId, model.ProfileDeviceId);
        Assert.Equal(selected.BoardId, model.ProfileBoardId);
        Assert.Equal(selected.DiskId, model.ProfileDiskId);
        Assert.Equal("Valid synthetic profile", model.ProfileValidation);
        Assert.False(model.HasInventory);
    }

    [Fact]
    public void SaveAndReloadRoundTrip()
    {
        var path = TempPath();
        var dialogs = new FakeDialogs();
        var model = Create(profiles: new ProfileGenerator(), store: new ProfileStore(), dialogs: dialogs, client: new InProcessTestClient());
        try
        {
            model.GenerateProfileCommand.Execute(null);
            var selected = model.SelectedProfile;
            Assert.NotNull(selected);
            dialogs.SaveResults.Enqueue(path);
            model.SaveProfileCommand.Execute(null);
            Assert.Equal("Synthetic profile saved.", model.Status);
            Assert.True(File.Exists(path));

            model.GenerateProfileCommand.Execute(null);
            Assert.NotEqual(selected.DeviceId, model.SelectedProfile!.DeviceId);
            dialogs.OpenResults.Enqueue(path);
            model.LoadProfileCommand.Execute(null);

            Assert.Equal("Synthetic profile loaded.", model.Status);
            Assert.Equal(selected.DeviceId, model.SelectedProfile.DeviceId);
            Assert.Equal(selected.BoardId, model.SelectedProfile.BoardId);
            Assert.Equal(selected.DiskId, model.SelectedProfile.DiskId);
            Assert.Equal(selected.DeviceId, model.ProfileDeviceId);
            Assert.Equal("Valid synthetic profile", model.ProfileValidation);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void CancelSaveLeavesStatusAndWritesNothing()
    {
        var path = TempPath();
        var dialogs = new FakeDialogs();
        var store = new RecordingStore();
        var model = Create(dialogs: dialogs, store: store);
        model.GenerateProfileCommand.Execute(null);
        var status = model.Status;
        var selected = model.SelectedProfile;
        dialogs.SaveResults.Enqueue(null);

        model.SaveProfileCommand.Execute(null);

        Assert.Equal(status, model.Status);
        Assert.Same(selected, model.SelectedProfile);
        Assert.Equal(0, store.SaveCalls);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void CancelLoadLeavesSelectedProfile()
    {
        var dialogs = new FakeDialogs();
        var store = new RecordingStore();
        var model = Create(dialogs: dialogs, store: store);
        model.GenerateProfileCommand.Execute(null);
        var selected = model.SelectedProfile;
        var profileDevice = model.ProfileDeviceId;
        var status = model.Status;
        dialogs.OpenResults.Enqueue(null);

        model.LoadProfileCommand.Execute(null);

        Assert.Same(selected, model.SelectedProfile);
        Assert.Equal(profileDevice, model.ProfileDeviceId);
        Assert.Equal(status, model.Status);
        Assert.Equal(0, store.LoadCalls);
    }

    [Theory]
    [InlineData("{", "Malformed profile JSON")]
    [InlineData("oversized", "Profile exceeds size limit")]
    [InlineData("{\"Label\":\"Synthetic fixture\",\"DeviceId\":\"NOT-HARDWARE-A\",\"BoardId\":\"NOT-HARDWARE-B\",\"DiskId\":\"NOT-HARDWARE-C\",\"Synthetic\":false}", "Invalid lab profile")]
    public void FailedLoadKeepsViewModelProfile(string contents, string expectedStatus)
    {
        var path = TempPath();
        var dialogs = new FakeDialogs();
        var model = Create(profiles: new ProfileGenerator(), store: new ProfileStore(), dialogs: dialogs);
        try
        {
            model.GenerateProfileCommand.Execute(null);
            var selected = model.SelectedProfile;
            var profileDevice = model.ProfileDeviceId;
            File.WriteAllText(path, contents == "oversized" ? new string('x', 65537) : contents);
            dialogs.OpenResults.Enqueue(path);

            model.LoadProfileCommand.Execute(null);

            Assert.Same(selected, model.SelectedProfile);
            Assert.Equal(profileDevice, model.ProfileDeviceId);
            Assert.Equal("Valid synthetic profile", model.ProfileValidation);
            Assert.Equal(expectedStatus, model.Status);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void UnknownSaveAndLoadErrorsAreControlled()
    {
        var dialogs = new FakeDialogs();
        var store = new RecordingStore();
        var model = Create(dialogs: dialogs, store: store);
        model.GenerateProfileCommand.Execute(null);
        var selected = model.SelectedProfile;
        var profileDevice = model.ProfileDeviceId;
        dialogs.SaveResults.Enqueue("fixture-save.json");
        store.SaveError = new IOException("fixture-secret-path");

        model.SaveProfileCommand.Execute(null);

        Assert.Equal("Synthetic profile could not be saved.", model.Status);
        Assert.DoesNotContain("fixture-secret-path", model.Status);
        Assert.Same(selected, model.SelectedProfile);
        Assert.Equal(profileDevice, model.ProfileDeviceId);

        dialogs.OpenResults.Enqueue("fixture-load.json");
        store.LoadError = new IOException("fixture-secret-path");
        model.LoadProfileCommand.Execute(null);

        Assert.Equal("Synthetic profile could not be loaded.", model.Status);
        Assert.DoesNotContain("fixture-secret-path", model.Status);
        Assert.DoesNotContain("fixture-secret-path", model.ProfileDeviceId);
        Assert.Same(selected, model.SelectedProfile);
        Assert.Equal(profileDevice, model.ProfileDeviceId);
    }

    [Fact]
    public void KnownSaveValidationMessageIsPreserved()
    {
        var dialogs = new FakeDialogs();
        var store = new RecordingStore { SaveError = new ArgumentException("Invalid lab profile") };
        var model = Create(dialogs: dialogs, store: store);
        model.GenerateProfileCommand.Execute(null);
        dialogs.SaveResults.Enqueue("fixture-save.json");

        model.SaveProfileCommand.Execute(null);

        Assert.Equal("Invalid lab profile", model.Status);
    }

    [Fact]
    public void TestClientMatchesSelectedProfile()
    {
        var model = Create(profiles: new ProfileGenerator(), client: new InProcessTestClient());
        model.GenerateProfileCommand.Execute(null);
        var selected = model.SelectedProfile;
        Assert.NotNull(selected);

        model.RunTestClientCommand.Execute(null);

        Assert.Same(selected, model.SelectedProfile);
        Assert.Equal(TestClient.Describe(new SyntheticProvider(selected)), model.TestClientResult);
        Assert.True(model.HasTestClientResult);
        Assert.Equal(selected.DeviceId, model.ProfileDeviceId);
        Assert.Equal("Cooperating in-process test client only.", model.Status);
    }

    [Fact]
    public void SaveAndTestClientRequireAProfile()
    {
        var dialogs = new FakeDialogs();
        var store = new RecordingStore();
        var client = new RecordingClient();
        var model = Create(dialogs: dialogs, store: store, client: client);

        model.SaveProfileCommand.Execute(null);
        Assert.Equal("Generate or load a profile first.", model.Status);
        Assert.Equal(0, dialogs.SaveCalls);
        Assert.Equal(0, store.SaveCalls);

        model.RunTestClientCommand.Execute(null);
        Assert.Equal("Generate or load a profile first.", model.Status);
        Assert.Equal(0, client.Calls);
        Assert.Null(model.SelectedProfile);
    }

    [Fact]
    public void PropertyChangesIdentifyStatusOutputAndProfile()
    {
        var model = Create();
        var changes = new List<string>();
        model.PropertyChanged += (_, args) => changes.Add(args.PropertyName ?? "");

        model.GenerateProfileCommand.Execute(null);

        Assert.Contains(nameof(MainWindowViewModel.SelectedProfile), changes);
        Assert.Contains(nameof(MainWindowViewModel.ProfileDeviceId), changes);
        Assert.Contains(nameof(MainWindowViewModel.HasProfile), changes);
        Assert.Contains(nameof(MainWindowViewModel.ProfileValidation), changes);
        Assert.Contains(nameof(MainWindowViewModel.Status), changes);
    }

    [Fact]
    public async Task InventoryAndProfilePresentationsStayIndependent()
    {
        var inventory = new ScriptedInventory(new HardwareSnapshot("Local inventory", "fixture-device", "fixture-board",
        [
            new PhysicalDisk("Model A", "1073741824", "SCSI", "fixture-serial-a")
        ], DiskEnumerationResult.Succeeded));
        var model = Create(inventory, profiles: new ProfileGenerator(), client: new InProcessTestClient());

        model.ReadInventoryCommand.Execute(null);
        await Wait(model.Operation);
        model.GenerateProfileCommand.Execute(null);
        Assert.True(model.HasInventory);
        Assert.Equal("Model A", model.Disks[0].Model);
        var device = model.InventoryDeviceId;
        var disk = model.Disks[0];
        model.RunTestClientCommand.Execute(null);
        var clientText = model.TestClientResult;

        model.ReadInventoryCommand.Execute(null);
        await Wait(model.Operation);

        Assert.Equal(device, model.InventoryDeviceId);
        Assert.Equal(disk, model.Disks[0]);
        Assert.Equal(clientText, model.TestClientResult);
        Assert.Equal("Valid synthetic profile", model.ProfileValidation);
        Assert.True(model.HasProfile);
        Assert.StartsWith("LAB-", model.ProfileDeviceId);
    }

    [Fact]
    public async Task EmptyAndFailedDiskEnumerationStayDistinct()
    {
        var empty = new ScriptedInventory(new HardwareSnapshot("Local inventory", "fixture-device", "Unavailable", [], DiskEnumerationResult.Succeeded));
        var emptyModel = Create(empty);
        emptyModel.ReadInventoryCommand.Execute(null);
        await Wait(emptyModel.Operation);
        Assert.Empty(emptyModel.Disks);
        Assert.Equal("No physical disks were found.", emptyModel.DiskStatus);
        Assert.Equal(IdentityPresentation.HiddenValue, emptyModel.InventoryDeviceId);

        var failed = new ScriptedInventory(new HardwareSnapshot("Local inventory", "fixture-device", "fixture-board",
        [
            new PhysicalDisk("Model A", "1024", "SCSI", "fixture-serial")
        ], DiskEnumerationResult.Unavailable));
        var failedModel = Create(failed);
        failedModel.ReadInventoryCommand.Execute(null);
        await Wait(failedModel.Operation);
        Assert.Empty(failedModel.Disks);
        Assert.Equal("Disk enumeration unavailable.", failedModel.DiskStatus);
        Assert.Equal(IdentityPresentation.HiddenValue, failedModel.InventoryBoardId);
        Assert.DoesNotContain("fixture-serial", failedModel.DiskStatus);
    }

    [Fact]
    public async Task InventoryFailureKeepsThePreviousMaskedInventory()
    {
        var calls = 0;
        var inventory = new ScriptedInventory(() =>
        {
            calls++;
            if (calls == 1)
            {
                return new HardwareSnapshot("Local inventory", "fixture-device", "fixture-board",
                [
                    new PhysicalDisk("Model A", "1073741824", "SCSI", "fixture-serial-a")
                ], DiskEnumerationResult.Succeeded);
            }
            throw new InvalidOperationException("fixture-wmi-secret");
        });
        var model = Create(inventory, profiles: new ProfileGenerator());
        model.GenerateProfileCommand.Execute(null);
        var profile = model.SelectedProfile;
        model.ReadInventoryCommand.Execute(null);
        await Wait(model.Operation);
        var serial = model.Disks[0].Serial;
        Assert.False(model.InventoryStale);

        model.ReadInventoryCommand.Execute(null);
        await Wait(model.Operation);

        Assert.Same(profile, model.SelectedProfile);
        Assert.Equal(serial, model.Disks[0].Serial);
        Assert.Equal("Model A", model.Disks[0].Model);
        Assert.True(model.InventoryStale);
        Assert.Equal("Inventory read failed.", model.Status);
        Assert.True(model.ReadInventoryCommand.CanExecute(null));
        Assert.False(model.CancelOperationCommand.CanExecute(null));
        Assert.DoesNotContain("fixture-wmi-secret", model.DiskStatus);
    }

    [Fact]
    public async Task CommandsExecuteWhenAvailable()
    {
        var inventory = new ScriptedInventory(SampleInventory(board: "Unavailable", serial: "Unavailable"));
        var model = Create(inventory);
        Assert.True(model.GenerateProfileCommand.CanExecute(null));

        model.GenerateProfileCommand.Execute(null);
        Assert.Equal("Synthetic profile selected.", model.Status);

        model.ReadInventoryCommand.Execute(null);
        await Wait(model.Operation);
        Assert.Equal("Read-only inventory; selected lab profile unchanged.", model.Status);
        Assert.True(model.GenerateProfileCommand.CanExecute(null));
    }

    [Fact]
    public async Task OverlappingCommandsLeaveTheInFlightInventoryConsistent()
    {
        var gate = new ManualResetEventSlim(false);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var inventory = new BlockingInventory(started, gate, SampleInventory());
        var dialogs = new FakeDialogs();
        var store = new RecordingStore();
        var profiles = new RecordingGenerator();
        var client = new RecordingClient();
        var model = Create(inventory, profiles, store, dialogs, client);
        model.GenerateProfileCommand.Execute(null);
        var selected = model.SelectedProfile;
        var profileDevice = model.ProfileDeviceId;
        profiles.Profile = Profiles.Generate("Lab profile");
        dialogs.SaveResults.Enqueue("fixture-save.json");
        dialogs.OpenResults.Enqueue("fixture-load.json");
        store.LoadResult = Profiles.Generate("Lab profile");

        model.ReadInventoryCommand.Execute(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            Assert.Equal("Reading local inventory...", model.Status);
            Assert.False(model.ReadInventoryCommand.CanExecute(null));
            Assert.False(model.GenerateProfileCommand.CanExecute(null));
            Assert.False(model.SaveProfileCommand.CanExecute(null));
            Assert.False(model.LoadProfileCommand.CanExecute(null));
            Assert.False(model.RunTestClientCommand.CanExecute(null));
            Assert.True(model.CancelOperationCommand.CanExecute(null));

            model.ReadInventoryCommand.Execute(null);
            model.GenerateProfileCommand.Execute(null);
            model.SaveProfileCommand.Execute(null);
            model.LoadProfileCommand.Execute(null);
            model.RunTestClientCommand.Execute(null);

            Assert.Same(selected, model.SelectedProfile);
            Assert.Equal(profileDevice, model.ProfileDeviceId);
            Assert.False(model.HasInventory);
            Assert.Equal("Reading local inventory...", model.Status);
            Assert.Equal(1, inventory.Calls);
            Assert.Equal(1, profiles.Calls);
            Assert.Equal(0, store.SaveCalls);
            Assert.Equal(0, store.LoadCalls);
            Assert.Equal(0, dialogs.SaveCalls);
            Assert.Equal(0, dialogs.OpenCalls);
            Assert.Equal(0, client.Calls);
        }
        finally
        {
            gate.Set();
        }

        await Wait(model.Operation);
        Assert.Same(selected, model.SelectedProfile);
        Assert.Equal("Read-only inventory; selected lab profile unchanged.", model.Status);
        Assert.Equal(IdentityPresentation.HiddenValue, model.InventoryDeviceId);
        Assert.Equal(IdentityPresentation.HiddenValue, Assert.Single(model.Disks).Serial);
        Assert.DoesNotContain("fixture-device", model.InventoryDeviceId);
        Assert.DoesNotContain("fixture-disk", model.Disks[0].Serial);
        Assert.Equal(1, inventory.Calls);
        Assert.True(model.GenerateProfileCommand.CanExecute(null));
        Assert.False(model.CancelOperationCommand.CanExecute(null));
        Assert.False(model.InventoryStale);
    }

    [Fact]
    public async Task OverlappingCommandsDuringSaveDoNotReplaceTheSelectedProfile()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var dialogs = new BlockingDialogs(started, release);
        var inventory = new ScriptedInventory(SampleInventory());
        var profiles = new RecordingGenerator();
        var model = Create(inventory, profiles, dialogs: dialogs);
        model.GenerateProfileCommand.Execute(null);
        var selected = model.SelectedProfile;
        var profileDevice = model.ProfileDeviceId;
        profiles.Profile = Profiles.Generate("Lab profile");

        var saving = Task.Run(() => model.SaveProfileCommand.Execute(null));
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            Assert.False(model.ReadInventoryCommand.CanExecute(null));
            Assert.False(model.CancelOperationCommand.CanExecute(null));
            model.ReadInventoryCommand.Execute(null);
            model.GenerateProfileCommand.Execute(null);
            Assert.Same(selected, model.SelectedProfile);
            Assert.Equal(profileDevice, model.ProfileDeviceId);
            Assert.False(model.HasInventory);
            Assert.Equal(0, inventory.Calls);
            Assert.Equal(1, profiles.Calls);
        }
        finally
        {
            release.TrySetResult();
        }

        await Wait(saving);
        await Wait(model.Operation);
        Assert.Same(selected, model.SelectedProfile);
        Assert.Equal("Synthetic profile selected.", model.Status);
        Assert.Equal(0, inventory.Calls);
    }

    [Fact]
    public async Task CancellationBeforeExecutionDoesNotReadInventory()
    {
        var inventory = new ScriptedInventory(SampleInventory());
        var model = Create(inventory, profiles: new ProfileGenerator(), client: new InProcessTestClient());
        model.GenerateProfileCommand.Execute(null);
        model.RunTestClientCommand.Execute(null);
        var profile = model.SelectedProfile;
        var clientText = model.TestClientResult;
        model.BeforeInventoryWork = source => source.Cancel();

        model.ReadInventoryCommand.Execute(null);
        await Wait(model.Operation);

        Assert.Equal(0, inventory.Calls);
        Assert.Equal("Inventory read cancelled.", model.Status);
        Assert.False(model.HasInventory);
        Assert.False(model.InventoryStale);
        Assert.Same(profile, model.SelectedProfile);
        Assert.Equal(clientText, model.TestClientResult);
        Assert.True(model.HasTestClientResult);
        Assert.True(model.ReadInventoryCommand.CanExecute(null));
        Assert.False(model.CancelOperationCommand.CanExecute(null));
        Assert.Equal(0, model.LiveCancellationSources);
        Assert.DoesNotContain("fixture-device", model.Status);
    }

    [Fact]
    public async Task CancellationDuringExecutionPreservesMaskedInventoryAndProfile()
    {
        var inventory = new GateInventory { ObserveCancellation = true, Snapshot = SampleInventory() };
        inventory.Snapshot = new HardwareSnapshot("Local inventory", "fixture-device", "fixture-board", [new PhysicalDisk("kept-model", "1073741824", "SCSI", "fixture-disk")], DiskEnumerationResult.Succeeded);
        var model = Create(inventory, profiles: new ProfileGenerator(), client: new InProcessTestClient());
        await Complete(inventory, model);
        model.GenerateProfileCommand.Execute(null);
        model.RunTestClientCommand.Execute(null);
        var serial = model.Disks[0].Serial;
        var profile = model.SelectedProfile;
        var clientText = model.TestClientResult;
        inventory.Snapshot = new HardwareSnapshot("Local inventory", "fixture-device-2", "fixture-board", [new PhysicalDisk("replacement-model", "1073741824", "SCSI", "fixture-disk-2")], DiskEnumerationResult.Succeeded);
        inventory.Arm();
        var entered = inventory.Entered;

        model.ReadInventoryCommand.Execute(null);
        await entered.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("Reading local inventory...", model.Status);
        Assert.False(model.GenerateProfileCommand.CanExecute(null));
        Assert.True(model.CancelOperationCommand.CanExecute(null));
        model.CancelOperationCommand.Execute(null);
        Assert.Equal("Inventory read cancelled.", model.Status);
        Assert.False(model.CancelOperationCommand.CanExecute(null));
        Assert.False(model.ReadInventoryCommand.CanExecute(null));
        inventory.Release();
        await Wait(model.Operation);

        Assert.Equal(serial, model.Disks[0].Serial);
        Assert.Equal("kept-model", model.Disks[0].Model);
        Assert.True(model.InventoryStale);
        Assert.Same(profile, model.SelectedProfile);
        Assert.Equal(clientText, model.TestClientResult);
        Assert.True(model.HasTestClientResult);
        Assert.Equal("Inventory read cancelled.", model.Status);
        Assert.DoesNotContain("fixture-device-2", model.InventoryDeviceId);
        Assert.DoesNotContain("fixture-disk-2", model.Disks[0].Serial);
        Assert.True(model.ReadInventoryCommand.CanExecute(null));
        Assert.False(model.CancelOperationCommand.CanExecute(null));
        Assert.Equal(0, model.LiveCancellationSources);
    }

    [Fact]
    public async Task LateSnapshotAfterCancellationIsNotPublished()
    {
        var inventory = new GateInventory
        {
            Snapshot = new HardwareSnapshot("Local inventory", "fixture-device", "fixture-board", [new PhysicalDisk("kept-model", "1073741824", "SCSI", "fixture-disk")], DiskEnumerationResult.Succeeded)
        };
        var model = Create(inventory, profiles: new ProfileGenerator());
        model.GenerateProfileCommand.Execute(null);
        var profile = model.SelectedProfile;
        await Complete(inventory, model);
        var serial = model.Disks[0].Serial;
        inventory.Snapshot = new HardwareSnapshot("Local inventory", "fixture-late", "fixture-board", [new PhysicalDisk("late-model", "1073741824", "SCSI", "fixture-late-serial")], DiskEnumerationResult.Succeeded);
        inventory.Arm();
        var entered = inventory.Entered;

        model.ReadInventoryCommand.Execute(null);
        await entered.WaitAsync(TimeSpan.FromSeconds(5));
        model.CancelOperationCommand.Execute(null);
        inventory.Release();
        await Wait(model.Operation);

        Assert.Equal(serial, model.Disks[0].Serial);
        Assert.Equal("kept-model", model.Disks[0].Model);
        Assert.True(model.InventoryStale);
        Assert.Same(profile, model.SelectedProfile);
        Assert.Equal("Inventory read cancelled.", model.Status);
        Assert.DoesNotContain("fixture-late", model.InventoryDeviceId);
        Assert.DoesNotContain("fixture-late-serial", model.DiskStatus);
        Assert.Equal(0, model.LiveCancellationSources);
    }

    [Fact]
    public async Task RepeatedCancellationThenSuccessReleasesCancellationSources()
    {
        var inventory = new GateInventory { ObserveCancellation = true };
        var model = Create(inventory, profiles: new ProfileGenerator());
        model.GenerateProfileCommand.Execute(null);
        var profile = model.SelectedProfile;

        for (var attempt = 0; attempt < 3; attempt++)
        {
            inventory.Arm();
            var entered = inventory.Entered;
            model.ReadInventoryCommand.Execute(null);
            await entered.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.True(model.CancelOperationCommand.CanExecute(null));
            Assert.False(model.SaveProfileCommand.CanExecute(null));
            model.CancelOperationCommand.Execute(null);
            inventory.Release();
            await Wait(model.Operation);
            Assert.Equal("Inventory read cancelled.", model.Status);
            Assert.False(model.HasInventory);
            Assert.False(model.InventoryStale);
            Assert.True(model.ReadInventoryCommand.CanExecute(null));
            Assert.False(model.CancelOperationCommand.CanExecute(null));
            Assert.Equal(0, model.LiveCancellationSources);
        }

        inventory.ObserveCancellation = false;
        await Complete(inventory, model);

        Assert.True(model.HasInventory);
        Assert.False(model.InventoryStale);
        Assert.Same(profile, model.SelectedProfile);
        Assert.Equal(IdentityPresentation.HiddenValue, model.Disks[0].Serial);
        Assert.Equal("Read-only inventory; selected lab profile unchanged.", model.Status);
        Assert.Equal(0, model.LiveCancellationSources);
        Assert.True(model.GenerateProfileCommand.CanExecute(null));
        Assert.False(model.CancelOperationCommand.CanExecute(null));
    }

    [Fact]
    public async Task SuccessfulRefreshClearsTheStaleInventoryMark()
    {
        var calls = 0;
        var inventory = new ScriptedInventory(() =>
        {
            calls++;
            if (calls == 2) throw new InvalidOperationException("fixture-wmi-secret");
            return SampleInventory();
        });
        var model = Create(inventory);
        model.ReadInventoryCommand.Execute(null);
        await Wait(model.Operation);
        model.ReadInventoryCommand.Execute(null);
        await Wait(model.Operation);
        Assert.True(model.InventoryStale);
        Assert.Equal("Inventory read failed.", model.Status);

        model.ReadInventoryCommand.Execute(null);
        await Wait(model.Operation);

        Assert.False(model.InventoryStale);
        Assert.Equal("Read-only inventory; selected lab profile unchanged.", model.Status);
        Assert.Equal(IdentityPresentation.HiddenValue, model.InventoryDeviceId);
        Assert.DoesNotContain("fixture-wmi-secret", model.DiskStatus);
    }

    [Fact]
    public void GeneratingOrLoadingADifferentProfileClearsTheTestClientResult()
    {
        var dialogs = new FakeDialogs();
        var store = new RecordingStore();
        var model = Create(profiles: new ProfileGenerator(), store: store, dialogs: dialogs, client: new InProcessTestClient());
        model.GenerateProfileCommand.Execute(null);
        var first = model.SelectedProfile;
        Assert.NotNull(first);
        model.RunTestClientCommand.Execute(null);
        Assert.True(model.HasTestClientResult);

        model.GenerateProfileCommand.Execute(null);

        Assert.False(model.HasTestClientResult);
        Assert.Equal("", model.TestClientResult);
        Assert.NotEqual(first.DeviceId, model.ProfileDeviceId);
        Assert.Equal("Synthetic profile selected.", model.Status);

        model.RunTestClientCommand.Execute(null);
        var clientText = model.TestClientResult;
        store.LoadResult = first;
        dialogs.OpenResults.Enqueue("fixture-profile.json");
        model.LoadProfileCommand.Execute(null);

        Assert.Equal(first.DeviceId, model.ProfileDeviceId);
        Assert.False(model.HasTestClientResult);
        Assert.Equal("", model.TestClientResult);
        Assert.NotEqual(clientText, model.TestClientResult);
        Assert.Equal("Synthetic profile loaded.", model.Status);
    }

    [Fact]
    public void TheSameLoadedProfileKeepsTheTestClientResult()
    {
        var dialogs = new FakeDialogs();
        var store = new RecordingStore();
        var model = Create(store: store, dialogs: dialogs, client: new InProcessTestClient());
        model.GenerateProfileCommand.Execute(null);
        var selected = model.SelectedProfile;
        Assert.NotNull(selected);
        model.RunTestClientCommand.Execute(null);
        var clientText = model.TestClientResult;
        store.LoadResult = selected;
        dialogs.OpenResults.Enqueue("fixture-profile.json");

        model.LoadProfileCommand.Execute(null);

        Assert.Equal(selected.DeviceId, model.ProfileDeviceId);
        Assert.True(model.HasTestClientResult);
        Assert.Equal(clientText, model.TestClientResult);
        Assert.Equal("Synthetic profile loaded.", model.Status);
    }

    [Fact]
    public void FailedLoadAndCancelledDialogKeepTheTestClientResult()
    {
        var dialogs = new FakeDialogs();
        var store = new RecordingStore { LoadError = new IOException("fixture-secret-path") };
        var model = Create(profiles: new ProfileGenerator(), store: store, dialogs: dialogs, client: new InProcessTestClient());
        model.GenerateProfileCommand.Execute(null);
        model.RunTestClientCommand.Execute(null);
        var clientText = model.TestClientResult;
        var profile = model.SelectedProfile;
        dialogs.OpenResults.Enqueue(null);

        model.LoadProfileCommand.Execute(null);

        Assert.Equal(clientText, model.TestClientResult);
        Assert.True(model.HasTestClientResult);
        Assert.Same(profile, model.SelectedProfile);
        dialogs.OpenResults.Enqueue("fixture-load.json");

        model.LoadProfileCommand.Execute(null);

        Assert.Equal("Synthetic profile could not be loaded.", model.Status);
        Assert.Equal(clientText, model.TestClientResult);
        Assert.True(model.HasTestClientResult);
        Assert.Same(profile, model.SelectedProfile);
        Assert.DoesNotContain("fixture-secret-path", model.Status);
        Assert.DoesNotContain("fixture-secret-path", model.TestClientResult);
    }

    [Fact]
    public async Task DisposeDropsALateInventoryResultWithoutFurtherNotifications()
    {
        var inventory = new GateInventory
        {
            Snapshot = new HardwareSnapshot("Local inventory", "fixture-device", "fixture-board", [new PhysicalDisk("kept-model", "1073741824", "SCSI", "fixture-disk")], DiskEnumerationResult.Succeeded)
        };
        var model = Create(inventory, profiles: new ProfileGenerator());
        await Complete(inventory, model);
        var serial = model.Disks[0].Serial;
        var notifications = 0;
        model.PropertyChanged += (_, _) => notifications++;
        inventory.Snapshot = new HardwareSnapshot("Local inventory", "fixture-after-close", "fixture-board", [new PhysicalDisk("late-model", "1073741824", "SCSI", "fixture-after-close-serial")], DiskEnumerationResult.Succeeded);
        inventory.Arm();
        var entered = inventory.Entered;
        model.ReadInventoryCommand.Execute(null);
        await entered.WaitAsync(TimeSpan.FromSeconds(5));
        var beforeClose = notifications;

        model.Dispose();
        inventory.Release();
        await Wait(model.Operation);

        Assert.Equal(beforeClose, notifications);
        Assert.Equal(serial, model.Disks[0].Serial);
        Assert.Equal("kept-model", model.Disks[0].Model);
        Assert.DoesNotContain("fixture-after-close", model.InventoryDeviceId);
        Assert.Equal(0, model.LiveCancellationSources);
        model.Dispose();
        Assert.Equal(0, model.LiveCancellationSources);
    }

    [Fact]
    public async Task EndpointRecordsSyntheticRequestsAndStartsStopped()
    {
        var profile = Profiles.Generate("Panel");
        var pipe = UniquePipe();
        var model = Create(profiles: new RecordingGenerator { Profile = profile }, pipeName: pipe);
        Assert.False(model.EndpointListening);
        Assert.Equal("Endpoint stopped.", model.EndpointState);
        Assert.True(model.StartEndpointCommand.CanExecute(null));
        Assert.False(model.StopEndpointCommand.CanExecute(null));
        Assert.False(model.HasRequestActivity);

        model.GenerateProfileCommand.Execute(null);
        await Started(model);
        Assert.Equal("Test client endpoint is listening.", model.Status);
        Assert.True(model.EndpointListening);
        Assert.False(model.StartEndpointCommand.CanExecute(null));
        Assert.True(model.StopEndpointCommand.CanExecute(null));

        var response = await Ask(pipe, SyntheticFields.DeviceId, "panel-1");
        await WaitReceived(model, 1);
        Assert.Equal(SyntheticStatus.Success, response.Status);
        Assert.Equal(profile.DeviceId, response.Value);
        Assert.Null(response.Profile);
        Assert.Equal(1, model.RequestsReceived);
        Assert.Equal(1, model.RequestsSucceeded);
        Assert.Equal(0, model.RequestsRejected);
        var row = Assert.Single(model.RequestActivity);
        Assert.Equal("panel-1", row.RequestId);
        Assert.Equal(SyntheticFields.DeviceId, row.Field);
        Assert.Equal(profile.DeviceId, row.Response);
        Assert.Equal(SyntheticStatus.Success, row.Status);
        Assert.EndsWith(" ms", row.Duration, StringComparison.Ordinal);
        Assert.Matches(@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3}$", row.Timestamp);

        await Stopped(model);
        Assert.Equal("Test client endpoint stopped.", model.Status);
        Assert.False(model.EndpointListening);
        await Assert.ThrowsAsync<SyntheticPipeException>(() => Ask(pipe, SyntheticFields.DeviceId, "panel-2"));
        model.Dispose();
    }

    [Fact]
    public async Task GeneratingADifferentProfileChangesLaterSyntheticResponses()
    {
        var first = Profiles.Generate("First");
        var second = Profiles.Generate("Second");
        var generator = new RecordingGenerator { Profile = first };
        var pipe = UniquePipe();
        var model = Create(profiles: generator, pipeName: pipe);
        model.GenerateProfileCommand.Execute(null);
        await Started(model);

        var before = await Ask(pipe, SyntheticFields.DeviceId, "gen-1");
        generator.Profile = second;
        model.GenerateProfileCommand.Execute(null);
        var after = await Ask(pipe, SyntheticFields.DeviceId, "gen-2");

        await WaitReceived(model, 2);
        Assert.Equal(first.DeviceId, before.Value);
        Assert.Equal(second.DeviceId, after.Value);
        Assert.NotEqual(before.Value, after.Value);
        Assert.Equal(2, model.RequestsSucceeded);
        model.Dispose();
    }

    [Fact]
    public async Task LoadingASavedProfileRestoresItsSyntheticResponses()
    {
        var saved = Profiles.Generate("Saved");
        var other = Profiles.Generate("Other");
        var store = new RecordingStore { LoadResult = other };
        var dialogs = new FakeDialogs();
        dialogs.OpenResults.Enqueue("other.json");
        dialogs.OpenResults.Enqueue("saved.json");
        var pipe = UniquePipe();
        var model = Create(profiles: new RecordingGenerator { Profile = saved }, store: store, dialogs: dialogs, pipeName: pipe);
        model.GenerateProfileCommand.Execute(null);
        await Started(model);

        var original = await Ask(pipe, SyntheticFields.DiskId, "load-1");
        model.LoadProfileCommand.Execute(null);
        var changed = await Ask(pipe, SyntheticFields.DiskId, "load-2");
        store.LoadResult = saved;
        model.LoadProfileCommand.Execute(null);
        var restored = await Ask(pipe, SyntheticFields.DiskId, "load-3");

        Assert.Equal(saved.DiskId, original.Value);
        Assert.Equal(other.DiskId, changed.Value);
        Assert.Equal(saved.DiskId, restored.Value);
        model.Dispose();
    }

    [Fact]
    public async Task InventoryReadDoesNotChangeOrDiscloseSyntheticResponses()
    {
        var inventory = new ScriptedInventory(new HardwareSnapshot("Local inventory", "fixture-device-raw", "fixture-board-raw",
            [new PhysicalDisk("Model", "1073741824", "SCSI", "fixture-serial-raw")], DiskEnumerationResult.Succeeded));
        var profile = Profiles.Generate("Held");
        var pipe = UniquePipe();
        var model = Create(inventory, new RecordingGenerator { Profile = profile }, pipeName: pipe);
        model.GenerateProfileCommand.Execute(null);
        await Started(model);

        var before = await Ask(pipe, SyntheticFields.Profile, "inv-1");
        model.ReadInventoryCommand.Execute(null);
        await Wait(model.Operation);
        var after = await Ask(pipe, SyntheticFields.DeviceId, "inv-2");
        await WaitReceived(model, 2);
        var wire = SyntheticMessages.Serialize(before) + SyntheticMessages.Serialize(after);

        Assert.Equal(profile, before.Profile);
        Assert.Equal(profile.DeviceId, after.Value);
        Assert.Equal("Read-only inventory; selected lab profile unchanged.", model.Status);
        Assert.DoesNotContain("fixture-serial-raw", wire, StringComparison.Ordinal);
        Assert.DoesNotContain("fixture-device-raw", wire, StringComparison.Ordinal);
        Assert.DoesNotContain("fixture-board-raw", wire, StringComparison.Ordinal);
        Assert.All(model.RequestActivity, row => Assert.DoesNotContain("fixture-serial-raw", row.Response, StringComparison.Ordinal));
        model.Dispose();
    }

    [Fact]
    public async Task FailedProfileLoadPreservesSyntheticResponses()
    {
        var profile = Profiles.Generate("Kept");
        var store = new RecordingStore { LoadError = new InvalidDataException("Malformed profile JSON") };
        var dialogs = new FakeDialogs();
        dialogs.OpenResults.Enqueue("bad.json");
        var pipe = UniquePipe();
        var model = Create(profiles: new RecordingGenerator { Profile = profile }, store: store, dialogs: dialogs, pipeName: pipe);
        model.GenerateProfileCommand.Execute(null);
        await Started(model);

        var before = await Ask(pipe, SyntheticFields.BoardId, "fail-1");
        model.LoadProfileCommand.Execute(null);
        var after = await Ask(pipe, SyntheticFields.BoardId, "fail-2");

        Assert.Equal("Malformed profile JSON", model.Status);
        Assert.Equal(profile.BoardId, before.Value);
        Assert.Equal(profile.BoardId, after.Value);
        Assert.Same(profile, model.SelectedProfile);
        model.Dispose();
    }

    [Fact]
    public async Task ClosingTheEndpointRejectsARestartThatHasNoProfile()
    {
        var pipe = UniquePipe();
        var model = Create(pipeName: pipe);
        model.GenerateProfileCommand.Execute(null);
        await Started(model);
        var selected = await Ask(pipe, SyntheticFields.DeviceId, "close-1");
        Assert.Equal(SyntheticStatus.Success, selected.Status);

        model.Dispose();
        var closed = await Assert.ThrowsAsync<SyntheticPipeException>(() => Ask(pipe, SyntheticFields.DeviceId, "close-2"));
        Assert.True(closed.Failure is SyntheticPipeFailure.Connect or SyntheticPipeFailure.Closed);

        var restarted = Create(pipeName: pipe);
        await Started(restarted);
        Assert.Equal("Test client endpoint is listening.", restarted.Status);
        var missing = await Ask(pipe, SyntheticFields.Profile, "restart-1");
        await WaitReceived(restarted, 1);
        Assert.Equal(SyntheticStatus.NoProfile, missing.Status);
        Assert.Equal("No synthetic profile is selected.", missing.Error);
        Assert.Null(missing.Value);
        Assert.Null(missing.Profile);
        Assert.Equal(1, restarted.RequestsReceived);
        Assert.Equal(0, restarted.RequestsSucceeded);
        Assert.Equal(1, restarted.RequestsRejected);
        restarted.Dispose();
    }

    [Fact]
    public async Task RepeatedEndpointStartAndStopReleasesThePipe()
    {
        var profile = Profiles.Generate("Repeat");
        var pipe = UniquePipe();
        var model = Create(profiles: new RecordingGenerator { Profile = profile }, pipeName: pipe);
        model.GenerateProfileCommand.Execute(null);
        for (var round = 0; round < 4; round++)
        {
            await Started(model);
            Assert.True(model.EndpointListening);
            var response = await Ask(pipe, SyntheticFields.DeviceId, "repeat-" + round);
            Assert.Equal(profile.DeviceId, response.Value);
            await Stopped(model);
            Assert.False(model.EndpointListening);
            Assert.Equal("Test client endpoint stopped.", model.Status);
        }

        model.Dispose();
    }

    [Fact]
    public async Task UnexpectedListenerStopIsVisibleAndAStoppedEndpointCannotUpdateTheNextOne()
    {
        var profile = Profiles.Generate("Listen");
        var pipe = UniquePipe();
        var model = Create(profiles: new RecordingGenerator { Profile = profile }, pipeName: pipe);
        model.GenerateProfileCommand.Execute(null);
        await Started(model);
        model.InterruptListenerForTests();
        for (var attempt = 0; attempt < 50 && model.EndpointListening; attempt++)
            await Task.Delay(20);

        Assert.False(model.EndpointListening);
        Assert.Equal("Test client endpoint is no longer listening.", model.Status);
        Assert.Equal(0, model.RequestsReceived);

        await Started(model);
        Assert.Equal("Test client endpoint is listening.", model.Status);
        var response = await Ask(pipe, SyntheticFields.BoardId, "listen-2");
        await WaitReceived(model, 1);
        Assert.Equal(profile.BoardId, response.Value);
        Assert.Equal(1, model.RequestsSucceeded);
        model.Dispose();
    }

    [Fact]
    public async Task ACallbackFromAStoppedEndpointDoesNotChangeTheCounters()
    {
        var profile = Profiles.Generate("Stale");
        var pipe = UniquePipe();
        var model = Create(profiles: new RecordingGenerator { Profile = profile }, pipeName: pipe);
        model.GenerateProfileCommand.Execute(null);
        using var hold = new ManualResetEventSlim(false);
        model.HoldProfileRead = hold;
        await Started(model);
        var pending = Ask(pipe, SyntheticFields.DeviceId, "stale-1");
        for (var attempt = 0; attempt < 50 && model.ProfileReads == 0; attempt++)
            await Task.Delay(20);

        Assert.True(model.ProfileReads > 0);
        model.StopEndpointCommand.Execute(null);
        hold.Set();
        await model.EndpointSettled;
        try
        {
            await pending;
        }
        catch (SyntheticPipeException)
        {
        }

        await Task.Delay(100);
        Assert.Equal(0, model.RequestsReceived);
        Assert.Equal(0, model.RequestsSucceeded);
        Assert.Equal(0, model.RequestsRejected);
        Assert.Empty(model.RequestActivity);
        model.Dispose();
    }

    [Fact]
    public async Task ActivityCountersStayCompleteWhileTheDisplayAndPendingQueueStayBounded()
    {
        var profile = Profiles.Generate("Bound");
        var pipe = UniquePipe();
        var previous = SynchronizationContext.Current;
        var context = new QueuedContext();
        SynchronizationContext.SetSynchronizationContext(context);
        MainWindowViewModel model;
        try
        {
            model = Create(profiles: new RecordingGenerator { Profile = profile }, pipeName: pipe);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        model.GenerateProfileCommand.Execute(null);
        await Started(model);
        try
        {
            for (var index = 0; index < 60; index++)
            {
                var response = await Ask(pipe, SyntheticFields.DiskId, "cap-" + index.ToString(System.Globalization.CultureInfo.InvariantCulture));
                Assert.Equal(profile.DiskId, response.Value);
            }

            Assert.Equal(60, model.RequestsReceived);
            Assert.Equal(60, model.RequestsSucceeded);
            Assert.Equal(0, model.RequestsRejected);
            Assert.Empty(model.RequestActivity);
            Assert.Single(context.Posts);
            context.Posts[0](null);
            Assert.Equal(MainWindowViewModel.ActivityDispatchBatch, model.RequestActivity.Count);
            Assert.True(context.Posts.Count > 1);
            Assert.Equal(60, model.RequestsReceived);
            Assert.Equal(60, model.RequestsSucceeded);
            Assert.Equal(0, model.RequestsRejected);
            var cursor = 1;
            for (var pass = 0; pass < 20 && model.RequestActivity.Count < 50 && cursor < context.Posts.Count; pass++)
            {
                var callback = context.Posts[cursor];
                cursor++;
                callback(null);
            }
            Assert.Equal(50, model.RequestActivity.Count);
            Assert.Equal(60, model.RequestsReceived);
            Assert.Equal(60, model.RequestsSucceeded);
            Assert.Equal(0, model.RequestsRejected);
            Assert.Equal("cap-59", model.RequestActivity[0].RequestId);
            Assert.Equal("cap-10", model.RequestActivity[49].RequestId);
            model.Dispose();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [Fact]
    public async Task ConcurrentProfileChangesPublishAWholeSyntheticProfile()
    {
        var pipe = UniquePipe();
        var profiles = new DistinctGenerator();
        var model = Create(profiles: profiles, pipeName: pipe);
        model.GenerateProfileCommand.Execute(null);
        await Started(model);
        var swapping = Task.Run(() =>
        {
            for (var index = 0; index < 6; index++)
                model.GenerateProfileCommand.Execute(null);
        });
        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(index =>
            Ask(pipe, SyntheticFields.Profile, "mix-" + index.ToString(System.Globalization.CultureInfo.InvariantCulture))));
        await swapping;
        await WaitReceived(model, 6);
        Assert.All(responses, response =>
        {
            Assert.Equal(SyntheticStatus.Success, response.Status);
            Assert.NotNull(response.Profile);
            Assert.True(Profiles.Valid(response.Profile));
            Assert.Contains(response.Profile, profiles.Created);
        });
        model.Dispose();
    }

    [Fact]
    public async Task AStartWaitsUntilThePreviousEndpointIsDisposed()
    {
        var profile = Profiles.Generate("Lifecycle");
        var pipe = UniquePipe();
        var model = Create(profiles: new RecordingGenerator { Profile = profile }, pipeName: pipe);
        model.GenerateProfileCommand.Execute(null);
        using var hold = new ManualResetEventSlim(false);
        model.HoldProfileRead = hold;
        await Started(model);
        var pending = Ask(pipe, SyntheticFields.DeviceId, "life-1");
        for (var attempt = 0; attempt < 50 && model.ProfileReads == 0; attempt++)
            await Task.Delay(20);

        model.StopEndpointCommand.Execute(null);
        Assert.Equal("Endpoint stopping.", model.EndpointState);
        Assert.False(model.StartEndpointCommand.CanExecute(null));
        model.StartEndpointCommand.Execute(null);
        Assert.Equal("Endpoint stopping.", model.EndpointState);
        hold.Set();
        await model.EndpointSettled;
        try
        {
            await pending;
        }
        catch (SyntheticPipeException)
        {
        }

        Assert.Equal("Endpoint stopped.", model.EndpointState);
        Assert.Equal("Test client endpoint stopped.", model.Status);
        Assert.True(model.StartEndpointCommand.CanExecute(null));
        await Started(model);
        var response = await Ask(pipe, SyntheticFields.DeviceId, "life-2");
        Assert.Equal(profile.DeviceId, response.Value);
        model.Dispose();
    }

    [Fact]
    public async Task StoppingPostsTheCommandRefreshOntoTheUiContext()
    {
        var context = new QueuedContext();
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(context);
        MainWindowViewModel model;
        try
        {
            model = Create(pipeName: UniquePipe());
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        var raised = 0;
        model.StartEndpointCommand.CanExecuteChanged += (_, _) => raised++;
        await Started(model);
        var beforeStop = raised;
        model.StopEndpointCommand.Execute(null);
        await model.EndpointSettled;
        Assert.Equal("Endpoint stopped.", model.EndpointState);
        Assert.True(model.StartEndpointCommand.CanExecute(null));
        Assert.Equal(beforeStop + 1, raised);
        Assert.NotEmpty(context.Posts);
        foreach (var post in context.Posts.ToArray()) post(null);
        Assert.True(raised > beforeStop + 1);
        model.Dispose();
    }

    [Fact]
    public async Task ClosingDuringStartDisposesThePendingEndpoint()
    {
        var profile = Profiles.Generate("CloseStart");
        var pipe = UniquePipe();
        var model = Create(profiles: new RecordingGenerator { Profile = profile }, pipeName: pipe);
        using var hold = new ManualResetEventSlim(false);
        model.HoldStart = hold;
        model.StartEndpointCommand.Execute(null);
        for (var attempt = 0; attempt < 50 && model.EndpointState != "Endpoint starting."; attempt++)
            await Task.Delay(20);

        Assert.Equal("Endpoint starting.", model.EndpointState);
        Assert.Equal("Test client endpoint is starting.", model.Status);
        var release = Task.Run(async () =>
        {
            await Task.Delay(150);
            hold.Set();
        });
        model.Dispose();
        await release;
        Assert.NotEqual("Test client endpoint is listening.", model.Status);

        var restarted = Create(profiles: new RecordingGenerator { Profile = profile }, pipeName: pipe);
        await Started(restarted);
        Assert.Equal("Test client endpoint is listening.", restarted.Status);
        restarted.Dispose();
    }

    [Fact]
    public async Task ClosingDuringStopReleasesThePipe()
    {
        var profile = Profiles.Generate("CloseStop");
        var pipe = UniquePipe();
        var model = Create(profiles: new RecordingGenerator { Profile = profile }, pipeName: pipe);
        model.GenerateProfileCommand.Execute(null);
        using var hold = new ManualResetEventSlim(false);
        model.HoldProfileRead = hold;
        await Started(model);
        var pending = Ask(pipe, SyntheticFields.BoardId, "close-stop");
        for (var attempt = 0; attempt < 50 && model.ProfileReads == 0; attempt++)
            await Task.Delay(20);

        model.StopEndpointCommand.Execute(null);
        Assert.Equal("Endpoint stopping.", model.EndpointState);
        var release = Task.Run(async () =>
        {
            await Task.Delay(150);
            hold.Set();
        });
        model.Dispose();
        await release;
        try
        {
            await pending;
        }
        catch (SyntheticPipeException)
        {
        }

        var restarted = Create(profiles: new RecordingGenerator { Profile = profile }, pipeName: pipe);
        restarted.GenerateProfileCommand.Execute(null);
        await Started(restarted);
        var response = await Ask(pipe, SyntheticFields.BoardId, "close-stop-2");
        Assert.Equal(profile.BoardId, response.Value);
        restarted.Dispose();
    }

    [Fact]
    public async Task ListenerLossDuringStartupDoesNotStayListening()
    {
        var profile = Profiles.Generate("Startup");
        var pipe = UniquePipe();
        var model = Create(profiles: new RecordingGenerator { Profile = profile }, pipeName: pipe);
        using var hold = new ManualResetEventSlim(false);
        model.HoldBeforePublish = hold;
        var starting = Task.Run(async () =>
        {
            model.StartEndpointCommand.Execute(null);
            await model.EndpointSettled;
        });
        SyntheticProfileEndpoint? created = null;
        for (var attempt = 0; attempt < 50 && created is null; attempt++)
        {
            created = model.StartingEndpoint;
            if (created is null) await Task.Delay(20);
        }

        Assert.NotNull(created);
        Assert.Equal("Endpoint starting.", model.EndpointState);
        created.InterruptListenerForTests();
        for (var attempt = 0; attempt < 50 && created.IsListening; attempt++)
            await Task.Delay(20);

        hold.Set();
        await starting;
        Assert.Equal("Endpoint stopped.", model.EndpointState);
        Assert.Equal("Test client endpoint could not be started.", model.Status);
        Assert.False(model.EndpointListening);
        Assert.True(model.StartEndpointCommand.CanExecute(null));
        await Started(model);
        Assert.Equal("Test client endpoint is listening.", model.Status);
        model.Dispose();
    }

    private sealed class QueuedContext : SynchronizationContext
    {
        public List<SendOrPostCallback> Posts { get; } = [];

        public override void Post(SendOrPostCallback callback, object? state) => Posts.Add(callback);
    }

    private sealed class DistinctGenerator : IProfileGenerator
    {
        public List<Identity> Created { get; } = [];

        public Identity Generate(string label)
        {
            var profile = Profiles.Generate(label);
            lock (Created) Created.Add(profile);
            return profile;
        }
    }

    private static async Task Started(MainWindowViewModel model)
    {
        model.StartEndpointCommand.Execute(null);
        await model.EndpointSettled;
    }

    private static async Task Stopped(MainWindowViewModel model)
    {
        model.StopEndpointCommand.Execute(null);
        await model.EndpointSettled;
    }

    private static async Task WaitReceived(MainWindowViewModel model, int count)
    {
        for (var attempt = 0; attempt < 50 && model.RequestsReceived < count; attempt++)
            await Task.Delay(20);
    }

    private static string UniquePipe() => "hil" + Guid.NewGuid().ToString("N");

    private static Task<SyntheticResponse> Ask(string pipe, string field, string requestId) =>
        SyntheticPipeClient.RequestAsync(pipe, requestId, field, TimeSpan.FromSeconds(5));

    private static async Task Complete(GateInventory inventory, MainWindowViewModel model)
    {
        inventory.Arm();
        var entered = inventory.Entered;
        model.ReadInventoryCommand.Execute(null);
        await entered.WaitAsync(TimeSpan.FromSeconds(5));
        inventory.Release();
        await Wait(model.Operation);
    }

    private static MainWindowViewModel Create(
        IHardwareInventory? inventory = null,
        IProfileGenerator? profiles = null,
        IProfileStore? store = null,
        IFileDialogService? dialogs = null,
        ICooperatingTestClient? client = null,
        string? pipeName = null) => new(
        inventory ?? new ScriptedInventory(SampleInventory()),
        profiles ?? new RecordingGenerator { Profile = new Identity("Lab profile", "LAB-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "LAB-bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", "LAB-cccccccccccccccccccccccccccccccc", true) },
        store ?? new RecordingStore(),
        dialogs ?? new FakeDialogs(),
        client ?? new RecordingClient(),
        pipeName);

    private static string TempPath() => Path.Combine(Path.GetTempPath(), "hil-vm-" + Guid.NewGuid().ToString("N") + ".json");

    private static async Task Wait(Task task)
    {
        var finished = await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(5)));
        Assert.Same(task, finished);
        await task;
    }

    private static HardwareSnapshot SampleInventory(string device = "fixture-device", string board = "fixture-board", string serial = "fixture-disk") =>
        new("Local inventory", device, board, [new PhysicalDisk("fixture-model", "1073741824", "SCSI", serial)], DiskEnumerationResult.Succeeded);

    private sealed class ScriptedInventory : IHardwareInventory
    {
        private readonly HardwareSnapshot? snapshot;
        private readonly Exception? error;
        private readonly Func<HardwareSnapshot>? read;

        public ScriptedInventory(HardwareSnapshot snapshot) => this.snapshot = snapshot;

        public ScriptedInventory(Exception error) => this.error = error;

        public ScriptedInventory(Func<HardwareSnapshot> read) => this.read = read;

        public int Calls { get; private set; }

        public HardwareSnapshot Read(CancellationToken cancellationToken = default)
        {
            Calls++;
            cancellationToken.ThrowIfCancellationRequested();
            if (error is not null) throw error;
            if (read is not null) return read();
            return snapshot!;
        }
    }

    private sealed class BlockingInventory : IHardwareInventory
    {
        private readonly TaskCompletionSource started;
        private readonly ManualResetEventSlim gate;
        private readonly HardwareSnapshot snapshot;

        public BlockingInventory(TaskCompletionSource started, ManualResetEventSlim gate, HardwareSnapshot snapshot)
        {
            this.started = started;
            this.gate = gate;
            this.snapshot = snapshot;
        }

        public int Calls { get; private set; }

        public HardwareSnapshot Read(CancellationToken cancellationToken = default)
        {
            Calls++;
            cancellationToken.ThrowIfCancellationRequested();
            started.TrySetResult();
            gate.Wait();
            return snapshot;
        }
    }

    private sealed class GateInventory : IHardwareInventory
    {
        private TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public HardwareSnapshot Snapshot { get; set; } = new("Local inventory", "fixture-device", "fixture-board", [new PhysicalDisk("fixture-model", "1073741824", "SCSI", "fixture-disk")], DiskEnumerationResult.Succeeded);

        public bool ObserveCancellation { get; set; }

        public int Calls { get; private set; }

        public Task Entered => entered.Task;

        public void Arm()
        {
            entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public void Release() => release.TrySetResult();

        public HardwareSnapshot Read(CancellationToken cancellationToken = default)
        {
            Calls++;
            cancellationToken.ThrowIfCancellationRequested();
            entered.TrySetResult();
            release.Task.GetAwaiter().GetResult();
            if (ObserveCancellation) cancellationToken.ThrowIfCancellationRequested();
            return Snapshot;
        }
    }

    private sealed class RecordingGenerator : IProfileGenerator
    {
        public Identity Profile { get; set; } = new("Lab profile", "LAB-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "LAB-bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", "LAB-cccccccccccccccccccccccccccccccc", true);

        public int Calls { get; private set; }

        public Identity Generate(string label)
        {
            Calls++;
            return Profile;
        }
    }

    private sealed class RecordingStore : IProfileStore
    {
        public Exception? SaveError { get; set; }
        public Exception? LoadError { get; set; }
        public Identity? LoadResult { get; set; }
        public int SaveCalls { get; private set; }
        public int LoadCalls { get; private set; }

        public void Save(string path, Identity profile)
        {
            SaveCalls++;
            if (SaveError is not null) throw SaveError;
        }

        public Identity Load(string path)
        {
            LoadCalls++;
            if (LoadError is not null) throw LoadError;
            return LoadResult ?? throw new InvalidOperationException("No fixture profile");
        }
    }

    private sealed class FakeDialogs : IFileDialogService
    {
        public Queue<string?> SaveResults { get; } = new();
        public Queue<string?> OpenResults { get; } = new();
        public int SaveCalls { get; private set; }
        public int OpenCalls { get; private set; }

        public string? SelectSavePath()
        {
            SaveCalls++;
            return SaveResults.Count == 0 ? null : SaveResults.Dequeue();
        }

        public string? SelectOpenPath()
        {
            OpenCalls++;
            return OpenResults.Count == 0 ? null : OpenResults.Dequeue();
        }
    }

    private sealed class BlockingDialogs : IFileDialogService
    {
        private readonly TaskCompletionSource started;
        private readonly TaskCompletionSource release;

        public BlockingDialogs(TaskCompletionSource started, TaskCompletionSource release)
        {
            this.started = started;
            this.release = release;
        }

        public string? SelectSavePath()
        {
            started.TrySetResult();
            release.Task.GetAwaiter().GetResult();
            return null;
        }

        public string? SelectOpenPath() => null;
    }

    private sealed class RecordingClient : ICooperatingTestClient
    {
        public int Calls { get; private set; }

        public string Describe(Identity profile)
        {
            Calls++;
            return "fixture-client";
        }
    }
}
