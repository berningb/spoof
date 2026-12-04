using System.ComponentModel;
using System.Windows.Input;

namespace HardwareIdentityLab;

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private static readonly string[] KnownProfileErrors =
    [
        "Malformed profile JSON",
        "Invalid lab profile",
        "Profile exceeds size limit"
    ];

    private readonly IHardwareInventory inventory;
    private readonly IProfileGenerator profiles;
    private readonly IProfileStore store;
    private readonly IFileDialogService dialogs;
    private readonly ICooperatingTestClient testClient;
    private readonly RelayCommand readInventoryCommand;
    private readonly RelayCommand generateProfileCommand;
    private readonly RelayCommand saveProfileCommand;
    private readonly RelayCommand loadProfileCommand;
    private readonly RelayCommand runTestClientCommand;
    private string status = "Ready";
    private bool hasInventory;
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
    private int busy;
    private Task operation = Task.CompletedTask;

    public MainWindowViewModel(
        IHardwareInventory inventory,
        IProfileGenerator profiles,
        IProfileStore store,
        IFileDialogService dialogs,
        ICooperatingTestClient testClient)
    {
        this.inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        this.profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        this.store = store ?? throw new ArgumentNullException(nameof(store));
        this.dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        this.testClient = testClient ?? throw new ArgumentNullException(nameof(testClient));
        readInventoryCommand = new RelayCommand(BeginInventoryRead, Available);
        generateProfileCommand = new RelayCommand(GenerateProfile, Available);
        saveProfileCommand = new RelayCommand(SaveProfile, Available);
        loadProfileCommand = new RelayCommand(LoadProfile, Available);
        runTestClientCommand = new RelayCommand(RunTestClient, Available);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Status => status;

    public bool HasInventory => hasInventory;

    public string InventoryDeviceId => inventoryDeviceId;

    public string InventoryBoardId => inventoryBoardId;

    public string DiskStatus => diskStatus;

    public IReadOnlyList<PresentedDisk> Disks => disks;

    public Identity? SelectedProfile => selectedProfile;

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

    private bool Available() => Volatile.Read(ref busy) == 0;

    private bool TryEnter()
    {
        if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return false;
        RaiseCanExecuteChanged();
        return true;
    }

    private void Exit()
    {
        Interlocked.Exchange(ref busy, 0);
        RaiseCanExecuteChanged();
    }

    private void RaiseCanExecuteChanged()
    {
        readInventoryCommand.RaiseCanExecuteChanged();
        generateProfileCommand.RaiseCanExecuteChanged();
        saveProfileCommand.RaiseCanExecuteChanged();
        loadProfileCommand.RaiseCanExecuteChanged();
        runTestClientCommand.RaiseCanExecuteChanged();
    }

    private void BeginInventoryRead()
    {
        if (!TryEnter()) return;
        operation = ReadInventoryAsync();
    }

    private async Task ReadInventoryAsync()
    {
        try
        {
            SetStatus("Reading local inventory...");
            var snapshot = await Task.Run(() => inventory.Read());
            ApplyInventory(InventoryPresentation.Present(snapshot));
            SetStatus("Read-only inventory; selected lab profile unchanged.");
        }
        catch (Exception)
        {
            SetStatus("Inventory read failed.");
        }
        finally
        {
            Exit();
        }
    }

    private void GenerateProfile()
    {
        if (!TryEnter()) return;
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
        if (!TryEnter()) return;
        try
        {
            if (selectedProfile is null)
            {
                SetStatus("Generate or load a profile first.");
                return;
            }

            var path = dialogs.SelectSavePath();
            if (path is null) return;
            try
            {
                store.Save(path, selectedProfile);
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
        if (!TryEnter()) return;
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
        if (!TryEnter()) return;
        try
        {
            if (selectedProfile is null)
            {
                SetStatus("Generate or load a profile first.");
                return;
            }

            hasTestClientResult = true;
            testClientResult = testClient.Describe(selectedProfile);
            Notify(nameof(HasTestClientResult), nameof(TestClientResult));
            SetStatus("Cooperating in-process test client only.");
        }
        finally
        {
            Exit();
        }
    }

    private void ApplyInventory(PresentedInventory presented)
    {
        hasInventory = true;
        inventoryDeviceId = presented.DeviceId;
        inventoryBoardId = presented.BoardId;
        diskStatus = presented.DiskStatus;
        disks = presented.Disks;
        Notify(nameof(HasInventory), nameof(InventoryDeviceId), nameof(InventoryBoardId), nameof(DiskStatus), nameof(Disks));
    }

    private void ApplyProfile(Identity profile)
    {
        selectedProfile = profile;
        hasProfile = true;
        profileLabel = profile.Label;
        profileDeviceId = profile.DeviceId;
        profileBoardId = profile.BoardId;
        profileDiskId = profile.DiskId;
        profileValidation = Profiles.Valid(profile) ? "Valid synthetic profile" : "Invalid lab profile";
        Notify(
            nameof(SelectedProfile),
            nameof(HasProfile),
            nameof(ProfileLabel),
            nameof(ProfileDeviceId),
            nameof(ProfileBoardId),
            nameof(ProfileDiskId),
            nameof(ProfileValidation));
    }

    private void SetStatus(string value) => Set(ref status, value, nameof(Status));

    private void Set<T>(ref T field, T value, string name)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    private void Notify(params string[] names)
    {
        foreach (var name in names)
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    private static string DescribeProfileError(Exception exception, string fallback) =>
        KnownProfileErrors.Contains(exception.Message) ? exception.Message : fallback;
}
