using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using HardwareIdentityLab;
using Xunit;

public class InventoryPaneLayoutTests
{
    [Fact]
    public void AShortWindowKeepsPopulatedInventoryInsideTheScrollViewer()
    {
        RunSta(() =>
        {
            var app = new App();
            app.InitializeComponent();
            var window = new MainWindow
            {
                Width = 980,
                Height = 672
            };
            var model = (MainWindowViewModel)window.DataContext;
            Set(model, "hasInventory", true);
            Set(model, "inventoryDeviceId", "device");
            Set(model, "inventoryBoardId", "board");
            Set(model, "diskStatus", "1 physical disk.");
            Set(model, "disks", new PresentedDisk[]
            {
                new("Physical disk 1", "model", "capacity", "interface", "serial")
            });
            Set(model, "hasProfile", true);
            Set(model, "profileDeviceId", "profile-device");
            Set(model, "profileBoardId", "profile-board");
            Set(model, "profileDiskId", "profile-disk");
            Set(model, "profileValidation", "Valid synthetic profile");
            Notify(model, "HasInventory", "InventoryDeviceId", "InventoryBoardId", "DiskStatus", "Disks", "HasProfile", "ProfileDeviceId", "ProfileBoardId", "ProfileDiskId", "ProfileValidation");

            var content = (FrameworkElement)window.Content;
            var tight = MeasureInventory(content, 932, 600);
            var fitted = MeasureInventory(content, 948, 633);
            var design = MeasureInventory(content, 948, 900);
            Assert.True(tight.Viewport > 0 && tight.SerialReachesViewport && tight.ScrollWithinCard, tight.Describe("tight") + " " + DescribeRows(content));
            Assert.True(fitted.Viewport > 0 && fitted.SerialReachesViewport && fitted.ScrollWithinCard, fitted.Describe("fitted") + " " + DescribeRows(content));
            Assert.True(design.ScrollWithinCard, design.Describe("design"));
            content.Measure(new Size(948, 900));
            content.Arrange(new Rect(0, 0, 948, 900));
            content.UpdateLayout();
            Assert.Equal("180", DescribeRows(content).Split(',')[2].Split(' ')[0]);
            model.Dispose();
        });
    }

    private readonly record struct InventoryMeasure(double CardHeight, double ScrollHeight, double Viewport, double Extent, double SerialTop, bool ScrollWithinCard, bool SerialInView, bool SerialReachesViewport)
    {
        public string Describe(string name) => $"{name} card={CardHeight} scroll={ScrollHeight} viewport={Viewport} extent={Extent} serialTop={SerialTop} inView={SerialInView} reaches={SerialReachesViewport}";
    }

    private static string DescribeRows(DependencyObject root)
    {
        if (root is Grid grid && grid.RowDefinitions.Count == 3)
            return "rows=" + string.Join(",", grid.RowDefinitions.Select(row => row.ActualHeight.ToString("0"))) + " grid=" + grid.ActualHeight.ToString("0");
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            var found = DescribeRows(VisualTreeHelper.GetChild(root, index));
            if (found != "") return found;
        }

        return "";
    }

    private static InventoryMeasure MeasureInventory(FrameworkElement content, double width, double height)
    {
        content.Measure(new Size(width, height));
        content.Arrange(new Rect(0, 0, width, height));
        content.UpdateLayout();
        var viewers = new List<ScrollViewer>();
        Collect(content, viewers);
        var scroll = viewers[0];
        var card = (FrameworkElement)scroll.Parent;
        while (card is not Border) card = (FrameworkElement)card.Parent;
        var serial = FindById(content, "DiskSerial");
        var before = serial.TranslatePoint(new Point(0, 0), scroll).Y;
        var inView = before >= -1 && before + serial.ActualHeight <= scroll.ViewportHeight + 1;
        scroll.ScrollToEnd();
        content.UpdateLayout();
        var after = serial.TranslatePoint(new Point(0, 0), scroll).Y;
        var reached = after >= -1 && after + serial.ActualHeight <= scroll.ViewportHeight + 1;
        scroll.ScrollToHome();
        return new InventoryMeasure(
            card.ActualHeight,
            scroll.ActualHeight,
            scroll.ViewportHeight,
            scroll.ExtentHeight,
            before,
            scroll.ActualHeight <= card.ActualHeight + 1,
            inView,
            inView || reached);
    }

    private static void Collect(DependencyObject root, List<ScrollViewer> viewers)
    {
        if (root is ScrollViewer viewer) viewers.Add(viewer);
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++) Collect(VisualTreeHelper.GetChild(root, index), viewers);
    }

    private static FrameworkElement FindById(DependencyObject root, string id)
    {
        if (root is FrameworkElement element && AutomationProperties.GetAutomationId(element) == id) return element;
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            var found = FindById(VisualTreeHelper.GetChild(root, index), id);
            if (found != null) return found;
        }

        return null!;
    }

    private static void Set(object target, string field, object value)
    {
        target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);
    }

    private static void Notify(object target, params string[] names)
    {
        target.GetType().GetMethod("Notify", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(target, [names]);
    }

    private static void RunSta(Action action)
    {
        Exception? caught = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { caught = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if (!thread.Join(TimeSpan.FromSeconds(30))) throw new TimeoutException("Layout measurement did not finish.");
        if (caught != null) throw new Xunit.Sdk.XunitException(caught.ToString());
    }
}
