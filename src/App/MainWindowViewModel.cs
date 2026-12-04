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
    private string output = "";
    private Identity? selectedProfile;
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

    public string Output => output;

    public Identity? SelectedProfile => selectedProfile;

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
            SetOutput(InventoryPresentation.Format(snapshot));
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
            var profile = profiles.Generate("Lab profile");
            SetProfile(profile);
            SetOutput(IdentityPresentation.Format(profile));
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
                var profile = store.Load(path);
                SetProfile(profile);
                SetOutput(IdentityPresentation.Format(profile));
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

            SetOutput(testClient.Describe(selectedProfile));
            SetStatus("Cooperating in-process test client only.");
        }
        finally
        {
            Exit();
        }
    }

    private void SetStatus(string value) => Set(ref status, value, nameof(Status));

    private void SetOutput(string value) => Set(ref output, value, nameof(Output));

    private void SetProfile(Identity value) => Set(ref selectedProfile, value, nameof(SelectedProfile));

    private void Set<T>(ref T field, T value, string name)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    private static string DescribeProfileError(Exception exception, string fallback) =>
        KnownProfileErrors.Contains(exception.Message) ? exception.Message : fallback;
}
