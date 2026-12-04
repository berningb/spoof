using System.ComponentModel;
using System.Windows.Input;

namespace HardwareIdentityLab;

public sealed class MainWindowViewModel : INotifyPropertyChanged, IDisposable, ISyntheticProfileSource
{
    private enum OperationKind
    {
        None,
        Inventory,
        Synchronous
    }

    private static readonly string[] KnownProfileErrors =
    [
        "Malformed profile JSON",
        "Invalid lab profile",
        "Profile exceeds size limit"
    ];

    private readonly object gate = new();
    private readonly IHardwareInventory inventory;
    private readonly IProfileGenerator profiles;
    private readonly IProfileStore store;
    private readonly IFileDialogService dialogs;
    private readonly ICooperatingTestClient testClient;
    private readonly AsyncRelayCommand readInventoryCommand;
    private readonly RelayCommand generateProfileCommand;
    private readonly RelayCommand saveProfileCommand;
    private readonly RelayCommand loadProfileCommand;
    private readonly RelayCommand runTestClientCommand;
    private readonly RelayCommand cancelOperationCommand;
    private readonly RelayCommand startEndpointCommand;
    private readonly RelayCommand stopEndpointCommand;
    private readonly string endpointPipeName;
    private readonly SynchronizationContext? uiContext;
    private readonly Queue<SyntheticRequestRecord> pendingActivity = new();
    private string status = "Ready";
    private bool hasInventory;
    private bool inventoryStale;
    private string inventoryDeviceId = "";
    private string inventoryBoardId = "";
    private string diskStatus = "";
    private IReadOnlyList<PresentedDisk> disks = [];
    private Identity? selectedProfile;
    private bool hasProfile;
    private string profileLabel = "";
    private string profileDeviceId = "";
    private string profileBoardId = "";
    private string profileDiskId = "";
    private string profileValidation = "";
    private bool hasTestClientResult;
    private string testClientResult = "";
    private SyntheticProfileEndpoint? endpoint;
    private int endpointGeneration;
    private int endpointStarting;
    private int activityPosted;
    private int requestsReceived;
    private int requestsSucceeded;
    private int requestsRejected;
    private IReadOnlyList<SyntheticRequestRecord> requestActivity = [];
    private int busy;
    private int disposedFlag;
    private int operationId;
    private int finishedOperationId;
    private int liveCancellationSources;
    private bool resultPublished;
    private OperationKind operationKind;
    private CancellationTokenSource? operationCts;
    private Task operation = Task.CompletedTask;

