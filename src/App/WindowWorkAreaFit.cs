namespace HardwareIdentityLab;

internal readonly record struct DipRect(double Left, double Top, double Width, double Height)
{
    public double Right => Left + Width;
    public double Bottom => Top + Height;
}

internal readonly record struct WindowPlacement(double Left, double Top, double Width, double Height);

internal static class WindowWorkAreaFit
{
    public static DipRect ToDips(double physicalLeft, double physicalTop, double physicalWidth, double physicalHeight, double dpiX, double dpiY)
    {
        if (dpiX <= 0) throw new ArgumentOutOfRangeException(nameof(dpiX));
        if (dpiY <= 0) throw new ArgumentOutOfRangeException(nameof(dpiY));
        var scaleX = dpiX / 96d;
        var scaleY = dpiY / 96d;
        return new DipRect(physicalLeft / scaleX, physicalTop / scaleY, physicalWidth / scaleX, physicalHeight / scaleY);
    }

    public static (double MinimumWidth, double MinimumHeight, double MaximumWidth, double MaximumHeight) Bounds(
        double designMinimumWidth,
        double designMinimumHeight,
        DipRect workArea)
    {
        var minimumWidth = Positive(workArea.Width) ? Math.Min(designMinimumWidth, workArea.Width) : designMinimumWidth;
        var minimumHeight = Positive(workArea.Height) ? Math.Min(designMinimumHeight, workArea.Height) : designMinimumHeight;
        var maximumWidth = Positive(workArea.Width) ? Math.Max(workArea.Width, minimumWidth) : double.PositiveInfinity;
        var maximumHeight = Positive(workArea.Height) ? Math.Max(workArea.Height, minimumHeight) : double.PositiveInfinity;
        return (minimumWidth, minimumHeight, maximumWidth, maximumHeight);
    }

    public static WindowPlacement Fit(
        double width,
        double height,
        double designMinimumWidth,
        double designMinimumHeight,
        double left,
        double top,
        DipRect workArea)
    {
        var bounds = Bounds(designMinimumWidth, designMinimumHeight, workArea);
        var fittedWidth = FitAxis(width, bounds.MinimumWidth, workArea.Width);
        var fittedHeight = FitAxis(height, bounds.MinimumHeight, workArea.Height);
        return new WindowPlacement(
            FitOrigin(left, fittedWidth, workArea.Left, workArea.Width),
            FitOrigin(top, fittedHeight, workArea.Top, workArea.Height),
            fittedWidth,
            fittedHeight);
    }

    private static double FitAxis(double requested, double minimum, double available)
    {
        if (!Positive(available)) return requested;
        var size = Math.Min(requested, available);
        if (size < minimum) size = minimum;
        if (size > available) size = available;
        return size;
    }

    private static double FitOrigin(double current, double size, double workStart, double available)
    {
        if (!Positive(available)) return double.IsNaN(current) ? workStart : current;
        if (double.IsNaN(current)) return workStart + Math.Max(0, (available - size) / 2d);
        if (current < workStart) current = workStart;
        var overflow = current + size - (workStart + available);
        if (overflow > 0) current -= overflow;
        if (current < workStart) current = workStart;
        return current;
    }

    private static bool Positive(double value) => value > 0 && !double.IsNaN(value) && !double.IsInfinity(value);
}
