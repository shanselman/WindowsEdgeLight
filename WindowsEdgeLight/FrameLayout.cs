using System.Windows;
using System.Windows.Media;

namespace WindowsEdgeLight;

/// <summary>
/// Shape of the light frame inside its window, in device-independent pixels.
/// </summary>
internal sealed class FrameLayout
{
    private const double MaxBlurRadius = 76;
    private const double BlurPerThickness = 0.95;
    private const double InnerRadiusRatio = 0.6;

    /// <summary>The frame, with its top-left corner at (0, 0).</summary>
    public required Geometry Geometry { get; init; }

    /// <summary>Outer edge in window coordinates, grown by the hole radius for early hover detection.</summary>
    public required Rect OuterHoverRect { get; init; }

    /// <summary>Inner edge in window coordinates, shrunk by the hole radius for early hover detection.</summary>
    public required Rect InnerHoverRect { get; init; }

    public required double InnerRadius { get; init; }

    /// <summary>Glow blur, scaled down with thin frames so the glow doesn't make them look wide.</summary>
    public required double BlurRadius { get; init; }

    public static FrameLayout Create(
        double windowWidth, double windowHeight,
        double thickness, double cornerRadius, double gap,
        double holeRadius)
    {
        var outer = Inset(new Rect(0, 0, Math.Max(0, windowWidth), Math.Max(0, windowHeight)), gap);
        var shape = new Rect(0, 0, outer.Width, outer.Height);

        // Never less than concentric, or thin frames with large corners would break up at the corners.
        double innerRadius = Math.Max(cornerRadius * InnerRadiusRatio, cornerRadius - thickness);

        return new FrameLayout
        {
            Geometry = new CombinedGeometry(
                GeometryCombineMode.Exclude,
                new RectangleGeometry(shape, cornerRadius, cornerRadius),
                new RectangleGeometry(Inset(shape, thickness), innerRadius, innerRadius)),
            OuterHoverRect = Rect.Inflate(outer, holeRadius, holeRadius),
            InnerHoverRect = Inset(outer, thickness + holeRadius),
            InnerRadius = innerRadius,
            BlurRadius = Math.Min(MaxBlurRadius, thickness * BlurPerThickness)
        };
    }

    /// <summary>
    /// Shrinks a rectangle on every side, stopping at zero size instead of throwing.
    /// </summary>
    public static Rect Inset(Rect rect, double amount)
    {
        double x = Math.Min(amount, rect.Width / 2);
        double y = Math.Min(amount, rect.Height / 2);
        return new Rect(rect.X + x, rect.Y + y, Math.Max(0, rect.Width - (x * 2)), Math.Max(0, rect.Height - (y * 2)));
    }
}