    public MainWindowViewModel(
        IHardwareInventory inventory,
        IProfileGenerator profiles,
        IProfileStore store,
        IFileDialogService dialogs,
        ICooperatingTestClient testClient,
        string? endpointPipeName = null)
    {
        this.inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        this.profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        this.store = store ?? throw new ArgumentNullException(nameof(store));
        this.dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        this.testClient = testClient ?? throw new ArgumentNullException(nameof(testClient));
        this.endpointPipeName = string.IsNullOrWhiteSpace(endpointPipeName) ? SyntheticProfileEndpoint.PipeName : endpointPipeName;
        uiContext = SynchronizationContext.Current;
        readInventoryCommand = new AsyncRelayCommand(BeginInventoryRead, Available);
        generateProfileCommand = new RelayCommand(GenerateProfile, Available);
        saveProfileCommand = new RelayCommand(SaveProfile, Available);
        loadProfileCommand = new RelayCommand(LoadProfile, Available);
        runTestClientCommand = new RelayCommand(RunTestClient, Available);
        cancelOperationCommand = new RelayCommand(CancelOperation, CanCancel);
        startEndpointCommand = new RelayCommand(BeginStartEndpoint, CanStartEndpoint);
        stopEndpointCommand = new RelayCommand(BeginStopEndpoint, CanStopEndpoint);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    internal Action<CancellationTokenSource>? BeforeInventoryWork { get; set; }

    internal int LiveCancellationSources => Volatile.Read(ref liveCancellationSources);

    public string Status => status;

    public bool HasInventory => hasInventory;

    public bool InventoryStale => inventoryStale;

    public string InventoryDeviceId => inventoryDeviceId;

    public string InventoryBoardId => inventoryBoardId;

    public string DiskStatus => diskStatus;

    public IReadOnlyList<PresentedDisk> Disks => disks;

    public Identity? SelectedProfile
    {
        get { lock (gate) return selectedProfile; }
    }

    public bool HasProfile => hasProfile;

    public string ProfileLabel => profileLabel;

    public string ProfileDeviceId => profileDeviceId;

    public string ProfileBoardId => profileBoardId;

    public string ProfileDiskId => profileDiskId;

    public string ProfileValidation => profileValidation;

    public bool HasTestClientResult => hasTestClientResult;

    public string TestClientResult => testClientResult;

    internal Task Operation => operation;

    public ICommand ReadInventoryCommand => readInventoryCommand;

    public ICommand GenerateProfileCommand => generateProfileCommand;

    public ICommand SaveProfileCommand => saveProfileCommand;

    public ICommand LoadProfileCommand => loadProfileCommand;

    public ICommand RunTestClientCommand => runTestClientCommand;

    public ICommand CancelOperationCommand => cancelOperationCommand;

    public ICommand StartEndpointCommand => startEndpointCommand;

    public ICommand StopEndpointCommand => stopEndpointCommand;

    internal Task EndpointSettled { get; private set; } = Task.CompletedTask;

    internal ManualResetEventSlim? HoldProfileRead { get; set; }

    internal int ProfileReads => Volatile.Read(ref profileReads);

    private int profileReads;

    public bool EndpointListening
    {
        get { lock (gate) return endpoint is not null; }
    }

    public string EndpointState
    {
        get { lock (gate) return endpoint is null ? "Endpoint stopped." : "Endpoint listening for the current user."; }
    }

    public int RequestsReceived
    {
        get { lock (gate) return requestsReceived; }
    }

    public int RequestsSucceeded
    {
        get { lock (gate) return requestsSucceeded; }
    }

    public int RequestsRejected
    {
        get { lock (gate) return requestsRejected; }
    }

    public bool HasRequestActivity => RequestsReceived != 0;

    public IReadOnlyList<SyntheticRequestRecord> RequestActivity
    {
        get { lock (gate) return requestActivity; }
    }

    Identity? ISyntheticProfileSource.CurrentProfile
    {
        get
        {
            Interlocked.Increment(ref profileReads);
            HoldProfileRead?.Wait(TimeSpan.FromSeconds(3));
            lock (gate)
            {
                var profile = selectedProfile;
                return Profiles.Valid(profile) ? profile : null;
            }
        }
    }

    public void Dispose()
    {
        SyntheticProfileEndpoint? current;
        CancellationTokenSource? source;
        lock (gate)
        {
            if (disposedFlag != 0) return;
            disposedFlag = 1;
            source = operationCts;
            current = endpoint;
            endpoint = null;
            endpointGeneration++;
        }

        try
        {
            source?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        current?.Dispose();
    }

    private bool Available()
    {
        lock (gate) return disposedFlag == 0 && busy == 0;
    }

    private bool CanCancel()
    {
        lock (gate)
        {
            return disposedFlag == 0
                && busy != 0
                && operationKind == OperationKind.Inventory
                && operationCts is not null
                && !operationCts.IsCancellationRequested
                && !resultPublished;
        }
    }

    private bool TryEnter(OperationKind kind)
    {
        lock (gate)
        {
            if (disposedFlag != 0 || busy != 0) return false;
            busy = 1;
            operationKind = kind;
            resultPublished = false;
        }

        RaiseCanExecuteChanged();
        return true;
    }

    private void Exit()
    {
        var restore = false;
        lock (gate)
        {
            operationKind = OperationKind.None;
            busy = 0;
            restore = disposedFlag == 0;
        }

        if (restore) RaiseCanExecuteChanged();
    }

    private void RaiseCanExecuteChanged()
    {
        if (Volatile.Read(ref disposedFlag) != 0) return;
        readInventoryCommand.RaiseCanExecuteChanged();
        generateProfileCommand.RaiseCanExecuteChanged();
        saveProfileCommand.RaiseCanExecuteChanged();
        loadProfileCommand.RaiseCanExecuteChanged();
        runTestClientCommand.RaiseCanExecuteChanged();
        cancelOperationCommand.RaiseCanExecuteChanged();
        startEndpointCommand.RaiseCanExecuteChanged();
        stopEndpointCommand.RaiseCanExecuteChanged();
    }

    private Task BeginInventoryRead()
    {
        var source = new CancellationTokenSource();
        if (!TryEnter(OperationKind.Inventory))
        {
            source.Dispose();
            return Task.CompletedTask;
        }

        var id = 0;
        lock (gate)
        {
            operationCts = source;
            id = ++operationId;
            Interlocked.Increment(ref liveCancellationSources);
        }

        RaiseCanExecuteChanged();
        try
        {
            BeforeInventoryWork?.Invoke(source);
            operation = ReadInventoryAsync(id, source);
            return operation;
        }
        catch
        {
            Finish(id, source);
            throw;
        }
    }

    private async Task ReadInventoryAsync(int id, CancellationTokenSource source)
    {
        var token = source.Token;
        try
        {
            if (Discarded(id)) return;
            if (token.IsCancellationRequested)
            {
                NoteCancelled(id);
                return;
            }

            SetStatus("Reading local inventory...");
            HardwareSnapshot snapshot;
            try
            {
                snapshot = await Task.Run(() => inventory.Read(token), token);
            }
            catch (OperationCanceledException)
            {
                NoteCancelled(id);
                return;
            }
            catch (Exception)
            {
                NoteFailed(id, token);
                return;
            }

            var publish = false;
            lock (gate)
            {
                publish = disposedFlag == 0 && id == operationId && !token.IsCancellationRequested;
                if (publish) resultPublished = true;
            }

            if (!publish)
            {
                NoteCancelled(id);
                return;
            }

            ApplyInventory(InventoryPresentation.Present(snapshot));
            SetStatus("Read-only inventory; selected lab profile unchanged.");
        }
        finally
        {
            Finish(id, source);
        }
    }

    private void CancelOperation()
    {
        int id;
        lock (gate)
        {
            if (disposedFlag != 0 || busy == 0 || operationKind != OperationKind.Inventory || resultPublished) return;
            if (operationCts is null || operationCts.IsCancellationRequested) return;
            operationCts.Cancel();
            id = operationId;
        }

        NoteCancelled(id);
        cancelOperationCommand.RaiseCanExecuteChanged();
    }

    private void Finish(int id, CancellationTokenSource source)
    {
        var restore = false;
        lock (gate)
        {
            if (id == finishedOperationId || id != operationId) return;
            finishedOperationId = id;
            if (ReferenceEquals(operationCts, source)) operationCts = null;
            operationKind = OperationKind.None;
            resultPublished = false;
            busy = 0;
            restore = disposedFlag == 0;
        }

        source.Dispose();
        Interlocked.Decrement(ref liveCancellationSources);
        if (restore) RaiseCanExecuteChanged();
    }

    private bool Discarded(int id)
    {
        lock (gate) return disposedFlag != 0 || id != operationId;
    }

    private void NoteCancelled(int id)
    {
        if (Volatile.Read(ref disposedFlag) != 0) return;
        lock (gate)
        {
            if (disposedFlag != 0 || id != operationId) return;
        }

        if (hasInventory) SetStale(true);
        SetStatus("Inventory read cancelled.");
    }

    private void NoteFailed(int id, CancellationToken token)
    {
        if (token.IsCancellationRequested)
        {
            NoteCancelled(id);
            return;
        }

        if (Volatile.Read(ref disposedFlag) != 0) return;
        lock (gate)
        {
            if (disposedFlag != 0 || id != operationId || token.IsCancellationRequested) return;
        }

        if (hasInventory) SetStale(true);
        SetStatus("Inventory read failed.");
    }

    private void GenerateProfile()
    {
        if (!TryEnter(OperationKind.Synchronous)) return;
        try
        {
            ApplyProfile(profiles.Generate("Lab profile"));
            SetStatus("Synthetic profile selected.");
        }
        finally
        {
            Exit();
        }
    }

    private void SaveProfile()
    {
        if (!TryEnter(OperationKind.Synchronous)) return;
        try
        {
            Identity? profile;
            lock (gate) profile = selectedProfile;
            if (profile is null)
            {
                SetStatus("Generate or load a profile first.");
                return;
            }

            var path = dialogs.SelectSavePath();
            if (path is null) return;
            try
            {
                store.Save(path, profile);
                SetStatus("Synthetic profile saved.");
            }
            catch (Exception ex)
            {
                SetStatus(DescribeProfileError(ex, "Synthetic profile could not be saved."));
            }
        }
        finally
        {
            Exit();
        }
    }

    private void LoadProfile()
    {
        if (!TryEnter(OperationKind.Synchronous)) return;
        try
        {
            var path = dialogs.SelectOpenPath();
            if (path is null) return;
            try
            {
                ApplyProfile(store.Load(path));
                SetStatus("Synthetic profile loaded.");
            }
            catch (Exception ex)
            {
                SetStatus(DescribeProfileError(ex, "Synthetic profile could not be loaded."));
            }
        }
        finally
        {
            Exit();
        }
    }

    private void RunTestClient()
    {
        if (!TryEnter(OperationKind.Synchronous)) return;
        try
        {
            Identity? profile;
            lock (gate) profile = selectedProfile;
            if (profile is null)
            {
                SetStatus("Generate or load a profile first.");
                return;
            }

            hasTestClientResult = true;
            testClientResult = testClient.Describe(profile);
            Notify(nameof(HasTestClientResult), nameof(TestClientResult));
            SetStatus("Cooperating in-process test client only.");
        }
        finally
        {
            Exit();
        }
    }

    private bool CanStartEndpoint()
    {
        lock (gate) return disposedFlag == 0 && endpoint is null && endpointStarting == 0;
    }

    private bool CanStopEndpoint()
    {
        lock (gate) return disposedFlag == 0 && endpoint is not null;
    }

    private void BeginStartEndpoint()
    {
        lock (gate)
        {
            if (disposedFlag != 0 || endpoint is not null || endpointStarting != 0) return;
            endpointStarting = 1;
        }

        startEndpointCommand.RaiseCanExecuteChanged();
        EndpointSettled = StartEndpointAsync();
    }

    private async Task StartEndpointAsync()
    {
        var generation = 0;
        SyntheticProfileEndpoint? created = null;
        try
        {
            lock (gate)
            {
                if (disposedFlag != 0) return;
                generation = ++endpointGeneration;
            }

            created = await Task.Run(() => SyntheticProfileEndpoint.Start(
                this,
                record => DeliverRequest(record, generation),
                endpointPipeName,
                () => NoteEndpointStopped(created, generation)));
            if (!created.IsListening)
            {
                created.Dispose();
                created = null;
                SetStatus("Test client endpoint is no longer listening.");
                return;
            }

            lock (gate)
            {
                if (disposedFlag != 0 || endpoint is not null || generation != endpointGeneration)
                {
                    created.Dispose();
                    created = null;
                    return;
                }

                endpoint = created;
            }

            Notify(nameof(EndpointListening), nameof(EndpointState));
            SetStatus("Test client endpoint is listening.");
        }
        catch (Exception)
        {
            created?.Dispose();
            SetStatus("Test client endpoint could not be started.");
        }
        finally
        {
            lock (gate) endpointStarting = 0;
            startEndpointCommand.RaiseCanExecuteChanged();
            stopEndpointCommand.RaiseCanExecuteChanged();
        }
    }

    private void BeginStopEndpoint()
    {
        SyntheticProfileEndpoint? current;
        lock (gate)
        {
            if (disposedFlag != 0 || endpoint is null) return;
            current = endpoint;
            endpoint = null;
            endpointGeneration++;
        }

        Notify(nameof(EndpointListening), nameof(EndpointState));
        SetStatus("Test client endpoint stopped.");
        startEndpointCommand.RaiseCanExecuteChanged();
        stopEndpointCommand.RaiseCanExecuteChanged();
        EndpointSettled = Task.Run(() => current.Dispose());
    }

    private void NoteEndpointStopped(SyntheticProfileEndpoint? stopped, int generation)
    {
        void Apply()
        {
            lock (gate)
            {
                if (stopped is null || !ReferenceEquals(endpoint, stopped) || generation != endpointGeneration) return;
                endpoint = null;
                endpointGeneration++;
            }

            Notify(nameof(EndpointListening), nameof(EndpointState));
            SetStatus("Test client endpoint is no longer listening.");
            startEndpointCommand.RaiseCanExecuteChanged();
            stopEndpointCommand.RaiseCanExecuteChanged();
        }

        if (uiContext is null || ReferenceEquals(uiContext, SynchronizationContext.Current)) Apply();
        else uiContext.Post(_ => Apply(), null);
    }

    internal void InterruptListenerForTests()
    {
        SyntheticProfileEndpoint? current;
        lock (gate) current = endpoint;
        current?.InterruptListenerForTests();
    }

    private void DeliverRequest(SyntheticRequestRecord record, int generation)
    {
        var drainNow = false;
        lock (gate)
        {
            if (disposedFlag != 0 || generation != endpointGeneration || endpoint is null) return;
            requestsReceived++;
            if (record.Status == SyntheticStatus.Success) requestsSucceeded++;
            else requestsRejected++;
            pendingActivity.Enqueue(record);
            while (pendingActivity.Count > 50) pendingActivity.Dequeue();
            if (activityPosted != 0) return;
            activityPosted = 1;
            drainNow = uiContext is null || ReferenceEquals(uiContext, SynchronizationContext.Current);
        }

        if (drainNow) DrainActivity();
        else uiContext!.Post(_ => DrainActivity(), null);
    }

    private void DrainActivity()
    {
        while (true)
        {
            SyntheticRequestRecord[] batch;
            lock (gate)
            {
                if (pendingActivity.Count == 0)
                {
                    activityPosted = 0;
                    return;
                }

                batch = pendingActivity.ToArray();
                pendingActivity.Clear();
            }

            lock (gate)
            {
                if (disposedFlag != 0) return;
                foreach (var record in batch)
                {
                    var next = new List<SyntheticRequestRecord>(Math.Min(50, requestActivity.Count + 1)) { record };
                    foreach (var existing in requestActivity)
                    {
                        if (next.Count == 50) break;
                        next.Add(existing);
                    }

                    requestActivity = next;
                }
            }

            Notify(
                nameof(RequestsReceived),
                nameof(RequestsSucceeded),
                nameof(RequestsRejected),
                nameof(HasRequestActivity),
                nameof(RequestActivity));
        }
    }

    private void ApplyInventory(PresentedInventory presented)
    {
        if (Volatile.Read(ref disposedFlag) != 0) return;
        hasInventory = true;
        inventoryDeviceId = presented.DeviceId;
        inventoryBoardId = presented.BoardId;
        diskStatus = presented.DiskStatus;
        disks = presented.Disks;
        SetStale(false);
        Notify(nameof(HasInventory), nameof(InventoryDeviceId), nameof(InventoryBoardId), nameof(DiskStatus), nameof(Disks));
    }

    private void ApplyProfile(Identity profile)
    {
        if (Volatile.Read(ref disposedFlag) != 0) return;
        bool changed;
        lock (gate)
        {
            changed = selectedProfile != profile;
            selectedProfile = profile;
        }
        hasProfile = true;
        profileLabel = profile.Label;
        profileDeviceId = profile.DeviceId;
        profileBoardId = profile.BoardId;
        profileDiskId = profile.DiskId;
        profileValidation = Profiles.Valid(profile) ? "Valid synthetic profile" : "Invalid lab profile";
        if (changed && hasTestClientResult)
        {
            hasTestClientResult = false;
            testClientResult = "";
            Notify(nameof(HasTestClientResult), nameof(TestClientResult));
        }

        Notify(
            nameof(SelectedProfile),
            nameof(HasProfile),
            nameof(ProfileLabel),
            nameof(ProfileDeviceId),
            nameof(ProfileBoardId),
            nameof(ProfileDiskId),
            nameof(ProfileValidation));
    }

    private void SetStale(bool value)
    {
        if (Volatile.Read(ref disposedFlag) != 0 || inventoryStale == value) return;
        inventoryStale = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(InventoryStale)));
    }

    private void SetStatus(string value)
    {
        if (Volatile.Read(ref disposedFlag) != 0) return;
        Set(ref status, value, nameof(Status));
    }

    private void Set<T>(ref T field, T value, string name)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        if (Volatile.Read(ref disposedFlag) != 0) return;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    private void Notify(params string[] names)
    {
        if (Volatile.Read(ref disposedFlag) != 0) return;
        foreach (var name in names)
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    private static string DescribeProfileError(Exception exception, string fallback) =>
        KnownProfileErrors.Contains(exception.Message) ? exception.Message : fallback;
}
