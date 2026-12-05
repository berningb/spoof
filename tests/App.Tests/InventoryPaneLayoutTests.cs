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
            EnsureApp();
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

    [Fact]
    public void ConstrainedPanesKeepInventoryProfileAndActivityReachable()
    {
        RunSta(() =>
        {
            EnsureApp();
            var window = new MainWindow { Width = 980, Height = 672 };
            var model = (MainWindowViewModel)window.DataContext;
            Populate(model);
            var content = (FrameworkElement)window.Content;
            foreach (var height in new[] { 600d, 633d, 900d })
            {
                var report = MeasurePanes(content, 948, height);
                Assert.True(report.InventoryViewport > 0 && report.InventorySerialReaches, report.Describe("inventory " + height));
                Assert.True(report.ProfileViewport > 0 && report.ProfileReaches, report.Describe("profile " + height));
                Assert.True(report.ActivityViewport >= 24 && report.ActivityReaches, report.Describe("activity " + height));
                Assert.True(report.StaleVisible, report.Describe("stale " + height));
                Assert.True(report.TestClientInside, report.Describe("client " + height));
            }

            var grid = FindGrid(content) ?? throw new InvalidOperationException("Missing content grid.");
            grid.RowDefinitions[2].Height = new GridLength(88);
            var minimum = MeasurePanes(content, 948, 900);
            Assert.True(minimum.ActivityViewport >= 24 && minimum.ActivityReaches, minimum.Describe("activity minimum"));
            Assert.True(minimum.InventoryViewport > 0 && minimum.InventorySerialReaches, minimum.Describe("inventory minimum"));
            Assert.True(minimum.ProfileViewport > 0 && minimum.ProfileReaches, minimum.Describe("profile minimum"));
            grid.RowDefinitions[2].Height = new GridLength(180);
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

    private static Grid? FindGrid(DependencyObject root)
    {
        if (root is Grid grid && grid.RowDefinitions.Count == 3) return grid;
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            var found = FindGrid(VisualTreeHelper.GetChild(root, index));
            if (found != null) return found;
        }

        return null;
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

    private readonly record struct PaneReport(
        double InventoryViewport,
        bool InventorySerialReaches,
        double ProfileViewport,
        bool ProfileReaches,
        double ActivityViewport,
        double ActivityHeader,
        bool ActivityReaches,
        bool StaleVisible,
        bool TestClientInside,
        string Rows)
    {
        public string Describe(string name) =>
            $"{name} inventory={InventoryViewport}/{InventorySerialReaches} profile={ProfileViewport}/{ProfileReaches} activity={ActivityViewport} header={ActivityHeader} reaches={ActivityReaches} stale={StaleVisible} client={TestClientInside} {Rows}";
    }

    private static void Populate(MainWindowViewModel model)
    {
        Set(model, "hasInventory", true);
        Set(model, "inventoryStale", true);
        Set(model, "inventoryDeviceId", "device");
        Set(model, "inventoryBoardId", "board");
        Set(model, "diskStatus", "3 physical disks.");
        Set(model, "disks", new PresentedDisk[]
        {
            new("Physical disk 1", "model-1", "capacity-1", "interface-1", "serial-1"),
            new("Physical disk 2", "model-2", "capacity-2", "interface-2", "serial-2"),
            new("Physical disk 3", "model-3", "capacity-3", "interface-3", "serial-3")
        });
        Set(model, "hasProfile", true);
        Set(model, "profileDeviceId", "profile-device");
        Set(model, "profileBoardId", "profile-board");
        Set(model, "profileDiskId", "profile-disk");
        Set(model, "profileValidation", "Valid synthetic profile");
        Set(model, "hasTestClientResult", true);
        Set(model, "testClientResult", "Device identifier PASS\nBoard identifier PASS\nDisk identifier PASS\nProfile PASS\nOVERALL PASS");
        Set(model, "requestsReceived", 4);
        Set(model, "requestsSucceeded", 3);
        Set(model, "requestsRejected", 1);
        Set(model, "requestActivity", new SyntheticRequestRecord[]
        {
            new("t1", "request-1", "DeviceId", "value", "Success", "1 ms"),
            new("t2", "request-2", "BoardId", "value", "Success", "1 ms"),
            new("t3", "request-3", "DiskId", "value", "Success", "1 ms"),
            new("t4", "request-4", "Profile", "value", "Rejected", "1 ms")
        });
        Notify(model,
            "HasInventory", "InventoryStale", "InventoryDeviceId", "InventoryBoardId", "DiskStatus", "Disks",
            "HasProfile", "ProfileDeviceId", "ProfileBoardId", "ProfileDiskId", "ProfileValidation",
            "HasTestClientResult", "TestClientResult",
            "HasRequestActivity", "RequestsReceived", "RequestsSucceeded", "RequestsRejected", "RequestActivity", "EndpointState");
    }

    private static PaneReport MeasurePanes(FrameworkElement content, double width, double height)
    {
        content.Measure(new Size(width, height));
        content.Arrange(new Rect(0, 0, width, height));
        content.UpdateLayout();
        var inventory = ScrollContaining(content, "DiskSerial");
        var profile = ScrollContaining(content, "ProfileValidation");
        var activity = ScrollContaining(content, "request-4");
        var serials = FindAll(content, element => element is TextBlock block && block.Text == "serial-3");
        var requests = FindAll(content, element => element is TextBlock block && block.Text == "request-4");
        var stale = FindById(content, "InventoryStale");
        var client = FindById(content, "TestClientResult");
        var inventoryCard = CardOf(inventory);
        var stalePoint = stale.TranslatePoint(new Point(0, 0), inventoryCard);
        var clientPoint = client == null ? new Point(0, height + 1) : client.TranslatePoint(new Point(0, 0), content);
        var headerHost = activity.Parent is DockPanel ? activity.Parent : (DependencyObject)((FrameworkElement)activity.Parent).Parent;
        var header = (FrameworkElement)VisualTreeHelper.GetChild(headerHost, 0);
        return new PaneReport(
            inventory.ViewportHeight,
            Reaches(inventory, serials[^1], content),
            profile.ViewportHeight,
            Reaches(profile, FindById(content, "ProfileValidation"), content),
            activity.ViewportHeight,
            header.ActualHeight,
            Reaches(activity, requests[^1], content),
            stale.ActualHeight > 0 && stalePoint.Y >= -1 && stalePoint.Y + stale.ActualHeight <= inventoryCard.ActualHeight + 1,
            client != null && client.ActualHeight > 0 && clientPoint.Y >= -1 && clientPoint.Y + client.ActualHeight <= height + 1,
            DescribeRows(content));
    }

    private static double ActivityHeader(ScrollViewer activity)
    {
        var headerHost = activity.Parent is DockPanel ? activity.Parent : (DependencyObject)((FrameworkElement)activity.Parent).Parent;
        return ((FrameworkElement)VisualTreeHelper.GetChild(headerHost, 0)).ActualHeight;
    }

    private static bool Reaches(ScrollViewer scroll, FrameworkElement target, FrameworkElement content)
    {
        bool Inside()
        {
            var point = target.TranslatePoint(new Point(0, 0), scroll);
            return point.Y >= -1 && point.Y + target.ActualHeight <= scroll.ViewportHeight + 1;
        }

        if (Inside()) return true;
        var offset = target.TranslatePoint(new Point(0, 0), scroll).Y;
        scroll.ScrollToVerticalOffset(Math.Max(0, scroll.VerticalOffset + offset));
        content.UpdateLayout();
        var reached = Inside();
        scroll.ScrollToHome();
        content.UpdateLayout();
        return reached;
    }

    private static ScrollViewer ScrollContaining(DependencyObject root, string marker)
    {
        ScrollViewer? found = null;
        void Walk(DependencyObject node)
        {
            if (node is ScrollViewer viewer && FindAll(viewer, element => element is TextBlock block && (block.Text == marker || AutomationProperties.GetAutomationId(element) == marker)).Count > 0)
                found = viewer;
            var count = VisualTreeHelper.GetChildrenCount(node);
            for (var index = 0; index < count; index++) Walk(VisualTreeHelper.GetChild(node, index));
        }

        Walk(root);
        return found ?? throw new InvalidOperationException("Missing scroll viewer for " + marker);
    }

    private static FrameworkElement CardOf(ScrollViewer scroll)
    {
        var card = (FrameworkElement)scroll.Parent;
        while (card is not Border) card = (FrameworkElement)card.Parent;
        return card;
    }

    private static List<FrameworkElement> FindAll(DependencyObject root, Func<FrameworkElement, bool> match)
    {
        var found = new List<FrameworkElement>();
        void Walk(DependencyObject node)
        {
            if (node is FrameworkElement element && match(element)) found.Add(element);
            var count = VisualTreeHelper.GetChildrenCount(node);
            for (var index = 0; index < count; index++) Walk(VisualTreeHelper.GetChild(node, index));
        }

        Walk(root);
        return found;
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

    private static void EnsureApp()
    {
        if (Application.Current != null) return;
        var app = new App();
        app.InitializeComponent();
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
