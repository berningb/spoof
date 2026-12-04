using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace HardwareIdentityLab;

public partial class MainWindow : Window
{
    private readonly double designMinimumWidth;
    private readonly double designMinimumHeight;
    private bool fitting;

    public MainWindow()
    {
        DataContext = new MainWindowViewModel(
            new WindowsInventory(),
            new ProfileGenerator(),
            new ProfileStore(),
            new WpfFileDialogService(),
            new InProcessTestClient());
        InitializeComponent();
        designMinimumWidth = MinWidth;
        designMinimumHeight = MinHeight;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (PresentationSource.FromVisual(this) is HwndSource source) source.AddHook(WorkAreaHook);
        ApplyWorkAreaFit(moveIntoView: true);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        ApplyWorkAreaFit(moveIntoView: true);
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (WindowState == WindowState.Normal) ApplyWorkAreaFit(moveIntoView: true);
    }

    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        if (WindowState == WindowState.Normal) ApplyWorkAreaFit(moveIntoView: false);
    }

    protected override void OnClosed(EventArgs e)
    {
        if (DataContext is IDisposable disposable) disposable.Dispose();
        base.OnClosed(e);
    }

    private IntPtr WorkAreaHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == ExitSizeMove) ApplyWorkAreaFit(moveIntoView: true);
        return IntPtr.Zero;
    }

    private void ApplyWorkAreaFit(bool moveIntoView)
    {
        if (fitting || WindowState != WindowState.Normal) return;
        if (!TryReadWorkArea(out var workArea)) return;
        fitting = true;
        try
        {
            var bounds = WindowWorkAreaFit.Bounds(designMinimumWidth, designMinimumHeight, workArea);
            MinWidth = bounds.MinimumWidth;
            MinHeight = bounds.MinimumHeight;
            MaxWidth = bounds.MaximumWidth;
            MaxHeight = bounds.MaximumHeight;
            var placed = WindowWorkAreaFit.Fit(Width, Height, designMinimumWidth, designMinimumHeight, Left, Top, workArea);
            if (Math.Abs(Width - placed.Width) > 0.5) Width = placed.Width;
            if (Math.Abs(Height - placed.Height) > 0.5) Height = placed.Height;
            if (!moveIntoView) return;
            if (double.IsNaN(Left) || Math.Abs(Left - placed.Left) > 0.5) Left = placed.Left;
            if (double.IsNaN(Top) || Math.Abs(Top - placed.Top) > 0.5) Top = placed.Top;
        }
        finally
        {
            fitting = false;
        }
    }

    private bool TryReadWorkArea(out DipRect workArea)
    {
        workArea = default;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return false;
        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero) return false;
        var info = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info)) return false;
        var dpi = VisualTreeHelper.GetDpi(this);
        workArea = WindowWorkAreaFit.ToDips(
            info.rcWork.Left,
            info.rcWork.Top,
            info.rcWork.Right - info.rcWork.Left,
            info.rcWork.Bottom - info.rcWork.Top,
            dpi.PixelsPerInchX,
            dpi.PixelsPerInchY);
        return true;
    }

    private const int ExitSizeMove = 0x0232;
    private const uint MonitorDefaultToNearest = 2;

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private struct RectNative
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MonitorInfo
    {
        public int cbSize;
        public RectNative rcMonitor;
        public RectNative rcWork;
        public uint dwFlags;
    }
}
