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
        Assert.Equal("", model.Output);
        Assert.Null(model.SelectedProfile);
        Assert.True(model.ReadInventoryCommand.CanExecute(null));
        Assert.True(model.GenerateProfileCommand.CanExecute(null));
        Assert.True(model.SaveProfileCommand.CanExecute(null));
        Assert.True(model.LoadProfileCommand.CanExecute(null));
        Assert.True(model.RunTestClientCommand.CanExecute(null));
    }

    [Fact]
    public async Task InventorySuccessMasksValuesAndKeepsSelectedProfile()
    {
        var inventory = new ScriptedInventory(new HardwareSnapshot("Local inventory", "fixture-device", "fixture-board",
        [
            new PhysicalDisk("Model A", "1073741824", "SCSI", "fixture-serial-a"),
            new PhysicalDisk("Model B", "2147483648", "USB", "fixture-serial-b")
        ]));
        var model = Create(inventory);
        model.GenerateProfileCommand.Execute(null);
        var selected = model.SelectedProfile;
        var generated = model.Output;

        model.ReadInventoryCommand.Execute(null);
        await Wait(model.Operation);

        Assert.Same(selected, model.SelectedProfile);
        Assert.Equal("Read-only inventory; selected lab profile unchanged.", model.Status);
        Assert.NotEqual(generated, model.Output);
        Assert.Contains("Model A", model.Output);
        Assert.Contains("Model B", model.Output);
        Assert.True(model.Output.IndexOf("Model A", StringComparison.Ordinal) < model.Output.IndexOf("Model B", StringComparison.Ordinal));
        Assert.Contains(IdentityPresentation.HiddenValue, model.Output);
        Assert.DoesNotContain("fixture-device", model.Output);
        Assert.DoesNotContain("fixture-board", model.Output);
        Assert.DoesNotContain("fixture-serial-a", model.Output);
        Assert.DoesNotContain("fixture-serial-b", model.Output);
        Assert.Contains("\"Synthetic\": false", model.Output);
        Assert.True(model.ReadInventoryCommand.CanExecute(null));
    }

    [Fact]
    public async Task InventoryFailureKeepsOutputAndProfileWithoutExceptionText()
    {
        var inventory = new ScriptedInventory(new InvalidOperationException("fixture-wmi-secret"));
        var model = Create(inventory);
        model.GenerateProfileCommand.Execute(null);
        var selected = model.SelectedProfile;
        var output = model.Output;

        model.ReadInventoryCommand.Execute(null);
        await Wait(model.Operation);

        Assert.Same(selected, model.SelectedProfile);
        Assert.Equal(output, model.Output);
        Assert.Equal("Inventory read failed.", model.Status);
        Assert.DoesNotContain("fixture-wmi-secret", model.Status);
        Assert.DoesNotContain("fixture-wmi-secret", model.Output);
    }

    [Fact]
    public async Task UnavailableInventoryValuesStayVisibleAndLabPrefixIsMasked()
    {
        var inventory = new ScriptedInventory(new HardwareSnapshot("Local inventory", "LAB-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "Unavailable",
        [
            new PhysicalDisk("fixture-model", "Unavailable", "SCSI", "   ")
        ]));
        var model = Create(inventory);

        model.ReadInventoryCommand.Execute(null);
        await Wait(model.Operation);

        Assert.Null(model.SelectedProfile);
        Assert.Contains("Unavailable", model.Output);
        Assert.Contains(IdentityPresentation.HiddenValue, model.Output);
        Assert.DoesNotContain("LAB-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", model.Output);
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
        Assert.Contains(selected.DeviceId, model.Output);
        Assert.Contains(selected.BoardId, model.Output);
        Assert.Contains(selected.DiskId, model.Output);
        Assert.Contains("\"Synthetic\": true", model.Output);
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
            Assert.Contains(selected.DeviceId, model.Output);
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
        var output = model.Output;
        var status = model.Status;
        dialogs.OpenResults.Enqueue(null);

        model.LoadProfileCommand.Execute(null);

        Assert.Same(selected, model.SelectedProfile);
        Assert.Equal(output, model.Output);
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
            var output = model.Output;
            File.WriteAllText(path, contents == "oversized" ? new string('x', 65537) : contents);
            dialogs.OpenResults.Enqueue(path);

            model.LoadProfileCommand.Execute(null);

            Assert.Same(selected, model.SelectedProfile);
            Assert.Equal(output, model.Output);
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
        var output = model.Output;
        dialogs.SaveResults.Enqueue("fixture-save.json");
        store.SaveError = new IOException("fixture-secret-path");

        model.SaveProfileCommand.Execute(null);

        Assert.Equal("Synthetic profile could not be saved.", model.Status);
        Assert.DoesNotContain("fixture-secret-path", model.Status);
        Assert.Same(selected, model.SelectedProfile);
        Assert.Equal(output, model.Output);

        dialogs.OpenResults.Enqueue("fixture-load.json");
        store.LoadError = new IOException("fixture-secret-path");
        model.LoadProfileCommand.Execute(null);

        Assert.Equal("Synthetic profile could not be loaded.", model.Status);
        Assert.DoesNotContain("fixture-secret-path", model.Status);
        Assert.Same(selected, model.SelectedProfile);
        Assert.Equal(output, model.Output);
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
        Assert.Equal(TestClient.Describe(new SyntheticProvider(selected)), model.Output);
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
        Assert.Contains(nameof(MainWindowViewModel.Output), changes);
        Assert.Contains(nameof(MainWindowViewModel.Status), changes);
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
        var output = model.Output;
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

            model.ReadInventoryCommand.Execute(null);
            model.GenerateProfileCommand.Execute(null);
            model.SaveProfileCommand.Execute(null);
            model.LoadProfileCommand.Execute(null);
            model.RunTestClientCommand.Execute(null);

            Assert.Same(selected, model.SelectedProfile);
            Assert.Equal(output, model.Output);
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
        Assert.Contains(IdentityPresentation.HiddenValue, model.Output);
        Assert.DoesNotContain("fixture-device", model.Output);
        Assert.DoesNotContain("fixture-disk", model.Output);
        Assert.Equal(1, inventory.Calls);
        Assert.True(model.GenerateProfileCommand.CanExecute(null));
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
        var output = model.Output;
        profiles.Profile = Profiles.Generate("Lab profile");

        var saving = Task.Run(() => model.SaveProfileCommand.Execute(null));
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            Assert.False(model.ReadInventoryCommand.CanExecute(null));
            model.ReadInventoryCommand.Execute(null);
            model.GenerateProfileCommand.Execute(null);
            Assert.Same(selected, model.SelectedProfile);
            Assert.Equal(output, model.Output);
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

    private static MainWindowViewModel Create(
        IHardwareInventory? inventory = null,
        IProfileGenerator? profiles = null,
        IProfileStore? store = null,
        IFileDialogService? dialogs = null,
        ICooperatingTestClient? client = null) => new(
        inventory ?? new ScriptedInventory(SampleInventory()),
        profiles ?? new RecordingGenerator { Profile = new Identity("Lab profile", "LAB-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "LAB-bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", "LAB-cccccccccccccccccccccccccccccccc", true) },
        store ?? new RecordingStore(),
        dialogs ?? new FakeDialogs(),
        client ?? new RecordingClient());

    private static string TempPath() => Path.Combine(Path.GetTempPath(), "hil-vm-" + Guid.NewGuid().ToString("N") + ".json");

    private static async Task Wait(Task task)
    {
        var finished = await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(5)));
        Assert.Same(task, finished);
        await task;
    }

    private static HardwareSnapshot SampleInventory(string device = "fixture-device", string board = "fixture-board", string serial = "fixture-disk") =>
        new("Local inventory", device, board, [new PhysicalDisk("fixture-model", "1073741824", "SCSI", serial)]);

    private sealed class ScriptedInventory : IHardwareInventory
    {
        private readonly HardwareSnapshot? snapshot;
        private readonly Exception? error;

        public ScriptedInventory(HardwareSnapshot snapshot) => this.snapshot = snapshot;

        public ScriptedInventory(Exception error) => this.error = error;

        public int Calls { get; private set; }

        public HardwareSnapshot Read()
        {
            Calls++;
            if (error is not null) throw error;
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

        public HardwareSnapshot Read()
        {
            Calls++;
            started.TrySetResult();
            gate.Wait();
            return snapshot;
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
