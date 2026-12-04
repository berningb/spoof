using System.Windows;

namespace HardwareIdentityLab;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        DataContext = new MainWindowViewModel(
            new WindowsInventory(),
            new ProfileGenerator(),
            new ProfileStore(),
            new WpfFileDialogService(),
            new InProcessTestClient());
        InitializeComponent();
    }

    protected override void OnClosed(EventArgs e)
    {
        if (DataContext is IDisposable disposable) disposable.Dispose();
        base.OnClosed(e);
    }
}
