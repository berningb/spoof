using HardwareIdentityLab;
using Xunit;

public class WindowWorkAreaFitTests
{
    private const double PreferredWidth = 980;
    private const double PreferredHeight = 960;
    private const double MinimumWidth = 760;
    private const double MinimumHeight = 520;

    [Fact]
    public void DesignSizeStaysInsideA96DpiWorkArea()
    {
        var work = WindowWorkAreaFit.ToDips(0, 0, 1920, 1040, 96, 96);

        var placed = WindowWorkAreaFit.Fit(PreferredWidth, PreferredHeight, MinimumWidth, MinimumHeight, double.NaN, double.NaN, work);

        Assert.Equal(980, placed.Width);
        Assert.Equal(960, placed.Height);
        Assert.Equal(470, placed.Left);
        Assert.Equal(40, placed.Top);
        Assert.True(placed.Top + placed.Height <= work.Bottom);
    }

    [Fact]
    public void A150Percent1080pWorkAreaClampsTheDesignHeight()
    {
        var work = WindowWorkAreaFit.ToDips(0, 0, 1920, 1008, 144, 144);

        Assert.Equal(1280, work.Width);
        Assert.Equal(672, work.Height);
        var placed = WindowWorkAreaFit.Fit(PreferredWidth, PreferredHeight, MinimumWidth, MinimumHeight, double.NaN, double.NaN, work);
        var bounds = WindowWorkAreaFit.Bounds(MinimumWidth, MinimumHeight, work);

        Assert.Equal(980, placed.Width);
        Assert.Equal(672, placed.Height);
        Assert.Equal(150, placed.Left);
        Assert.Equal(0, placed.Top);
        Assert.Equal(0, placed.Top + placed.Height - work.Bottom);
        Assert.Equal(520, bounds.MinimumHeight);
        Assert.Equal(672, bounds.MaximumHeight);
    }

    [Fact]
    public void A125Percent1080pWorkAreaClampsTheDesignHeight()
    {
        var work = WindowWorkAreaFit.ToDips(0, 0, 1920, 1008, 120, 120);

        var placed = WindowWorkAreaFit.Fit(PreferredWidth, PreferredHeight, MinimumWidth, MinimumHeight, double.NaN, double.NaN, work);

        Assert.Equal(1536, work.Width);
        Assert.True(work.Height < PreferredHeight);
        Assert.Equal(980, placed.Width);
        Assert.Equal(work.Height, placed.Height);
        Assert.Equal((work.Width - placed.Width) / 2d, placed.Left);
        Assert.Equal(work.Top, placed.Top);
        Assert.Equal(work.Bottom, placed.Top + placed.Height);
    }

    [Fact]
    public void AWorkAreaShorterThanTheDesignMinimumUsesTheWorkArea()
    {
        var work = WindowWorkAreaFit.ToDips(0, 0, 1920, 984, 192, 192);

        var placed = WindowWorkAreaFit.Fit(PreferredWidth, PreferredHeight, MinimumWidth, MinimumHeight, double.NaN, double.NaN, work);
        var bounds = WindowWorkAreaFit.Bounds(MinimumWidth, MinimumHeight, work);

        Assert.Equal(960, placed.Width);
        Assert.Equal(492, placed.Height);
        Assert.Equal(492, bounds.MinimumHeight);
        Assert.Equal(492, bounds.MaximumHeight);
        Assert.Equal(760, bounds.MinimumWidth);
        Assert.Equal(0, placed.Top);
        Assert.Equal(0, placed.Left);
    }

    [Fact]
    public void AnExistingSizeBelowTheDesignSizeIsPreserved()
    {
        var work = new DipRect(0, 0, 1600, 1200);

        var placed = WindowWorkAreaFit.Fit(800, 600, MinimumWidth, MinimumHeight, 40, 30, work);

        Assert.Equal(800, placed.Width);
        Assert.Equal(600, placed.Height);
        Assert.Equal(40, placed.Left);
        Assert.Equal(30, placed.Top);
    }

    [Fact]
    public void AWindowThatExtendsPastTheWorkAreaSlidesBackInside()
    {
        var work = new DipRect(100, 50, 1280, 672);

        var placed = WindowWorkAreaFit.Fit(980, 672, MinimumWidth, MinimumHeight, 500, 200, work);

        Assert.Equal(980, placed.Width);
        Assert.Equal(672, placed.Height);
        Assert.Equal(400, placed.Left);
        Assert.Equal(50, placed.Top);
        Assert.True(placed.Left >= work.Left);
        Assert.True(placed.Top + placed.Height <= work.Bottom);
    }

    [Fact]
    public void ANonPositiveDpiIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WindowWorkAreaFit.ToDips(0, 0, 1920, 1080, 0, 96));
        Assert.Throws<ArgumentOutOfRangeException>(() => WindowWorkAreaFit.ToDips(0, 0, 1920, 1080, 96, -1));
    }

    [Fact]
    public void AMonitorLeftOfThePrimaryKeepsItsNegativeOrigin()
    {
        var work = WindowWorkAreaFit.ToDips(-1920, 0, 1920, 1008, 144, 144);

        var placed = WindowWorkAreaFit.Fit(PreferredWidth, PreferredHeight, MinimumWidth, MinimumHeight, double.NaN, double.NaN, work);
        var again = WindowWorkAreaFit.Fit(placed.Width, placed.Height, MinimumWidth, MinimumHeight, placed.Left, placed.Top, work);

        Assert.Equal(-1280, work.Left);
        Assert.Equal(1280, work.Width);
        Assert.Equal(672, placed.Height);
        Assert.Equal(-1130, placed.Left);
        Assert.Equal(0, placed.Top);
        Assert.Equal(placed, again);
        Assert.True(placed.Left >= work.Left);
        Assert.True(placed.Left + placed.Width <= work.Right);
    }

    // Unequal horizontal and vertical DPI, and a monitor above the primary, are converted by WindowWorkAreaFit.
    // This is arithmetic coverage only. It is not a Windows multi-monitor session.
    [Fact]
    public void AMonitorAboveThePrimaryKeepsItsNegativeTop()
    {
        var work = WindowWorkAreaFit.ToDips(0, -1080, 1600, 1000, 96, 120);

        var placed = WindowWorkAreaFit.Fit(PreferredWidth, PreferredHeight, MinimumWidth, MinimumHeight, 40, 10, work);

        Assert.Equal(-864, work.Top);
        Assert.Equal(800, work.Height);
        Assert.Equal(40, placed.Left);
        Assert.Equal(-864, placed.Top);
        Assert.Equal(800, placed.Height);
        Assert.Equal(placed, WindowWorkAreaFit.Fit(placed.Width, placed.Height, MinimumWidth, MinimumHeight, placed.Left, placed.Top, work));
    }

    [Fact]
    public void AWorkAreaSmallerThanBothDesignMinimumsUsesTheWorkArea()
    {
        var work = new DipRect(-400, -300, 500, 400);

        var placed = WindowWorkAreaFit.Fit(PreferredWidth, PreferredHeight, MinimumWidth, MinimumHeight, 0, 0, work);
        var bounds = WindowWorkAreaFit.Bounds(MinimumWidth, MinimumHeight, work);

        Assert.Equal(500, placed.Width);
        Assert.Equal(400, placed.Height);
        Assert.Equal(-400, placed.Left);
        Assert.Equal(-300, placed.Top);
        Assert.Equal(500, bounds.MinimumWidth);
        Assert.Equal(400, bounds.MinimumHeight);
        Assert.Equal(bounds.MinimumWidth, bounds.MaximumWidth);
        Assert.Equal(bounds.MinimumHeight, bounds.MaximumHeight);
    }

    [Fact]
    public void ANonPositiveWorkAreaDoesNotResizeTheWindow()
    {
        var work = new DipRect(10, 20, 0, double.NaN);

        var placed = WindowWorkAreaFit.Fit(800, 600, MinimumWidth, MinimumHeight, 30, 40, work);

        Assert.Equal(800, placed.Width);
        Assert.Equal(600, placed.Height);
        Assert.Equal(30, placed.Left);
        Assert.Equal(40, placed.Top);
    }
}
